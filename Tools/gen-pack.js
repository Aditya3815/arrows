// Generates the 30-level story pack: Assets/Arrows/Data/levels.json (+ byte-identical copy in Game/Resources/Levels).
//
// Method ("reverse construction", same idea as Aditya's Core/ShapeLevelGenerator.cs, written independently here):
//   cables are PLACED one after another, and a cable is only legal if every cell its escape ray crosses (mirrors turn the ray)
//   is either a cell that can never hold a cable (a mirror, or the board edge) or already belongs to an EARLIER cable.
//   The earlier cables are the ones standing in its way, so they must leave first: the placement order 0,1,2,... is a valid
//   solve order, i.e. every level is solvable by construction. The JS oracle (Docs/reference-js) re-checks it anyway,
//   and this script additionally replays the placement order through the oracle's engine tap by tap.
//   Because the board is filled completely (except the mirror cells), no later cable can ever land on an earlier cable's ray.
// Ideas borrowed from the public discussion of the "snek" generator (greedy placement, scoring of bends / length / depth,
// avoid stranded 1- and 2-cell pockets). snek.js is AGPL: none of its code is used here.
//
// Goals vs the old pack: long cables (mockups: 3-8 cells, long straight runs), no 1-cell cables, mirrors from level 11, depth rising.
// Usage (project root):  node Tools/gen-pack.js          Deterministic (fixed seeds). Throws unless every level is valid and solvable.
const fs = require('fs');
const path = require('path');
const Module = require('module');

const root = path.resolve(__dirname, '..');
function mulberry32(a) { return function () { a |= 0; a = (a + 0x6d2b79f5) | 0; let t = Math.imul(a ^ (a >>> 15), 1 | a); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; }; }
const origLoad = Module._load;
Module._load = function (request) {
  if (request === './config') return { CONFIG: { HEARTS: 3 } };
  if (request === './rng') return { rng: mulberry32 };
  return origLoad.apply(this, arguments);
};
const A = require(path.join(root, 'Docs/reference-js/analyze.js'));
const E = require(path.join(root, 'Docs/reference-js/engine.js'));
Module._load = origLoad;

const DX = [1, -1, 0, 0], DY = [0, 0, 1, -1], DN = ['R', 'L', 'D', 'U'];
const DIR_OF = { '1,0': 'R', '-1,0': 'L', '0,1': 'D', '0,-1': 'U' };
const SLASH = { R: 'U', U: 'R', L: 'D', D: 'L' }, BACK = { R: 'D', D: 'R', L: 'U', U: 'L' };
const DV = { R: [1, 0], L: [-1, 0], D: [0, 1], U: [0, -1] };

// Board size and mirror count per level (same sizes as the previous pack, so the difficulty curve and screen fitting stay familiar).
const SIZES = [[5, 6, 0], [5, 6, 0], [5, 7, 0], [6, 7, 0], [6, 7, 0], [6, 7, 0], [6, 8, 0], [6, 8, 0], [6, 8, 0], [7, 8, 0],
  [7, 9, 1], [7, 9, 1], [7, 9, 1], [7, 10, 1], [7, 10, 1], [8, 10, 2], [8, 10, 2], [8, 11, 2], [8, 11, 2], [8, 11, 2],
  [8, 12, 3], [9, 12, 3], [9, 12, 3], [9, 12, 3], [9, 13, 3], [9, 13, 4], [9, 13, 4], [10, 13, 4], [10, 14, 4], [10, 14, 4]];

function params(i) { // i = 0..29
  const t = i / 29;
  return {
    maxLen: 4 + Math.round(3.5 * t),               // 4 .. 8
    targetMean: 3.6 + 2.2 * t,                     // mean cable length, 3.6 .. 5.8 (mockups: 3-8 cells, mostly 3-6)
    bendP: 0.22 + 0.2 * t,                         // gentle bends early, a few more later
    targetDepth: 3 + Math.round(5 * t),            // 3 .. 8 layers
    freeFrac: 0.5 - 0.27 * t,                      // share of cables free at the start
    targetBends: 0.55 + 0.6 * t,                   // bends per cable
    attempts: 90,
    samples: 36,
  };
}

// ---------------------------------------------------------------- ray tracing (same rules as engine.js rayFrom)
function trace(W, H, mir, x, y, dir) {
  const cells = []; const seen = new Set(); let cx = x, cy = y, d = dir;
  for (;;) {
    cx += DV[d][0]; cy += DV[d][1];
    if (cx < 0 || cy < 0 || cx >= W || cy >= H) return { cells, status: 'exits' };
    const k = cx + ',' + cy + ',' + d;
    if (seen.has(k)) return { cells, status: 'loop' };
    seen.add(k); cells.push(cy * W + cx);
    const m = mir.get(cy * W + cx);
    if (m) d = (m === '/' ? SLASH : BACK)[d];
  }
}

// ---------------------------------------------------------------- one construction attempt
function build(W, H, nMir, rand, P) {
  const N = W * H;
  const owner = new Int32Array(N).fill(-1);            // -1 free, -2 mirror, >=0 cable index
  const mir = new Map();
  // mirrors: interior cells, never next to each other (keeps rays readable)
  let tries = 0;
  while (mir.size < nMir && tries++ < 500) {
    const x = 1 + Math.floor(rand() * (W - 2)), y = 1 + Math.floor(rand() * (H - 2)), c = y * W + x;
    if (owner[c] !== -1) continue;
    let adj = false; for (let d = 0; d < 4; d++) if (owner[(y + DY[d]) * W + x + DX[d]] === -2) adj = true;
    if (adj) continue;
    owner[c] = -2; mir.set(c, rand() < 0.5 ? '/' : '\\');
  }
  const depthOf = [];
  const cables = [];
  let freeCount = 0; for (let i = 0; i < N; i++) if (owner[i] === -1) freeCount++;
  const freeNb = (c, extra) => { // free neighbours of c, not in `extra`
    const x = c % W, y = (c / W) | 0, out = [];
    for (let d = 0; d < 4; d++) { const nx = x + DX[d], ny = y + DY[d]; if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue; const n = ny * W + nx; if (owner[n] === -1 && !(extra && extra.has(n))) out.push(n); }
    return out;
  };
  // size (capped at 3) of the free pocket that `cell` belongs to once `taken` is removed
  const pocket = (cell, taken) => { const seen = new Set([cell]); const q = [cell]; while (q.length && seen.size < 3) { const c = q.pop(); for (const n of freeNb(c, taken)) if (!seen.has(n)) { seen.add(n); q.push(n); } } return seen.size; };

  const rayOk = (head, dir) => { // legal if every cable-able cell on the ray already has an owner; returns depth or -1
    const r = trace(W, H, mir, head % W, (head / W) | 0, dir);
    if (r.status !== 'exits') return -1;
    let depth = 0;
    for (const c of r.cells) { const o = owner[c]; if (o === -2) continue; if (o === -1) return -1; depth = Math.max(depth, depthOf[o] + 1); }
    return depth;
  };

  while (freeCount > 0) {
    const freeList = []; for (let i = 0; i < N; i++) if (owner[i] === -1) freeList.push(i);
    let best = null, bestScore = -Infinity;
    const consider = (cells) => { // both orientations of a cell list
      for (let o = 0; o < 2; o++) {
        const cs = o ? cells.slice().reverse() : cells;
        const head = cs[cs.length - 1];
        const dirs = [];
        if (cs.length >= 2) { const p = cs[cs.length - 2]; dirs.push(DIR_OF[((head % W) - (p % W)) + ',' + (((head / W) | 0) - ((p / W) | 0))]); }
        else dirs.push(...DN);
        for (const dir of dirs) {
          const depth = rayOk(head, dir);
          if (depth < 0) continue;
          const taken = new Set(cs);
          let iso = 0, pair = 0; const seenNb = new Set();
          for (const c of cs) for (const n of freeNb(c, taken)) { if (seenNb.has(n)) continue; seenNb.add(n); const s = pocket(n, taken); if (s === 1) iso++; else if (s === 2) pair++; }
          let bends = 0; for (let k = 2; k < cs.length; k++) if (cs[k] - cs[k - 1] !== cs[k - 1] - cs[k - 2]) bends++;
          const score = 1.0 * Math.min(cs.length, P.maxLen) + 0.45 * depth + 0.25 * bends - 4.0 * iso - 1.2 * pair + (cs.length < 3 ? -3 : 0) + rand() * 1.1;
          if (score > bestScore) { bestScore = score; best = { cells: cs, dir, depth, bends }; }
        }
      }
    };
    for (let s = 0; s < P.samples; s++) {
      // start preferring cells with few free neighbours (walls, corners, pockets): keeps the rest of the board connected
      let a = freeList[Math.floor(rand() * freeList.length)];
      for (let k = 0; k < 2; k++) { const b = freeList[Math.floor(rand() * freeList.length)]; if (freeNb(b).length < freeNb(a).length) a = b; }
      const target = Math.min(P.maxLen, 3 + Math.floor(Math.pow(rand(), 0.7) * (P.maxLen - 2))); // skewed towards long
      const path = [a]; const inPath = new Set(path);
      while (path.length < target) {
        const last = path[path.length - 1]; const prev = path.length > 1 ? path[path.length - 2] : -1;
        const cand = freeNb(last, inPath); if (!cand.length) break;
        let pick = -1, ps = -Infinity;
        for (const n of cand) {
          const straight = prev >= 0 && n - last === last - prev;
          const sc = (straight ? (1 - P.bendP) * 3 : 0) - freeNb(n, inPath).length * 0.7 + rand() * 1.2;
          if (sc > ps) { ps = sc; pick = n; }
        }
        path.push(pick); inPath.add(pick);
      }
      for (let m = Math.min(path.length, 2); m <= path.length; m++) consider(path.slice(0, m));
    }
    if (!best) { // fallback: any pair, then any single cell (always exists at an extreme cell)
      for (const c of freeList) for (const n of freeNb(c)) consider([n, c]);
      if (!best) for (const c of freeList) consider([c]);
    }
    if (!best) throw new Error('no legal cable (impossible)');
    const idx = cables.length; cables.push(best); depthOf.push(best.depth);
    for (const c of best.cells) { owner[c] = idx; freeCount--; }
  }
  return { cables, mir };
}

// ---------------------------------------------------------------- assemble a level (ids shuffled so the pack does not leak the solve order)
function toLevel(name, W, H, built, rand) {
  const order = built.cables.map((_, i) => i);
  for (let i = order.length - 1; i > 0; i--) { const j = Math.floor(rand() * (i + 1)); [order[i], order[j]] = [order[j], order[i]]; }
  // order[newId] = placement index
  const newIdOf = []; order.forEach((pl, id) => { newIdOf[pl] = id; });
  const arrows = order.map((pl, id) => {
    const c = built.cables[pl];
    return { id, cells: c.cells.map((v) => [v % W, (v / W) | 0]), dir: c.dir };
  });
  const mirrors = []; built.mir.forEach((t, c) => mirrors.push({ x: c % W, y: (c / W) | 0, t }));
  mirrors.sort((a, b) => a.y - b.y || a.x - b.x);
  return { level: { name, W, H, hearts: 3, arrows, mirrors }, placementOrder: built.cables.map((_, pl) => newIdOf[pl]) };
}

function fitness(level, P, built) {
  const r = A.analyze(level);
  if (!(r.valid && r.solvable)) throw new Error(level.name + ' not valid/solvable: ' + r.problems.join('; '));
  const lens = level.arrows.map((a) => a.cells.length);
  const n = lens.length, mean = lens.reduce((x, y) => x + y, 0) / n;
  const singles = lens.filter((l) => l === 1).length, pairs = lens.filter((l) => l === 2).length;
  const bends = built.cables.reduce((s, c) => s + c.bends, 0) / n;
  // every mirror should actually bend somebody's ray
  const mir = new Map(level.mirrors.map((m) => [m.y * level.W + m.x, m.t])); const hit = new Set();
  level.arrows.forEach((a) => { const h = a.cells[a.cells.length - 1]; trace(level.W, level.H, mir, h[0], h[1], a.dir).cells.forEach((c) => { if (mir.has(c)) hit.add(c); }); });
  const unhit = level.mirrors.length - hit.size;
  const fit = -2.5 * Math.abs(mean - P.targetMean) - 9 * singles - 1.6 * pairs - 1.3 * Math.abs(r.initialFree - P.freeFrac * n) - 1.0 * Math.abs(r.maxDepth - P.targetDepth)
    - 2.0 * Math.abs(bends - P.targetBends) - 5 * unhit;
  return { fit, r, mean, singles, pairs, bends, unhit };
}

function makeLevel(i) {
  const [W, H, nMir] = SIZES[i]; const P = params(i); const name = 'Level ' + (i + 1);
  let bestLevel = null, bestFit = -Infinity, bestInfo = null, bestSeed = 0;
  for (let a = 0; a < P.attempts; a++) {
    const seed = (i + 1) * 1000 + a;
    const rand = mulberry32(seed);
    const built = build(W, H, nMir, rand, P);
    const { level, placementOrder } = toLevel(name, W, H, built, rand);
    const f = fitness(level, P, built);
    if (f.fit > bestFit) { bestFit = f.fit; bestLevel = { level, placementOrder }; bestInfo = f; bestSeed = seed; }
  }
  // Evidence: the placement order must be a legal solve order in the real engine (every tap free, no heart lost).
  let s = E.createState(bestLevel.level);
  for (const id of bestLevel.placementOrder) {
    if (!E.isFree(s, id)) throw new Error(name + ': placement order is not a solve order at arrow ' + id);
    s = E.tap(s, id).state;
  }
  if (s.status !== 'won' || s.mistakes !== 0) throw new Error(name + ': replay did not win cleanly');
  const r = bestInfo.r, bot = A.randomBot(bestLevel.level, bestSeed, 400);
  return {
    entry: { level: bestLevel.level, seed: bestSeed, metrics: { n: r.n, initialFree: r.initialFree, maxDepth: r.maxDepth, avgBlockers: r.avgBlockers, avgRay: r.avgRay, winRate: bot.winRate, avgMistakes: bot.avgMistakes }, solution: r.order },
    info: bestInfo,
  };
}

const entries = [];
console.log('lvl  board   cables  meanLen  max  single pair  free  depth  bends/cab  mirrors');
for (let i = 0; i < 30; i++) {
  const { entry, info } = makeLevel(i);
  entries.push(entry);
  const L = entry.level, lens = L.arrows.map((a) => a.cells.length);
  console.log(String(i + 1).padStart(3), (L.W + 'x' + L.H).padStart(7), String(lens.length).padStart(7), info.mean.toFixed(2).padStart(8), String(Math.max(...lens)).padStart(4),
    String(info.singles).padStart(6), String(info.pairs).padStart(4), String(info.r.initialFree).padStart(5), String(info.r.maxDepth).padStart(6), info.bends.toFixed(2).padStart(10), String(L.mirrors.length).padStart(8));
}
const json = JSON.stringify(entries);
for (const p of ['Assets/Arrows/Data/', 'Assets/Arrows/Game/Resources/Levels/']) fs.writeFileSync(path.join(root, p, 'levels.json'), json);
console.log('wrote levels.json (' + json.length + ' bytes), two identical copies');

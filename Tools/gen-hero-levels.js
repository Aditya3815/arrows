// Generates the three "hero" levels that have to match the mockups in Docs/img/references/:
//   Showcase = the Level 24 mockup layout (7x7, 11 cables) with the fewest head flips that make it solvable (the mockup itself is not),
//   Heart / Dog = the silhouettes read off the Heart and Dog mockups (Tools/hero-masks.json, 13x11 and 20x15), filled with cables that
//   prefer long straight runs and few bends, then repaired by head flips until the level is solvable.
// Usage (project root):  node Tools/gen-hero-levels.js
// Output: Assets/Arrows/Data/levels-showcase.json and levels-shape.json (order Heart, Dog) plus byte-identical copies in Game/Resources/Levels.
// Docs/reference-js is never modified: engine.js asks for './config' and analyze.js for './rng' (not shipped), both stubbed here.
// Deterministic (fixed seeds), so rerunning gives the same files.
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
Module._load = origLoad;
const rng = mulberry32;

const DV = { U: [0, -1], D: [0, 1], L: [-1, 0], R: [1, 0] };
const key = (c) => c[0] + ',' + c[1];
const dirOf = (a, b) => (b[0] - a[0] === 1 ? 'R' : b[0] - a[0] === -1 ? 'L' : b[1] - a[1] === 1 ? 'D' : 'U');
const bends = (p) => { let b = 0; for (let i = 2; i < p.length; i++) if (dirOf(p[i - 2], p[i - 1]) !== dirOf(p[i - 1], p[i])) b++; return b; };

// ---------------------------------------------------------------- Showcase: the Level 24 mockup (cells tail -> head as drawn, x right, y down)
const MOCKUP = [
  [[1, 0], [2, 0], [3, 0], [4, 0]],                              // teal, head right
  [[0, 0], [0, 1], [0, 2], [0, 3]],                              // ochre, head down
  [[6, 2], [6, 1], [6, 0]],                                      // terracotta, head up
  [[2, 1], [3, 1], [4, 1], [4, 2]],                              // slate, head down
  [[2, 2], [3, 2]],                                              // teal, head right
  [[1, 1], [1, 2], [1, 3], [2, 3], [3, 3]],                      // cream, head right
  [[5, 1], [5, 2], [5, 3], [5, 4], [5, 5]],                      // ochre, head down
  [[4, 4], [3, 4], [2, 4]],                                      // slate, head left
  [[1, 4], [1, 5], [2, 5], [3, 5], [4, 5]],                      // cream, head right
  [[0, 4], [0, 5], [0, 6], [1, 6], [2, 6]],                      // terracotta, head right
  [[6, 4], [6, 5], [6, 6], [5, 6], [4, 6], [3, 6]],              // teal, head left
];
function mockupLevel(flips) {
  return {
    name: 'Showcase', W: 7, H: 7, hearts: 3, mirrors: [],
    arrows: MOCKUP.map((c, i) => { const cells = (flips >> i) & 1 ? c.slice().reverse() : c.slice(); return { id: i, cells, dir: dirOf(cells[cells.length - 2], cells[cells.length - 1]) }; }),
  };
}
function showcase() {
  const ok = [];
  for (let f = 0; f < 1 << MOCKUP.length; f++) {
    const r = A.analyze(mockupLevel(f));
    if (r.valid && r.solvable) ok.push({ f, bits: f.toString(2).split('1').length - 1, depth: r.maxDepth, free: r.initialFree });
  }
  // fewest changed heads first; then at least 2 cables that can leave at once (a first move with a choice); then the deepest chain
  ok.sort((a, b) => a.bits - b.bits || (b.free >= 2) - (a.free >= 2) || b.depth - a.depth);
  const pick = ok.find((o) => o.free >= 2) || ok[0];
  const level = mockupLevel(pick.f);
  return { level, seed: pick.f, info: 'flips mask ' + pick.f + ' (' + pick.bits + ' head(s) differ from the mockup)' };
}

// ---------------------------------------------------------------- Heart / Dog: fill a silhouette with cables
function parse(rows) {
  const cells = []; rows.forEach((r, y) => { for (let x = 0; x < r.length; x++) if (r[x] === 'X') cells.push([x, y]); });
  return { W: Math.max(...rows.map((r) => r.length)), H: rows.length, cells };
}
function fill(mask, rand, o) {
  const free = new Set(mask.cells.map(key));
  const nb = (c) => Object.values(DV).map((d) => [c[0] + d[0], c[1] + d[1]]).filter((n) => free.has(key(n)));
  const paths = [];
  const adj = (a, b) => Math.abs(a[0] - b[0]) + Math.abs(a[1] - b[1]) === 1;
  while (free.size) {
    let best = [], bn = 9;
    for (const k of free) { const c = k.split(',').map(Number), n = nb(c).length; if (n < bn) { bn = n; best = [c]; } else if (n === bn) best.push(c); }
    const s = best[Math.floor(rand() * best.length)]; free.delete(key(s));
    const path = [s]; const target = o.minLen + Math.floor(rand() * (o.maxLen - o.minLen + 1));
    while (path.length < target) {
      const last = path[path.length - 1]; let cand = nb(last);
      if (!cand.length) break;
      const prevDir = path.length >= 2 ? dirOf(path[path.length - 2], last) : null;
      const b = bends(path);
      cand = cand.filter((c) => !(prevDir && dirOf(last, c) !== prevDir && b >= o.maxBends));
      if (!cand.length) break;
      const straight = cand.filter((c) => prevDir && dirOf(last, c) === prevDir);
      let pool;
      if (straight.length && rand() < o.straightBias) pool = straight;
      else { let m = 9; pool = []; cand.forEach((c) => { free.delete(key(c)); const n = nb(c).length; free.add(key(c)); if (n < m) { m = n; pool = [c]; } else if (n === m) pool.push(c); }); }
      const nx = pool[Math.floor(rand() * pool.length)]; free.delete(key(nx)); path.push(nx);
    }
    if (path.length < 2) {
      const host = paths.find((p) => (adj(p[p.length - 1], s) || adj(p[0], s)) && p.length < o.maxLen + 2);
      if (host) { if (adj(host[host.length - 1], s)) host.push(s); else host.unshift(s); continue; }
    }
    paths.push(path);
  }
  return paths;
}
function toLevel(mask, paths, rand, name) {
  return { name, W: mask.W, H: mask.H, hearts: 3, mirrors: [], arrows: paths.map((p, id) => { const cells = rand() < 0.5 ? p.slice() : p.slice().reverse(); return { id, cells, dir: cells.length >= 2 ? dirOf(cells[cells.length - 2], cells[cells.length - 1]) : 'U' }; }) };
}
function flip(l, i) { const a = l.arrows[i]; a.cells.reverse(); if (a.cells.length >= 2) a.dir = dirOf(a.cells[a.cells.length - 2], a.cells[a.cells.length - 1]); }
const peeled = (r) => (r.valid ? r.depth.filter((d) => d > 0).length : -1);
function repair(l, rand, max) {
  let res = A.analyze(l);
  for (let it = 0; it <= max; it++) {
    if (res.valid && res.solvable) return { ok: true, res };
    const stuck = []; res.depth.forEach((d, i) => { if (!d) stuck.push(i); });
    let bi = -1, bs = peeled(res), br = null;
    for (const i of stuck) { flip(l, i); const r2 = A.analyze(l); const sc = r2.valid ? peeled(r2) : -1; if (sc > bs) { bs = sc; bi = i; br = r2; } flip(l, i); }
    if (bi >= 0) { flip(l, bi); res = br; } else { flip(l, stuck[Math.floor(rand() * stuck.length)]); res = A.analyze(l); }
  }
  return { ok: false, res };
}
function score(l, res, o) {
  const n = l.arrows.length, lens = l.arrows.map((a) => a.cells.length);
  const mean = lens.reduce((a, b) => a + b, 0) / n, singles = lens.filter((x) => x === 1).length;
  const meanB = l.arrows.reduce((a, x) => a + bends(x.cells), 0) / n;
  let s = 0;
  s -= Math.abs(n - o.targetN) * 2; s -= singles * 6; s -= Math.abs(mean - o.targetMean) * 4; s -= Math.abs(meanB - o.targetBends) * 3;
  s += Math.min(res.maxDepth, o.wantDepth) * 1.5; s -= Math.max(0, res.initialFree - o.maxFree) * 2; s -= Math.max(0, o.minFree - res.initialFree) * 4;
  return s;
}
function shape(name, rows, o, attempts, seed0) {
  const mask = parse(rows); let best = null;
  for (let a = 0; a < attempts; a++) {
    const rand = rng(seed0 + a); const l = toLevel(mask, fill(mask, rand, o), rand, name);
    const rep = repair(l, rand, 200); if (!rep.ok) continue;
    const sc = score(l, rep.res, o);
    if (!best || sc > best.sc) best = { sc, seed: seed0 + a, level: JSON.parse(JSON.stringify(l)), res: rep.res };
  }
  if (!best) throw new Error('no solvable ' + name);
  return best;
}

// ---------------------------------------------------------------- write
const masks = JSON.parse(fs.readFileSync(path.join(__dirname, 'hero-masks.json'), 'utf8'));
const OPT = {
  dog: { minLen: 2, maxLen: 6, maxBends: 3, straightBias: 0.45, targetN: 32, targetMean: 3.5, targetBends: 1.3, wantDepth: 9, maxFree: 8, minFree: 3 },
  heart: { minLen: 3, maxLen: 8, maxBends: 4, straightBias: 0.30, targetN: 21, targetMean: 4.8, targetBends: 1.9, wantDepth: 9, maxFree: 7, minFree: 3 },
};
function entry(level, seed) {
  const r = A.analyze(level); const bot = A.randomBot(level, seed, 400);
  if (!(r.valid && r.solvable)) throw new Error(level.name + ' is not solvable');
  return { level, seed, metrics: { n: r.n, initialFree: r.initialFree, maxDepth: r.maxDepth, avgBlockers: r.avgBlockers, avgRay: r.avgRay, winRate: bot.winRate, avgMistakes: bot.avgMistakes }, solution: r.order };
}
function write(name, entries) {
  const json = JSON.stringify(entries);
  for (const p of ['Assets/Arrows/Data/', 'Assets/Arrows/Game/Resources/Levels/']) fs.writeFileSync(path.join(root, p, name), json);
}
const sc = showcase();
const heart = shape('Heart', masks.heart, OPT.heart, 1500, 5000);
const dog = shape('Dog', masks.dog, OPT.dog, 1500, 5000);
write('levels-showcase.json', [entry(sc.level, sc.seed)]);
write('levels-shape.json', [entry(heart.level, heart.seed), entry(dog.level, dog.seed)]);
for (const [n, e] of [['Showcase', entry(sc.level, sc.seed)], ['Heart', entry(heart.level, heart.seed)], ['Dog', entry(dog.level, dog.seed)]]) {
  const lens = e.level.arrows.map((a) => a.cells.length);
  console.log(n, e.level.W + 'x' + e.level.H, 'cables', lens.length, 'meanLen', (lens.reduce((a, b) => a + b, 0) / lens.length).toFixed(2), 'bends', e.level.arrows.reduce((a, x) => a + bends(x.cells), 0),
    'maxDepth', e.metrics.maxDepth, 'initialFree', e.metrics.initialFree, 'winRate', e.metrics.winRate);
}
console.log(sc.info);

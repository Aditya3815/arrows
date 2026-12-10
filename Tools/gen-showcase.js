// SUPERSEDED by Tools/gen-hero-levels.js (the random Showcase it made read as noodles, not like the Level 24 mockup). Kept for reference only.
// Generates the Showcase level (7x7, 11 cables, long cables, solvable, deep dependency chain) with the JS oracle.
// Usage (project root):  node Tools/gen-showcase.js
// Output: Assets/Arrows/Data/levels-showcase.json and the byte-identical copy Assets/Arrows/Game/Resources/Levels/levels-showcase.json.
// Docs/reference-js is never modified: engine.js asks for './config' and analyze.js for './rng' (not shipped), both stubbed here.
// Deterministic: a fixed seed, so rerunning gives the same file.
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
const E = require(path.join(root, 'Docs/reference-js/engine.js'));
const A = require(path.join(root, 'Docs/reference-js/analyze.js'));
Module._load = origLoad;

const W = 7, H = 7, CABLES = 11, MIN_LEN = 3, MAX_LEN = 8;
const SEED = 20240611;
const rnd = mulberry32(SEED);
const DIRN = [[1, 0, 'R'], [-1, 0, 'L'], [0, 1, 'D'], [0, -1, 'U']];
const shuffle = (a) => { for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(rnd() * (i + 1)); [a[i], a[j]] = [a[j], a[i]]; } return a; };

// Random tiling of (almost) the whole grid with self-avoiding paths of 3..8 cells.
function tiling() {
  const used = Array.from({ length: H }, () => new Array(W).fill(false));
  const paths = [];
  const starts = [];
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) starts.push([x, y]);
  shuffle(starts);
  for (const [sx, sy] of starts) {
    if (used[sy][sx]) continue;
    if (paths.length >= CABLES) break;
    const target = MIN_LEN + Math.floor(rnd() * (MAX_LEN - MIN_LEN + 1));
    const p = [[sx, sy]];
    used[sy][sx] = true;
    while (p.length < target) {
      const [cx, cy] = p[p.length - 1];
      const opts = shuffle(DIRN.slice()).map(([dx, dy]) => [cx + dx, cy + dy]).filter(([x, y]) => x >= 0 && y >= 0 && x < W && y < H && !used[y][x]);
      if (!opts.length) break;
      // prefer turning sometimes so the cables bend
      const [nx, ny] = opts[0];
      p.push([nx, ny]); used[ny][nx] = true;
    }
    if (p.length < MIN_LEN) { p.forEach(([x, y]) => { used[y][x] = false; }); continue; }
    paths.push(p);
  }
  return paths;
}

function bends(cells) {
  let b = 0;
  for (let i = 2; i < cells.length; i++) {
    const d1 = [cells[i - 1][0] - cells[i - 2][0], cells[i - 1][1] - cells[i - 2][1]];
    const d2 = [cells[i][0] - cells[i - 1][0], cells[i][1] - cells[i - 1][1]];
    if (d1[0] !== d2[0] || d1[1] !== d2[1]) b++;
  }
  return b;
}

function dirOf(cells) {
  const n = cells.length;
  const dx = cells[n - 1][0] - cells[n - 2][0], dy = cells[n - 1][1] - cells[n - 2][1];
  return DIRN.find(([x, y]) => x === dx && y === dy)[2];
}

function build(paths, flips) {
  const arrows = paths.map((p, i) => {
    const cells = flips[i] ? p.slice().reverse() : p.slice();
    return { id: i, cells, dir: dirOf(cells) };
  });
  return { name: 'Showcase', W, H, hearts: 3, arrows, mirrors: [] };
}

let best = null;
for (let attempt = 0; attempt < 200000; attempt++) {
  const paths = tiling();
  if (paths.length !== CABLES) continue;
  const total = paths.reduce((s, p) => s + p.length, 0);
  if (total < 46) continue;                                         // at most 3 empty cells, like the mockup
  const withBend = paths.filter((p) => bends(p) > 0).length;
  const totalBends = paths.reduce((s, p) => s + bends(p), 0);
  if (withBend < 5 || totalBends < 7) continue;
  for (let f = 0; f < 60; f++) {
    const flips = paths.map(() => rnd() < 0.5);
    const level = build(paths, flips);
    const r = A.analyze(level);
    if (!r.valid || !r.solvable || r.maxDepth < 4) continue;
    if (r.initialFree < 2 || r.initialFree > 5) continue;
    const score = r.maxDepth * 10 + total + r.avgBlockers * 5 - Math.abs(r.initialFree - 3);
    if (!best || score > best.score) best = { score, level, r, total, totalBends, withBend };
  }
  if (best && attempt > 20000) break;
}
if (!best) { console.error('no level found'); process.exit(1); }

const level = best.level;
const solution = best.r.order;
// metrics in the same shape as the pack file (winRate / avgMistakes from the oracle's random bot)
const bot = A.randomBot(level, SEED, 400);
const entry = {
  level, seed: SEED,
  metrics: { n: best.r.n, initialFree: best.r.initialFree, maxDepth: best.r.maxDepth, avgBlockers: best.r.avgBlockers, avgRay: best.r.avgRay, winRate: bot.winRate, avgMistakes: bot.avgMistakes },
  solution,
};
const json = JSON.stringify([entry]);
const out1 = path.join(root, 'Assets/Arrows/Data/levels-showcase.json');
const out2 = path.join(root, 'Assets/Arrows/Game/Resources/Levels/levels-showcase.json');
fs.writeFileSync(out1, json); fs.writeFileSync(out2, json);
const lens = level.arrows.map((a) => a.cells.length);
console.log('cables', level.arrows.length, 'lengths', lens.join(','), 'mean', (lens.reduce((a, b) => a + b, 0) / lens.length).toFixed(2));
console.log('cells covered', best.total, '/', W * H, 'bends', best.totalBends, 'cables with a bend', best.withBend);
console.log('valid', best.r.valid, 'solvable', best.r.solvable, 'maxDepth', best.r.maxDepth, 'initialFree', best.r.initialFree, 'avgBlockers', best.r.avgBlockers.toFixed(2));
console.log('wrote', out1, 'and', out2);

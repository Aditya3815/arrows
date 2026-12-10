(function (root, factory) {
  if (typeof module === 'object' && module.exports) module.exports = factory(require);
  else { root.Arrows = root.Arrows || {}; Object.assign(root.Arrows, factory(function () { return root.Arrows; })); }
})(typeof globalThis !== 'undefined' ? globalThis : this, function (require) {
  const E = require('./engine');
  const { rng } = require('./rng');

  const key = (c) => c[0] + ',' + c[1];
  const inBounds = (l, c) => Number.isInteger(c[0]) && Number.isInteger(c[1]) && c[0] >= 0 && c[1] >= 0 && c[0] < l.W && c[1] < l.H;
  const DIR_OF = { '0,-1': 'U', '0,1': 'D', '-1,0': 'L', '1,0': 'R' };

  function validateLevel(level) {
    const problems = [];
    const seen = new Map();
    level.arrows.forEach((a, i) => {
      const tag = 'arrow ' + i;
      if (a.id !== i) problems.push(tag + ': id must be ' + i);
      let ok = a.cells.length > 0;
      if (!ok) problems.push(tag + ': no cells');
      a.cells.forEach((c) => {
        if (!inBounds(level, c)) { problems.push(tag + ': cell ' + key(c) + ' out of bounds'); ok = false; return; }
        if (seen.has(key(c))) problems.push(tag + ': overlap with arrow ' + seen.get(key(c)) + ' at ' + key(c));
        else seen.set(key(c), i);
      });
      for (let k = 1; k < a.cells.length; k++) {
        const dx = a.cells[k][0] - a.cells[k - 1][0], dy = a.cells[k][1] - a.cells[k - 1][1];
        if (Math.abs(dx) + Math.abs(dy) !== 1) { problems.push(tag + ': cells not adjacent at ' + k); ok = false; }
      }
      if (ok && a.cells.length >= 2) {
        const n = a.cells.length;
        const d = DIR_OF[(a.cells[n - 1][0] - a.cells[n - 2][0]) + ',' + (a.cells[n - 1][1] - a.cells[n - 2][1])];
        if (d !== a.dir) problems.push(tag + ': dir ' + a.dir + ' does not match last segment ' + d);
      }
      if (ok && !E.DIRS[a.dir]) { problems.push(tag + ': unknown dir'); ok = false; }
    });
    const mseen = new Set();
    (level.mirrors || []).forEach((m, i) => {
      if (!inBounds(level, [m.x, m.y])) problems.push('mirror ' + i + ' out of bounds');
      if (mseen.has(m.x + ',' + m.y)) problems.push('mirror ' + i + ' duplicated');
      mseen.add(m.x + ',' + m.y);
      if (seen.has(m.x + ',' + m.y)) problems.push('mirror ' + i + ' sits on an arrow');
    });
    if (!problems.length) {
      level.arrows.forEach((a, i) => {
        const g = E.geometry(level, a);
        if (g.status !== 'exits' || g.selfHit) problems.push('arrow ' + i + ': ray loops or crosses its own body');
      });
    }
    return { valid: problems.length === 0, problems };
  }

  // Peel the static blocked-by graph: round r removes every arrow whose blockers all left in earlier rounds.
  function analyze(level) {
    const v = validateLevel(level);
    const n = level.arrows.length;
    const st = E.createState(level);
    const blockers = level.arrows.map((a, i) => E.blockersOf(st, i));
    const depth = new Array(n).fill(0);
    let round = 0, left = n;
    for (;;) {
      round++;
      const ready = [];
      for (let i = 0; i < n; i++) {
        if (depth[i]) continue;
        const g = st.geo[i];
        if (g.status !== 'exits' || g.selfHit) continue;
        if (blockers[i].every((b) => depth[b] > 0)) ready.push(i);
      }
      if (!ready.length) break;
      ready.forEach((i) => { depth[i] = round; });
      left -= ready.length;
    }
    const order = [];
    for (let i = 0; i < n; i++) if (depth[i]) order.push(i);
    order.sort((a, b) => depth[a] - depth[b] || a - b);
    const sum = (arr) => arr.reduce((x, y) => x + y, 0);
    return {
      valid: v.valid, problems: v.problems, solvable: left === 0, order, depth,
      maxDepth: depth.reduce((m, d) => Math.max(m, d), 0),
      initialFree: depth.filter((d) => d === 1).length,
      n,
      avgBlockers: n ? sum(blockers.map((b) => b.length)) / n : 0,
      avgRay: n ? sum(st.geo.map((g) => g.ray.length)) / n : 0,
    };
  }

  // Taps a uniformly random alive arrow each turn; measures how forgiving the level is.
  function randomBot(level, seed, games) {
    const total = games === undefined ? 200 : games;
    const r = rng(seed);
    const s0 = E.createState(level);
    let wins = 0, mistakes = 0;
    for (let g = 0; g < total; g++) {
      let s = s0;
      while (s.status === 'playing') {
        const alive = [];
        for (let i = 0; i < s.alive.length; i++) if (s.alive[i]) alive.push(i);
        s = E.tap(s, alive[Math.floor(r() * alive.length)]).state;
      }
      if (s.status === 'won') wins++;
      mistakes += s.mistakes;
    }
    return { winRate: wins / total, avgMistakes: mistakes / total };
  }

  return { validateLevel, analyze, randomBot };
});

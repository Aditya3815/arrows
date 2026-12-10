(function (root, factory) {
  if (typeof module === 'object' && module.exports) module.exports = factory(require);
  else { root.Arrows = root.Arrows || {}; Object.assign(root.Arrows, factory(function () { return root.Arrows; })); }
})(typeof globalThis !== 'undefined' ? globalThis : this, function (require) {
  const { CONFIG } = require('./config');

  const DIRS = { U: [0, -1], D: [0, 1], L: [-1, 0], R: [1, 0] };
  const SLASH = { R: 'U', U: 'R', L: 'D', D: 'L' };
  const BACKSLASH = { R: 'D', D: 'R', L: 'U', U: 'L' };

  function reflect(dir, t) { return (t === '/' ? SLASH : BACKSLASH)[dir]; }

  function mirrorAt(level, x, y) {
    const ms = level.mirrors || [];
    for (let i = 0; i < ms.length; i++) if (ms[i].x === x && ms[i].y === y) return ms[i];
    return null;
  }

  // Cells entered after (x,y) going `dir`; mirrors turn the ray; stops at the board edge or on a repeat.
  function rayFrom(level, x, y, dir) {
    const cells = [];
    const seen = new Set();
    let cx = x, cy = y, d = dir;
    for (;;) {
      cx += DIRS[d][0]; cy += DIRS[d][1];
      if (cx < 0 || cy < 0 || cx >= level.W || cy >= level.H) return { cells, exitDir: d, status: 'exits' };
      const key = cx + ',' + cy + ',' + d;
      if (seen.has(key)) return { cells, exitDir: d, status: 'loop' };
      seen.add(key);
      cells.push([cx, cy]);
      const m = mirrorAt(level, cx, cy);
      if (m) d = reflect(d, m.t);
    }
  }

  function geometry(level, arrow) {
    const head = arrow.cells[arrow.cells.length - 1];
    const r = rayFrom(level, head[0], head[1], arrow.dir);
    const own = new Set(arrow.cells.map((c) => c[0] + ',' + c[1]));
    const selfHit = r.cells.some((c) => own.has(c[0] + ',' + c[1]));
    return { ray: r.cells, exitDir: r.exitDir, status: r.status, selfHit };
  }

  function createState(level) {
    const owner = new Map();
    level.arrows.forEach((a) => a.cells.forEach((c) => owner.set(c[0] + ',' + c[1], a.id)));
    return {
      level,
      geo: level.arrows.map((a) => geometry(level, a)),
      owner,
      alive: level.arrows.map(() => true),
      hearts: level.hearts === undefined ? CONFIG.HEARTS : level.hearts,
      status: 'playing', failReason: null, mistakes: 0, moves: 0,
    };
  }

  function clone(s) {
    return {
      level: s.level, geo: s.geo, owner: s.owner, alive: s.alive.slice(),
      hearts: s.hearts, status: s.status, failReason: s.failReason, mistakes: s.mistakes, moves: s.moves,
    };
  }

  function blockersOf(state, id) {
    const out = new Set();
    for (const c of state.geo[id].ray) {
      const o = state.owner.get(c[0] + ',' + c[1]);
      if (o !== undefined && o !== id && state.alive[o]) out.add(o);
    }
    return Array.from(out).sort((a, b) => a - b);
  }

  function isFree(state, id) {
    const g = state.geo[id];
    return state.alive[id] && g.status === 'exits' && !g.selfHit && blockersOf(state, id).length === 0;
  }

  function freeArrows(state) {
    const out = [];
    for (let i = 0; i < state.alive.length; i++) if (isFree(state, i)) out.push(i);
    return out;
  }

  function firstObstacleIndex(state, id) {
    const ray = state.geo[id].ray;
    for (let i = 0; i < ray.length; i++) {
      const o = state.owner.get(ray[i][0] + ',' + ray[i][1]);
      if (o !== undefined && state.alive[o]) return i;
    }
    return 0;
  }

  function tap(state, id) {
    if (state.status !== 'playing' || !Number.isInteger(id) || id < 0 || id >= state.alive.length || !state.alive[id]) {
      throw new Error('illegal');
    }
    const n = clone(state);
    n.moves++;
    const events = [];
    if (isFree(state, id)) {
      n.alive[id] = false;
      events.push({ t: 'slide', id });
      if (!n.alive.some(Boolean)) { n.status = 'won'; events.push({ t: 'win' }); }
    } else {
      n.hearts--; n.mistakes++;
      events.push({ t: 'blocked', id, blockers: blockersOf(state, id), gap: firstObstacleIndex(state, id) });
      events.push({ t: 'heart', hearts: n.hearts });
      if (n.hearts <= 0) { n.status = 'failed'; n.failReason = 'hearts'; events.push({ t: 'fail', reason: 'hearts' }); }
    }
    return { state: n, events };
  }

  // The free arrow that is the only remaining blocker for the most other arrows (ties: lowest id).
  function hintArrow(state) {
    if (state.status !== 'playing') return null;
    const free = freeArrows(state);
    if (!free.length) return null;
    const score = new Map(free.map((f) => [f, 0]));
    for (let x = 0; x < state.alive.length; x++) {
      if (!state.alive[x] || score.has(x)) continue;
      const b = blockersOf(state, x);
      if (b.length === 1 && score.has(b[0])) score.set(b[0], score.get(b[0]) + 1);
    }
    let best = free[0];
    for (const f of free) if (score.get(f) > score.get(best)) best = f;
    return best;
  }

  return { DIRS, reflect, rayFrom, geometry, createState, blockersOf, isFree, freeArrows, tap, hintArrow };
});

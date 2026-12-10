(function (root, factory) {
  if (typeof module === 'object' && module.exports) module.exports = factory(require);
  else { root.Arrows = root.Arrows || {}; Object.assign(root.Arrows, factory(function () { return root.Arrows; })); }
})(typeof globalThis !== 'undefined' ? globalThis : this, function (require) {
  const E = require('./engine');

  // The path an arrow travels when it slides out: its own cells, the ray, then off the board.
  function traceFor(level, arrow) {
    const g = E.geometry(level, arrow);
    const out = arrow.cells.map((c) => [c[0], c[1]]).concat(g.ray.map((c) => [c[0], c[1]]));
    const last = out[out.length - 1];
    const d = E.DIRS[g.exitDir];
    for (let i = 1; i <= arrow.cells.length + 1; i++) out.push([last[0] + d[0] * i, last[1] + d[1] * i]);
    return out;
  }

  // Cell coordinates (not pixels) of each body segment, tail to head, when the head has advanced s cells.
  function posesAt(trace, len, s) {
    const out = [];
    const lastIdx = trace.length - 1;
    const adv = Math.max(0, s);   // a frame timestamp can precede the tap time; never go backwards
    for (let k = 0; k < len; k++) {
      const p = Math.min(k + adv, lastIdx);
      const i = Math.floor(p), f = p - i;
      const a = trace[i], b = trace[Math.min(i + 1, lastIdx)];
      out.push({ x: a[0] + (b[0] - a[0]) * f, y: a[1] + (b[1] - a[1]) * f });
    }
    return out;
  }

  function slideMs(trace, len, cps) { return (trace.length - len) / cps * 1000; }
  function bumpMs(gap) { return 120 + 35 * Math.min(gap, 8); }
  function bumpProgress(gap, u) { return (Math.min(gap, 8) + 0.3) * Math.sin(Math.PI * u); }

  return { traceFor, posesAt, slideMs, bumpMs, bumpProgress };
});

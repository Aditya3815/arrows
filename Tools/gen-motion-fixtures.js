// Generates Assets/Arrows/Tests/Fixtures/motion-fixtures.json from the JS oracle (Docs/reference-js/motion.js).
// Usage (project root):  node Tools/gen-motion-fixtures.js
// Docs/reference-js is never modified: engine.js asks for './config' (not shipped), which is stubbed here.
const fs = require('fs');
const path = require('path');
const Module = require('module');

const root = path.resolve(__dirname, '..');
const origLoad = Module._load;
Module._load = function (request, parent, isMain) {
  if (request === './config') return { CONFIG: { HEARTS: 3 } };
  return origLoad.apply(this, arguments);
};
const M = require(path.join(root, 'Docs/reference-js/motion.js'));
Module._load = origLoad;

const fixtures = JSON.parse(fs.readFileSync(path.join(root, 'Assets/Arrows/Tests/Fixtures/fixtures.json'), 'utf8'));
const r = (x) => Math.round(x * 1e9) / 1e9;
const uniq = (a) => Array.from(new Set(a));

const cases = [];
fixtures.levels.forEach((level, li) => {
  level.arrows.forEach((a) => {
    const trace = M.traceFor(level, a);
    const len = a.cells.length;
    const n = trace.length;
    const ss = uniq([-1, 0, 0.25, 0.5, 1, 1.7, 2.999, n - len - 0.5, n - len, n - len + 0.5, n - 1, n, n + 5]);
    cases.push({
      level: li,
      arrow: a.id,
      trace,
      poses: ss.map((s) => ({ s, p: M.posesAt(trace, len, s).map((q) => [r(q.x), r(q.y)]) })),
      slide: [7.5, 10, 20].map((cps) => ({ cps, ms: r(M.slideMs(trace, len, cps)) })),
    });
  });
});

const us = [0, 0.1, 0.25, 0.5, 0.75, 1];
const bump = [];
for (let gap = 0; gap <= 12; gap++) bump.push({ gap, ms: r(M.bumpMs(gap)), progress: us.map((u) => ({ u, v: r(M.bumpProgress(gap, u)) })) });

const out = { version: 1, generatedFrom: 'Docs/reference-js/motion.js via Tools/gen-motion-fixtures.js', cases, bump };
const file = path.join(root, 'Assets/Arrows/Tests/Fixtures/motion-fixtures.json');
fs.writeFileSync(file, JSON.stringify(out));
console.log('wrote', path.relative(root, file), cases.length, 'arrow cases,', bump.length, 'bump gaps,', (fs.statSync(file).size / 1024).toFixed(0) + ' KB');

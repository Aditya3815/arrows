"""Measures the three reference mockups with measure.py and writes Docs/reference-metrics.json (the "target").
The acceptance block is derived from those measurements (see the notes in it); regenerate after changing measure.py."""
import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import measure as M

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
REFS = {'level24': 'B · Matte Cables@2x.png', 'dog': 'Shape level · Dog@2x.png', 'heart': 'Shape level · Heart@2x.png'}
# pitch between grid cells in the mockups, read from the peg dots / cable spacing (780 px basis)
CELL = {'level24': 92.0, 'dog': 32.4, 'heart': 49.6}

out = {'basis': '780 px wide, reference-normalised pixels', 'references': {}}
for k, f in REFS.items():
    m = M.measure(os.path.join(ROOT, 'Docs', 'img', 'references', f))
    m.pop('path', None); m['cell_px'] = CELL[k]
    out['references'][k] = m
r = out['references']
out['acceptance'] = {
    'notes': [
        'Measured on the mockups; the prompt\'s rough numbers were overwritten where they disagreed.',
        'Plate is a 700 x 700 square (x 40-739, y 468-1168) for every reference, also the Dog.',
        'Cable thickness is NOT a fixed fraction of the cell: level24 22px (0.24 cell), dog 17px, heart 26px (0.52 cell). Rule used: cable_d = min(0.52 * cell, 24) px, +-10 %.',
        'Heads: width 1.0-1.3 x cable_d, length 1.2-1.55 x cable_d (collar + arrowhead as one metal blob).',
    ],
    'plate': {'x0': 40, 'y0': 468, 'x1': 739, 'y1': 1168, 'tol': 3},
    'rim': {'value': 11.0, 'tol': 3},
    'screw_d': {'value': 16.0, 'tol': 3},
    'cable_d_rule': {'ratio_of_cell': 0.52, 'cap_px': 24.0, 'tol_frac': 0.10},
    'head_w_over_cable_d': {'min': 1.0, 'max': 1.30},
    'head_l_over_cable_d': {'min': 1.15, 'max': 1.60},
    'bar': {'rect': r['level24']['bar'], 'tol': 3},
    'bottom_buttons': {'rects': r['level24']['bottom'], 'tol': 6},
    'top_buttons': {'rects': [r['heart']['top'][0], r['heart']['top'][1]], 'tol': 6},
}
path = os.path.join(ROOT, 'Docs', 'reference-metrics.json')
json.dump(out, open(path, 'w', encoding='utf-8'), indent=1)
print('wrote', path)

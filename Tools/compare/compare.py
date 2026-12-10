"""Side-by-side reference vs capture plus the measured numbers (harness H2).
Usage: python compare.py <capture.png> <level24|dog|heart> <round> <name> [--cell <px at capture resolution>] [--meta <meta.json>]
Writes Docs/img/compare/r<round>-<name>.png (left = reference, right = ours) and r<round>-<name>.json, prints a PASS/FAIL table.
Acceptance comes from Docs/reference-metrics.json ("acceptance"); the measuring code is measure.py, the same for both images."""
import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import measure as M
from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
REF_FILES = {'level24': 'B · Matte Cables@2x.png', 'dog': 'Shape level · Dog@2x.png', 'heart': 'Shape level · Heart@2x.png'}


def rect_ok(a, b, tol):
    return a is not None and b is not None and all(abs(x - y) <= tol for x, y in zip(a, b))


def evaluate(m, acc, cell780):
    rows = []

    def add(name, target, measured, ok):
        rows.append({'item': name, 'target': target, 'measured': measured, 'status': 'PASS' if ok else 'FAIL'})

    p = m.get('plate'); a = acc['plate']
    tp = [a['x0'], a['y0'], a['x1'], a['y1']]
    add('plate rect', '%s +-%d' % (tp, a['tol']), p, rect_ok(p, tp, a['tol']))
    if p:
        w, h = p[2] - p[0] + 1, p[3] - p[1] + 1
        add('plate square', 'w == h (+-%d)' % a['tol'], '%dx%d' % (w, h), abs(w - h) <= a['tol'])
    r = acc['rim']; add('rim px', '%.0f +-%d' % (r['value'], r['tol']), m.get('rim'), m.get('rim') is not None and abs(m['rim'] - r['value']) <= r['tol'])
    s = acc['screw_d']; add('screw diameter px', '%.0f +-%d' % (s['value'], s['tol']), m.get('screw_d'), m.get('screw_d') is not None and abs(m['screw_d'] - s['value']) <= s['tol'])
    c = acc['cable_d_rule']
    if cell780:
        tgt = min(c['ratio_of_cell'] * cell780, c['cap_px'])
        add('cable diameter px', '%.1f +-%d%% (cell %.1f px)' % (tgt, c['tol_frac'] * 100, cell780), m.get('cable_d'),
            m.get('cable_d') is not None and abs(m['cable_d'] - tgt) <= tgt * c['tol_frac'])
    cd = m.get('cable_d')
    if cd and m.get('head_w'):
        wr = m['head_w'] / cd; lr = m['head_l'] / cd
        hw = acc['head_w_over_cable_d']; hl = acc['head_l_over_cable_d']
        add('head width / cable d', '%.2f-%.2f' % (hw['min'], hw['max']), round(wr, 2), hw['min'] <= wr <= hw['max'])
        add('head length / cable d', '%.2f-%.2f' % (hl['min'], hl['max']), round(lr, 2), hl['min'] <= lr <= hl['max'])
    else:
        add('heads found', '>=1', m.get('heads'), False)
    b = acc['bar']; add('progress bar rect', '%s +-%d' % (b['rect'], b['tol']), m.get('bar'), rect_ok(m.get('bar'), b['rect'], b['tol']))
    bb = acc['bottom_buttons']; mb = m.get('bottom') or [None, None]
    for i in range(2): add('bottom button %d' % (i + 1), '%s +-%d' % (bb['rects'][i], bb['tol']), mb[i], rect_ok(mb[i], bb['rects'][i], bb['tol']))
    tb = acc['top_buttons']; mt = m.get('top') or [None, None]
    for i in range(2): add('top button %d' % (i + 1), '%s +-%d' % (tb['rects'][i], tb['tol']), mt[i], rect_ok(mt[i], tb['rects'][i], tb['tol']))
    return rows


def main():
    args = sys.argv[1:]
    cap, ref, rnd, name = args[0], args[1], args[2], args[3]
    cell = None; meta = None
    if '--cell' in args: cell = float(args[args.index('--cell') + 1])
    if '--meta' in args: meta = json.load(open(args[args.index('--meta') + 1]))
    refs = json.load(open(os.path.join(ROOT, 'Docs', 'reference-metrics.json')))
    acc = refs['acceptance']
    ours = M.measure(cap)
    cell780 = None
    if meta: cell780 = meta['cellPx'] * 780.0 / meta['screenW']
    elif cell: cell780 = cell * 780.0 / Image.open(cap).width
    rows = evaluate(ours, acc, cell780)
    refm = refs['references'][ref]

    L = Image.open(os.path.join(ROOT, 'Docs', 'img', 'references', REF_FILES[ref])).convert('RGB')
    R = Image.open(cap).convert('RGB')
    R = R.resize((780, round(R.height * 780 / R.width)), Image.LANCZOS)
    L = L.resize((780, round(L.height * 780 / L.width)), Image.LANCZOS)
    h = max(L.height, R.height)
    out = Image.new('RGB', (1580, h), (60, 60, 60))
    out.paste(L, (0, 0)); out.paste(R, (800, 0))
    d = ImageDraw.Draw(out)
    d.text((10, 8), 'REFERENCE ' + ref, fill=(255, 255, 255)); d.text((810, 8), 'OURS r%s %s' % (rnd, name), fill=(255, 255, 255))
    if ours.get('plate'):
        p = ours['plate']; d.rectangle([800 + p[0], p[1], 800 + p[2], p[3]], outline=(255, 0, 255))
    rp = refm['plate']; d.rectangle([rp[0], rp[1], rp[2], rp[3]], outline=(255, 0, 255))
    odir = os.path.join(ROOT, 'Docs', 'img', 'compare'); os.makedirs(odir, exist_ok=True)
    out.save(os.path.join(odir, 'r%s-%s.png' % (rnd, name)))
    json.dump({'capture': cap, 'reference': ref, 'ours': ours, 'rows': rows}, open(os.path.join(odir, 'r%s-%s.json' % (rnd, name)), 'w'), indent=1)
    npass = sum(r['status'] == 'PASS' for r in rows)
    for r in rows: print('%-24s %-34s %-28s %s' % (r['item'], r['target'], str(r['measured']), r['status']))
    print('%d/%d PASS  -> Docs/img/compare/r%s-%s.png' % (npass, len(rows), rnd, name))


main()

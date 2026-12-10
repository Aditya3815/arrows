"""Harness H3, pixel half. For the bump frames written by CaptureTool (n/ = real feedback, r/ = reduced motion = no recoil, ripple or shudder)
counts the pixels that differ between n/ and r/ inside the head, body (segments 1-3 behind the head) and blocker rectangles.
Thresholds (written to the output so they can be argued with): at 780 px width the smallest movement the eye notices is about 1 px, so
  recoil (head)   : some frame after contact changes >= 2.0 * cable_d pixels  (about a 2 px shift of the head)
  ripple (body)   : >= 1.0 * cable_d pixels                                    (about a 1 px shift)
  shudder (blocker): >= 1.0 * cable_d pixels
Also writes a contact sheet (top: real frames, bottom: difference x4) as Docs/img/capture/blocked-sheet_<name>.png.
Usage: python blocked_check.py <bump_dir> <name>      exit 0 only if every applicable check passes."""
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(__file__))
import measure as M

HEAD_K, RIPPLE_K, SHUDDER_K = 2.0, 1.0, 1.0


def load(p):
    return np.asarray(Image.open(p).convert('RGB')).astype(int)


def count(a, b, rect):
    x0, y0, x1, y1 = rect
    sub = np.abs(a[y0:y1, x0:x1] - b[y0:y1, x0:x1]).sum(axis=2)
    return int((sub > 12).sum())


def main():
    d, name = sys.argv[1], sys.argv[2]
    meta = json.load(open(os.path.join(d, 'bump.json')))
    n = [load(os.path.join(d, 'n', 'f%02d.png' % k)) for k in range(27)]
    r = [load(os.path.join(d, 'r', 'f%02d.png' % k)) for k in range(27)]
    first = int(np.ceil((0 - meta['firstFrameMs']) / meta['frameMs']))     # first frame at or after contact
    img0 = Image.fromarray(n[0].astype('uint8'))
    cd = M.measure(os.path.join(d, 'n', 'f00.png')).get('cable_d') or 0.31 * meta['cellPx']
    out = {'cable_d_px': cd, 'first_frame_after_contact': first, 'thresholds': {'head': HEAD_K * cd, 'ripple': RIPPLE_K * cd, 'shudder': SHUDDER_K * cd}, 'checks': []}

    def check(label, rects, k):
        if not rects: out['checks'].append({'check': label, 'status': 'NOT VERIFIED', 'why': 'no such region (cable too short / nothing blocked)'}); return
        best, bk = 0, -1
        for k2 in range(first, 27):
            c = sum(count(n[k2], r[k2], rc) for rc in rects)
            if c > best: best, bk = c, k2
        ms = meta['firstFrameMs'] + bk * meta['frameMs'] if bk >= 0 else None
        out['checks'].append({'check': label, 'threshold_px': round(k * cd, 1), 'max_changed_px': best, 'at_ms_after_contact': None if ms is None else round(ms),
                              'status': 'PASS' if best >= k * cd else 'FAIL'})

    check('recoil (head)', [meta['headRect']] if meta.get('headRect') else [], HEAD_K)
    check('ripple (body 1-3 behind head)', [meta['bodyRect']] if meta.get('bodyRect') else [], RIPPLE_K)
    check('shudder (blocker)', meta.get('blockerRects') or [], SHUDDER_K)

    # contact sheet
    rects = [meta['headRect']] + ([meta['bodyRect']] if meta.get('bodyRect') else []) + list(meta.get('blockerRects') or [])
    x0 = max(0, min(r_[0] for r_ in rects) - 40); y0 = max(0, min(r_[1] for r_ in rects) - 40)
    x1 = min(n[0].shape[1], max(r_[2] for r_ in rects) + 40); y1 = min(n[0].shape[0], max(r_[3] for r_ in rects) + 40)
    w, h = x1 - x0, y1 - y0
    scale = 2 if w * 9 * 2 < 3600 else 1
    cols = 9; rows = 3
    sheet = Image.new('RGB', (cols * w * scale, rows * 2 * (h * scale + 14)), (40, 40, 40))
    dr = ImageDraw.Draw(sheet)
    for k in range(27):
        cx, cy = (k % cols) * w * scale, (k // cols) * (h * scale + 14) * 2
        tile = Image.fromarray(n[k][y0:y1, x0:x1].astype('uint8')).resize((w * scale, h * scale), Image.NEAREST)
        diff = np.clip(np.abs(n[k][y0:y1, x0:x1] - r[k][y0:y1, x0:x1]).sum(axis=2) * 4, 0, 255).astype('uint8')
        dtile = Image.fromarray(diff).convert('RGB').resize((w * scale, h * scale), Image.NEAREST)
        t = meta['firstFrameMs'] + k * meta['frameMs']
        sheet.paste(tile, (cx, cy + 14)); sheet.paste(dtile, (cx, cy + 14 + h * scale + 14))
        dr.text((cx + 3, cy + 1), '%+.0f ms' % t, fill=(255, 255, 255)); dr.text((cx + 3, cy + h * scale + 15), 'diff x4 vs no-recoil', fill=(200, 200, 120))
    odir = os.path.join(os.path.dirname(os.path.dirname(d)), 'capture') if os.path.basename(os.path.dirname(d)) != 'capture' else os.path.dirname(d)
    sheet.save(os.path.join(odir, 'blocked-sheet_%s.png' % name))
    out['sheet'] = 'blocked-sheet_%s.png' % name
    json.dump(out, open(os.path.join(odir, 'blocked-check_%s.json' % name), 'w'), indent=1)
    for c in out['checks']: print(c)
    sys.exit(0 if all(c['status'] == 'PASS' for c in out['checks']) else 1)


main()

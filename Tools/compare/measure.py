"""Pixel measurements used by the look acceptance (harness H2). The SAME code runs on the reference mockups and on our captures.
Every image is normalised to 780 px width first, so numbers are comparable ("ref px").

measure(path) -> dict with:
  plate  [x0,y0,x1,y1]   the board plate (everything lighter than the screen background, big and wide)
  rim    px              plate edge -> inner edge of the frame / the thin inset line (median over many scan lines)
  cable_d px             median thickness of the saturated (coloured) cable pixels
  head_w, head_l px      median short / long side of the metal head blobs (collar + arrowhead together)
  screw_d px             bright blob diameter in the four plate corners
  bar    [x0,y0,x1,y1]   thin progress bar under the plate
  bottom [[...],[...]]   the two bottom buttons, top [[...],[...]] the two top buttons
"""
import json
import sys
from collections import deque

import numpy as np
from PIL import Image

W0 = 780


def load(path):
    im = Image.open(path).convert('RGB')
    scale = W0 / im.width
    if im.width != W0:
        im = im.resize((W0, max(1, round(im.height * scale))), Image.LANCZOS)
    return np.asarray(im).astype(np.int16), scale


def lum(a):
    return (a[..., 0] * 0.299 + a[..., 1] * 0.587 + a[..., 2] * 0.114)


def sat(a):
    mx = a.max(axis=2).astype(float); mn = a.min(axis=2).astype(float)
    return np.where(mx > 0, (mx - mn) / np.maximum(mx, 1), 0)


def longest_run(flags):
    best = (0, -1, -1); start = None
    for i, f in enumerate(list(flags) + [False]):
        if f and start is None: start = i
        if not f and start is not None:
            if i - start > best[0]: best = (i - start, start, i - 1)
            start = None
    return best


def runs(flags):
    out = []; start = None
    for i, f in enumerate(list(flags) + [False]):
        if f and start is None: start = i
        if not f and start is not None: out.append((start, i - 1)); start = None
    return out


def fill_gaps(flags, gap):
    f = np.array(flags, dtype=bool); idx = np.flatnonzero(f)
    for a, b in zip(idx[:-1], idx[1:]):
        if 1 < b - a <= gap + 1: f[a:b] = True
    return f


def find_plate(img, bg):
    diff = np.abs(img - bg).sum(axis=2) > 4
    H, W = diff.shape
    rows = diff[:, :].mean(axis=1) > 0.45
    rows[:250] = False; rows[min(H, 1500):] = False
    n, y0, y1 = longest_run(rows)
    if n < 100: return None
    cols = diff[y0:y1 + 1].mean(axis=0) > 0.45
    n2, x0, x1 = longest_run(cols)
    return [int(x0), int(y0), int(x1), int(y1)]


def rim_width(img, plate, surf):
    """Scan inward from each plate edge along many lines; rim = where the frame ends (colour converges to the play surface) or where a thin
    bright inset line starts when the frame is the same colour as the surface."""
    x0, y0, x1, y1 = plate
    L = lum(img)
    sl = float(lum(surf.reshape(1, 1, 3))[0, 0])
    vals = []

    def scan(profile_rgb):
        d = np.abs(profile_rgb - surf).sum(axis=1)
        lum_p = lum(profile_rgb.reshape(-1, 1, 3))[:, 0]
        n = len(d)
        start = 3  # skip anti-aliased corner/edge pixels
        if d[start] > 6:                      # starts inside a differently coloured frame -> ends where surface colour returns
            for i in range(start, n - 3):
                if d[i] <= 6 and d[i + 1] <= 6 and d[i + 2] <= 6: return i
            return None
        for i in range(start, n):             # same colour as the surface -> the thin inset line is the frame edge
            if lum_p[i] >= sl + 8: return i
        return None

    span_x = np.linspace(x0 + 60, x1 - 60, 24).astype(int)
    span_y = np.linspace(y0 + 60, y1 - 60, 24).astype(int)
    lim = 120
    for x in span_x:
        for rgb in (img[y0:y0 + lim, x], img[y1 - lim + 1:y1 + 1, x][::-1]):
            r = scan(rgb.astype(float));  vals.append(r) if r is not None else None
    for y in span_y:
        for rgb in (img[y, x0:x0 + lim], img[y, x1 - lim + 1:x1 + 1][::-1]):
            r = scan(rgb.astype(float));  vals.append(r) if r is not None else None
    return float(np.median(vals)) if vals else None


def blobs(mask, min_area=1, max_area=10 ** 9):
    H, W = mask.shape
    seen = np.zeros_like(mask, dtype=bool)
    out = []
    ys, xs = np.nonzero(mask)
    for y, x in zip(ys, xs):
        if seen[y, x]: continue
        q = deque([(y, x)]); seen[y, x] = True
        pts = []
        while q:
            cy, cx = q.popleft(); pts.append((cy, cx))
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    ny, nx = cy + dy, cx + dx
                    if 0 <= ny < H and 0 <= nx < W and mask[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True; q.append((ny, nx))
        if min_area <= len(pts) <= max_area:
            a = np.array(pts)
            out.append({'area': len(pts), 'y0': int(a[:, 0].min()), 'y1': int(a[:, 0].max()), 'x0': int(a[:, 1].min()), 'x1': int(a[:, 1].max())})
    return out


def screw_diameter(img, plate):
    x0, y0, x1, y1 = plate
    L = lum(img)
    ds = []
    for cx, cy in ((x0, y0), (x1, y0), (x0, y1), (x1, y1)):
        wx0, wx1 = max(0, cx - 34), min(img.shape[1], cx + 34); wy0, wy1 = max(0, cy - 34), min(img.shape[0], cy + 34)
        m = (L[wy0:wy1, wx0:wx1] > 100) & (sat(img[wy0:wy1, wx0:wx1]) < 0.15)
        bl = blobs(m, 20, 1200)
        if bl:
            b = max(bl, key=lambda t: t['area'])
            ds.append(max(b['x1'] - b['x0'] + 1, b['y1'] - b['y0'] + 1))
    return float(np.median(ds)) if ds else None


def cable_diameter(img, plate):
    x0, y0, x1, y1 = plate
    sub = img[y0 + 10:y1 - 10, x0 + 10:x1 - 10]
    m = (sat(sub) > 0.22) & (lum(sub) > 60)
    H, W = m.shape
    hr = np.zeros((H, W), dtype=np.int32); vr = np.zeros((H, W), dtype=np.int32)
    for y in range(H):
        for a, b in runs(m[y]): hr[y, a:b + 1] = b - a + 1
    for x in range(W):
        for a, b in runs(m[:, x]): vr[a:b + 1, x] = b - a + 1
    t = np.minimum(hr, vr)[m]
    t = t[(t > 3) & (t < 60)]
    return float(np.median(t)) if len(t) else None


def heads(img, plate):
    x0, y0, x1, y1 = plate
    sub = img[y0 + 6:y1 - 6, x0 + 6:x1 - 6]
    R, G, B = sub[..., 0], sub[..., 1], sub[..., 2]
    L = lum(sub)
    m = (sat(sub) <= 0.12) & (L >= 90) & (L <= 245) & ((R - B) <= 6) & ((B - R) <= 22)
    bl = blobs(m, 40, 4000)
    res = []
    for b in bl:
        w = b['x1'] - b['x0'] + 1; h = b['y1'] - b['y0'] + 1
        if max(w, h) > 90 or min(w, h) < 8: continue
        res.append((max(w, h), min(w, h)))
    if not res: return None, None, 0
    return float(np.median([r[0] for r in res])), float(np.median([r[1] for r in res])), len(res)


def progress_bar(img, plate, bg):
    x0, y0, x1, y1 = plate
    diff = (np.abs(img - bg).sum(axis=2) > 10)
    best = None
    for y in range(y1 + 6, min(img.shape[0], int(img.shape[0] * 0.86))):
        row = diff[y, 100:680]
        if row.sum() >= 200:
            xs = np.flatnonzero(diff[y]); xs = xs[(xs > 100) & (xs < 680)]
            if best is None: best = [int(xs.min()), y, int(xs.max()), y]
            else: best[1] = min(best[1], y); best[3] = y; best[0] = min(best[0], int(xs.min())); best[2] = max(best[2], int(xs.max()))
        elif best is not None: break
    return best


def buttons(img, bg, y_lo, y_hi, left_range=None, right_range=None):
    L = lum(img); bl = float(lum(bg.reshape(1, 1, 3))[0, 0])
    m = (L > bl + 6)
    H, W = m.shape
    out = []
    ranges = [(0, W // 2), (W // 2, W)]
    for xa, xb in ranges:
        sub = m[y_lo:y_hi, xa:xb]
        rows = fill_gaps(sub.mean(axis=1) > 0.12, 6)
        n, ya, yb = longest_run(rows)
        if n < 30: out.append(None); continue
        band = sub[ya:yb + 1]
        cols = fill_gaps(band.mean(axis=0) > 0.25, 50)
        segs = [s for s in runs(cols) if s[1] - s[0] > 40]
        if not segs: out.append(None); continue
        # the button is the widest segment on this half (title text lies in the middle of the top band)
        seg = max(segs, key=lambda s: s[1] - s[0])
        out.append([int(xa + seg[0]), int(y_lo + ya), int(xa + seg[1]), int(y_lo + yb)])
    return out


def measure(path):
    img, scale = load(path)
    H, W, _ = img.shape
    bg = np.median(img[2:14, 2:14].reshape(-1, 3), axis=0)
    plate = find_plate(img, bg)
    res = {'path': path, 'norm_height': int(H), 'bg': [int(v) for v in bg], 'plate': plate}
    if plate is None: return res
    x0, y0, x1, y1 = plate
    cx0, cy0 = (x0 + x1) // 2, (y0 + y1) // 2
    surf = np.median(img[cy0 - 6:cy0 + 6, cx0 - 6:cx0 + 6].reshape(-1, 3), axis=0)
    # the play-surface colour is the commonest colour inside the plate, which is more robust than the centre pixel
    inner = img[y0 + 40:y1 - 40, x0 + 40:x1 - 40].reshape(-1, 3)
    vals, counts = np.unique(inner, axis=0, return_counts=True)
    surf = vals[counts.argmax()].astype(float)
    res['surface'] = [int(v) for v in surf]
    res['plate_w'] = x1 - x0 + 1; res['plate_h'] = y1 - y0 + 1
    res['rim'] = rim_width(img, plate, surf)
    res['screw_d'] = screw_diameter(img, plate)
    res['cable_d'] = cable_diameter(img, plate)
    hl, hw, hn = heads(img, plate)
    res['head_l'] = hl; res['head_w'] = hw; res['heads'] = hn
    res['bar'] = progress_bar(img, plate, bg)
    res['bottom'] = buttons(img, bg, int(H * 0.82), int(H * 0.985))
    res['top'] = buttons(img, bg, 60, 260)
    return res


if __name__ == '__main__':
    out = [measure(p) for p in sys.argv[1:]]
    print(json.dumps(out if len(out) > 1 else out[0], indent=1))

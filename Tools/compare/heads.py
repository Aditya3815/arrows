"""Head size check used for the mockup measurements: python3 Tools/compare/heads.py <png> ... prints (count, median [short, long] px at 780 wide)
of the silver head blobs. Needs only numpy and Pillow (no OpenCV)."""
import sys
from collections import deque

import numpy as np
from PIL import Image, ImageFilter


def heads(path):
    im = Image.open(path).convert('RGB')
    if im.width != 780:
        im = im.resize((780, round(im.height * 780 / im.width)), Image.LANCZOS)
    a = np.asarray(im).astype(np.int16)
    mx = a.max(2); mn = a.min(2)
    sat = (mx - mn) / np.maximum(mx, 1)
    lum = a[..., 0] * .299 + a[..., 1] * .587 + a[..., 2] * .114
    m = ((sat < 0.18) & (lum > 95))
    m[:440] = False; m[1200:] = False
    mi = Image.fromarray((m * 255).astype(np.uint8))
    mi = mi.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.MinFilter(5))      # morphological closing, 5x5
    m = np.asarray(mi) > 127
    seen = np.zeros_like(m, dtype=bool)
    H, W = m.shape
    out = []
    for y0, x0 in zip(*np.nonzero(m)):
        if seen[y0, x0]: continue
        q = deque([(y0, x0)]); seen[y0, x0] = True; pts = []
        while q:
            y, x = q.popleft(); pts.append((y, x))
            for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)):
                ny, nx = y + dy, x + dx
                if 0 <= ny < H and 0 <= nx < W and m[ny, nx] and not seen[ny, nx]:
                    seen[ny, nx] = True; q.append((ny, nx))
        ys = [p[0] for p in pts]; xs = [p[1] for p in pts]
        w = max(xs) - min(xs) + 1; h = max(ys) - min(ys) + 1; area = len(pts)
        if 150 < area < 2500 and max(w, h) < 70 and min(w, h) > 8 and area / (w * h) > 0.45:
            out.append((min(w, h), max(w, h)))
    out = np.array(out)
    return len(out), (np.median(out, axis=0) if len(out) else None)


if __name__ == '__main__':
    for p in sys.argv[1:]:
        print(p, heads(p))

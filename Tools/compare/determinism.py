"""Compares two capture folders file by file. Prints identical count and, for files that differ, the percentage of pixels that differ.
Usage: python determinism.py <dirA> <dirB> [maxDiffPercent=0.1]   exit 0 = PASS."""
import sys, os, hashlib
import numpy as np
from PIL import Image

def main():
    a, b = sys.argv[1], sys.argv[2]
    limit = float(sys.argv[3]) if len(sys.argv) > 3 else 0.1
    same = diff = missing = 0
    worst = 0.0
    for root, _, files in os.walk(a):
        for f in sorted(files):
            if not f.endswith('.png'): continue
            pa = os.path.join(root, f); pb = os.path.join(b, os.path.relpath(pa, a))
            if not os.path.exists(pb): missing += 1; print('missing', pb); continue
            if hashlib.md5(open(pa, 'rb').read()).digest() == hashlib.md5(open(pb, 'rb').read()).digest(): same += 1; continue
            ia = np.asarray(Image.open(pa).convert('RGB')).astype(int); ib = np.asarray(Image.open(pb).convert('RGB')).astype(int)
            pct = 100.0 * float((np.abs(ia - ib).sum(axis=2) > 0).mean()) if ia.shape == ib.shape else 100.0
            diff += 1; worst = max(worst, pct); print('differs %.4f%% %s' % (pct, f))
    ok = missing == 0 and worst <= limit
    print('byte-identical=%d differing=%d missing=%d worst=%.4f%% limit=%.2f%% -> %s' % (same, diff, missing, worst, limit, 'PASS' if ok else 'FAIL'))
    sys.exit(0 if ok else 1)
main()

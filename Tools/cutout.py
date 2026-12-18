#!/usr/bin/env python3
"""Remove a flat white background (flood fill from the borders), un-blend the white fringe, crop.
Usage: cutout.py in.png out.png [pad]
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage

src, dst = sys.argv[1], sys.argv[2]
pad = int(sys.argv[3]) if len(sys.argv) > 3 else 8
im = np.asarray(Image.open(src).convert("RGB")).astype(np.float32)
mn = im.min(axis=2)
mx = im.max(axis=2)
# background candidates: bright and unsaturated
cand = (mn > 225) & ((mx - mn) < 30)
lab, n = ndimage.label(cand)
border = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))) - {0}
bg = np.isin(lab, list(border))
if len(sys.argv) > 4 and sys.argv[4] == "holes":   # also clear big enclosed white areas (e.g. a ring's hole)
    sizes = ndimage.sum(np.ones_like(mn), lab, range(n + 1))
    big = [i for i in range(1, n + 1) if sizes[i] > 0.01 * mn.size]
    bg |= np.isin(lab, big)
# soft alpha near the edge: distance from white
alpha = np.clip((255 - mn) / 35.0, 0, 1)
near = ndimage.binary_dilation(bg, iterations=3) & ~bg
a = np.where(bg, 0.0, np.where(near, alpha, 1.0))
a = ndimage.gaussian_filter(a, 0.6) * (~bg) + 0  # slight smoothing, keep bg 0
# un-blend white: c = a*fg + (1-a)*255  ->  fg = (c - (1-a)*255)/a
safe = np.maximum(a, 1e-3)[..., None]
fg = np.clip((im - (1 - a)[..., None] * 255) / safe, 0, 255)
out = np.dstack([fg, a * 255]).astype(np.uint8)
ys, xs = np.where(a > 0.02)
y0, y1 = max(ys.min() - pad, 0), min(ys.max() + pad + 1, out.shape[0])
x0, x1 = max(xs.min() - pad, 0), min(xs.max() + pad + 1, out.shape[1])
Image.fromarray(out[y0:y1, x0:x1], "RGBA").save(dst)
print(dst, x1 - x0, "x", y1 - y0)

#!/usr/bin/env python3
"""Procedural scorch-mark decals (burnt ground after explosions). Usage: scorch.py outdir count"""
import sys, numpy as np
from PIL import Image
from scipy import ndimage
out, cnt = sys.argv[1], int(sys.argv[2])
N = 256
y, x = np.mgrid[-1:1:N*1j, -1:1:N*1j]
r, ang = np.hypot(x, y), np.arctan2(y, x)
for i in range(cnt):
    rng = np.random.default_rng(100 + i)
    noise = ndimage.gaussian_filter(rng.random((N, N)), 6); noise = (noise - noise.min()) / np.ptp(noise)
    fine = ndimage.gaussian_filter(rng.random((N, N)), 1.5); fine = (fine - fine.min()) / np.ptp(fine)
    rays = sum(np.cos(ang * f + rng.random() * 6.28) * w for f, w in [(5, .06), (9, .05), (17, .04)])
    edge = 0.62 + rays + (noise - .5) * .35
    a = np.clip((edge - r) / 0.25, 0, 1) ** 1.3
    a *= 0.55 + 0.45 * fine
    # specks thrown outwards
    specks = (fine > 0.78) & (r < 0.95) & (r > edge - 0.05)
    a = np.maximum(a, specks * 0.7)
    c = np.dstack([0.06 + 0.05 * noise, 0.05 + 0.03 * noise, 0.045 + 0.02 * noise])
    # faint orange ember ring near the centre
    c[..., 0] += np.clip(0.25 - r, 0, 1) * fine * 0.6
    img = np.dstack([c, a * 0.9])
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), "RGBA").save(f"{out}/scorch_{i}.png")
print("scorch ok")

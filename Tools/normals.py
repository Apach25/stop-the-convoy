#!/usr/bin/env python3
"""Normal map for a sprite: height = edge bevel (distance from alpha edge) + blurred luminance detail.
Usage: normals.py in.png out_n.png [strength] [tile]   (tile=1 -> wrap edges, for tileable textures)
Output is a tangent-space normal map (+Y up, OpenGL / Unity convention), alpha copied from the sprite.
"""
import sys, numpy as np
from PIL import Image
from scipy import ndimage
src, dst = sys.argv[1], sys.argv[2]
k = float(sys.argv[3]) if len(sys.argv) > 3 else 3.0
tile = len(sys.argv) > 4 and sys.argv[4] == "1"
im = np.asarray(Image.open(src).convert("RGBA")).astype(np.float32) / 255
a = im[..., 3]
lum = im[..., :3] @ np.array([0.3, 0.59, 0.11], np.float32)
mode = "wrap" if tile else "nearest"
h = ndimage.gaussian_filter(lum, 1.2, mode=mode)
if not tile:
    bevel = np.clip(ndimage.distance_transform_edt(a > 0.5) / (0.04 * max(a.shape)), 0, 1)
    h = 0.6 * h + 0.8 * np.sqrt(bevel)
dx = ndimage.sobel(h, 1, mode=mode) / 8
dy = ndimage.sobel(h, 0, mode=mode) / 8
n = np.dstack([-dx * k * 10, dy * k * 10, np.ones_like(h)])
n /= np.linalg.norm(n, axis=2, keepdims=True)
out = np.dstack([(n * 0.5 + 0.5), a if not tile else np.ones_like(a)])
Image.fromarray((out * 255).astype(np.uint8), "RGBA").save(dst)
print(dst)

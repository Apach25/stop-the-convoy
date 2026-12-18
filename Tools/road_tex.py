#!/usr/bin/env python3
"""Clean road strip for RoadView's LineRenderer: light curbs, dark edge lines, asphalt, yellow centre dash.
One tile = one dash period along the road (u), the full road width across (v). Writes road_clean.png + normal."""
import sys, numpy as np
from PIL import Image
out = sys.argv[1]
W, H = 256, 256            # u along, v across
u = (np.arange(W) + 0.5) / W
v = (np.arange(H) + 0.5) / H
U_, V = np.meshgrid(u, v)
d = np.abs(V - 0.5) * 2    # 0 centre, 1 edge
rng = np.random.default_rng(3)
noise = rng.normal(0, 1, (H, W))
noise = (noise + np.roll(noise, 1, 0) + np.roll(noise, 1, 1)) / 3
asphalt = np.array([0.26, 0.28, 0.36])
col = np.ones((H, W, 3)) * asphalt + noise[..., None] * 0.012
curb = (d > 0.86)
edge = (d > 0.8) & (d <= 0.86)
col[curb] = [0.78, 0.82, 0.92]
col[(d > 0.95)] = [0.6, 0.64, 0.76]
col[edge] = [0.16, 0.17, 0.23]
dash = (d < 0.07) & (U_ > 0.1) & (U_ < 0.55)
col[dash] = [1.0, 0.8, 0.18]
height = np.where(curb, 1.0, 0.0) + np.where(dash, 0.25, 0.0)
img = Image.fromarray((np.clip(col, 0, 1) * 255).astype(np.uint8), "RGB")
img.save(f"{out}/road_clean.png")
# normal from height (bevels on curb and dash)
from scipy.ndimage import gaussian_filter
h = gaussian_filter(height, 1.5, mode="wrap")
gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 3
gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 3
n = np.dstack([-gx, gy, np.ones_like(h)])
n /= np.linalg.norm(n, axis=2, keepdims=True)
Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8), "RGB").save(f"{out}/Normals/road_clean_n.png")
print("road ok")

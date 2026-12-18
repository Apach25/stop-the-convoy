#!/bin/zsh
# raw/*.png -> Assets/Resources/Sprites/*.png (cut-out, rotated, resized) + normal maps in Sprites/Normals.
cd "$(dirname "$0")"; PY=.venv/bin/python; OUT=../Assets/Resources/Sprites; mkdir -p $OUT $OUT/Normals cut
for n in truck truck_heavy turret_base turret_head core explosion \
         enemy_buggy enemy_apc enemy_shield enemy_drone enemy_boss truck_wreck debris casing; do
  [ -f raw/$n.png ] && $PY cutout.py raw/$n.png cut/$n.png 6
done
[ -f raw/core_shell.png ] && $PY cutout.py raw/core_shell.png cut/core_shell.png 6 holes
$PY scorch.py $OUT 3
$PY - <<'PY'
from PIL import Image
import numpy as np, os
from scipy import ndimage
out = "../Assets/Resources/Sprites"
def save(src, name, rot=0, maxside=512):
    if isinstance(src, str) and not os.path.exists(src): return None
    im = Image.open(src).convert("RGBA") if isinstance(src, str) else src
    if rot: im = im.rotate(rot, expand=True)
    im.thumbnail((maxside, maxside), Image.LANCZOS)
    im.save(f"{out}/{name}.png"); return im
def seamless(im, axis, band):
    """Cross-fade the far edge into the near one and crop it off: the result tiles along `axis`."""
    a = np.asarray(im.convert("RGB")).astype(np.float32)
    if axis == 1: a = a.transpose(1, 0, 2)
    t = np.linspace(0, 1, band)[:, None, None]
    a[:band] = a[:band] * t + a[-band:] * (1 - t)
    a = a[:-band]
    if axis == 1: a = a.transpose(1, 0, 2)
    return Image.fromarray(a.astype(np.uint8))
# vehicles: generated front-up, game wants front-right (enemy_apc was drawn front-down)
for n in ["truck", "truck_heavy", "enemy_buggy", "enemy_shield", "enemy_boss", "truck_wreck", "enemy_drone"]:
    save(f"cut/{n}.png", n, rot=-90)
save("cut/enemy_apc.png", "enemy_apc", rot=90)
for n in ["turret_base", "turret_head", "core", "explosion", "core_shell"]: save(f"cut/{n}.png", n)
# energy orb cut out of the full core sprite (bright warm pixels around the centre), soft round edge
if os.path.exists("cut/core.png"):
    c = Image.open("cut/core.png").convert("RGBA"); A = np.asarray(c).astype(np.float32)
    H, W = A.shape[:2]; yy, xx = np.mgrid[:H, :W]; r = np.hypot(xx - W / 2, yy - H / 2) / (min(H, W) / 2)
    warm = (A[..., 0] > 200) & (A[..., 1] > 90) & (A[..., 2] < 140)
    R = np.percentile(r[warm & (r < 0.8)], 97)
    A[..., 3] = 255 * np.clip((R - r) / 0.04, 0, 1)
    k = int(R * min(H, W) / 2) + 4
    save(Image.fromarray(A.astype(np.uint8)).crop((W // 2 - k, H // 2 - k, W // 2 + k, H // 2 + k)), "core_orb", maxside=256)
    print("orb radius", R)
save("cut/casing.png", "casing", maxside=96)
# debris sheet -> separate pieces
if os.path.exists("cut/debris.png"):
    d = Image.open("cut/debris.png").convert("RGBA"); A = np.asarray(d)[..., 3] > 20
    lab, k = ndimage.label(ndimage.binary_dilation(A, iterations=4))
    sl = sorted(ndimage.find_objects(lab), key=lambda s: -(s[0].stop - s[0].start) * (s[1].stop - s[1].start))[:4]
    for i, s in enumerate(sl): save(d.crop((s[1].start, s[0].start, s[1].stop, s[0].stop)), f"debris_{i}", maxside=160)
save("raw/floor_tile.png", "floor_tile", maxside=512)
if os.path.exists("raw/road_arrows.png"):
    save(seamless(Image.open("raw/road_arrows.png"), 1, 96), "road_tile", maxside=512)
if os.path.exists("raw/wall_panel.png"):
    w = Image.open("raw/wall_panel.png").convert("RGB"); g = np.asarray(w).min(axis=2) < 200
    ys, xs = np.where(g); x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    m = int((y1 - y0) * 0.06)   # drop the top/bottom frame so the strip can repeat
    save(seamless(w.crop((x0 + 2, y0 + m, x1 - 1, y1 - m)), 0, 64), "wall_panel", maxside=512)
PY
# normal maps (sprites: bevel + detail; tiles: wrap edges)
for f in $OUT/*.png; do
  n=${f:t:r}
  case $n in floor_tile|road_tile|wall_panel) $PY normals.py $f $OUT/Normals/${n}_n.png 2.0 1 >/dev/null;;
             explosion|scorch_*) ;;
             *) $PY normals.py $f $OUT/Normals/${n}_n.png 3.0 >/dev/null;; esac
done
ls $OUT | wc -l; ls $OUT/Normals | wc -l

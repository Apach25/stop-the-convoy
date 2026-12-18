#!/usr/bin/env python3
"""Packs Tools/blender/props.py frames for Unity.  Usage: make_props.py <frames_dir> <Assets/Resources/Sprites/Props>
  turret_base.png, turret_head.png (8x4 sheet, frame i = i*11.25 deg), core_body.png, core_dead.png,
  core_ring.png (4x4 sheet, animation), wall_l.png, wall_r.png, gate_post.png; normals in Normals/<name>_n.png."""
import os, sys
from PIL import Image

src, dst = sys.argv[1], sys.argv[2]
os.makedirs(os.path.join(dst, "Normals"), exist_ok=True)
FLAT = (128, 128, 255, 255)


def load(*p):
    return Image.open(os.path.join(src, *p)).convert("RGBA")


def sheet(frames, cols, bg=(0, 0, 0, 0)):
    fw, fh = frames[0].size
    rows = (len(frames) + cols - 1) // cols
    s = Image.new("RGBA", (fw * cols, fh * rows), bg)
    for i, f in enumerate(frames):
        s.paste(f, ((i % cols) * fw, (i // cols) * fh))
    return s


def save(img, name):
    img.save(os.path.join(dst, name), optimize=True)
    print("wrote", name, img.size)


save(load("turret_base", "color_00.png"), "turret_base.png")
save(load("turret_base", "normal_00.png"), "Normals/turret_base_n.png")
save(sheet([load("turret_head", f"color_{i:02d}.png") for i in range(32)], 8), "turret_head.png")
save(sheet([load("turret_head", f"normal_{i:02d}.png") for i in range(32)], 8, FLAT), "Normals/turret_head_n.png")

save(load("core", "body_00.png"), "core_body.png")
save(load("core", "dead_00.png"), "core_dead.png")
n = load("core", "normal_00.png")
save(n, "Normals/core_body_n.png")
save(n, "Normals/core_dead_n.png")
save(sheet([load("core", f"ring_{i:02d}.png") for i in range(16)], 4), "core_ring.png")

for w in ("wall_l", "wall_r", "gate_post"):
    save(load(w, "color_00.png"), f"{w}.png")
    save(load(w, "normal_00.png"), f"Normals/{w}_n.png")

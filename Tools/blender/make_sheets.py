#!/usr/bin/env python3
"""Packs Tools/blender/units.py frames into 4x4 sprite sheets for Unity (frame i = angle i*22.5 deg, row-major
from the top-left). Usage: make_sheets.py <frames_dir> <Assets/Resources/Sprites/Units>
Writes <unit>.png (color), <unit>_burnt.png and Normals/<unit>_n.png (imported as NormalMap)."""
import os, sys
from PIL import Image

src, dst = sys.argv[1], sys.argv[2]
os.makedirs(os.path.join(dst, "Normals"), exist_ok=True)
for unit in sorted(os.listdir(src)):
    for kind, out in (("color", f"{unit}.png"), ("burnt", f"{unit}_burnt.png"), ("normal", f"Normals/{unit}_n.png")):
        frames = [Image.open(os.path.join(src, unit, f"{kind}_{i:02d}.png")).convert("RGBA") for i in range(16)]
        fw, fh = frames[0].size
        bg = (128, 128, 255, 255) if kind == "normal" else (0, 0, 0, 0)
        sheet = Image.new("RGBA", (fw * 4, fh * 4), bg)
        for i, f in enumerate(frames):
            sheet.paste(f, ((i % 4) * fw, (i // 4) * fh))
        sheet.save(os.path.join(dst, out), optimize=True)
    print("sheet", unit)

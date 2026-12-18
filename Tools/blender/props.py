"""Stop the Convoy: pre-rendered 3/4-view props in the same style as units.py (same camera tilt, toon ramp, outline).

  turret_base  1 frame                       static platform
  turret_head  32 directions (+X = frame 0, counter-clockwise, 11.25 deg steps), muzzle at (MUZZLE_X, 0, MUZZLE_Z)
  core         body (1 frame) + body_dead (burnt) + ring (16 frames, gyroscope rings, holdout against the body)
  wall_l/r     seamless vertical tile (left / right wall), period WALL_T metres along Y
  gate_post    hazard-striped pylon placed at the ends of every wall segment

Each also gets a normal pass (camera-space normals = normal map for URP Light2D) except the ring.
Frames: <out>/<prop>/<pass>_NN.png.  Sheets: make_props.py.

Run: Blender -b --factory-startup -P Tools/blender/props.py -- <out_dir> [prop,prop,...]
"""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import units as U
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0] if argv else "/tmp/cg_props")
ONLY = argv[1].split(",") if len(argv) > 1 else None

E = math.radians(U.ELEVATION)
TURRET_ORTHO = 4.8
CORE_ORTHO = 4.0
HEAD_DIRS = 32
RING_FRAMES = 16
MUZZLE_X, MUZZLE_Z = 1.95, 1.0

# wall tile: frame WALL_W metres wide; its height on screen (WALL_T * sin E) must be a whole number of pixels
WALL_W = 2.4
WALL_PX_W, WALL_PX_H = 512, 416
WALL_T = WALL_W * (WALL_PX_H / WALL_PX_W) / math.sin(E)     # ~2.47 m of wall per tile
WALL_DEPTH = 2.0                                             # wall occupies x in [-2, 0] (inner edge at 0, left wall)


def mats():
    t = U.toon
    return {
        "steel": t("Steel", (0.22, 0.42, 0.66)),
        "steel_light": t("SteelLight", (0.38, 0.62, 0.86)),
        "steel_dark": t("SteelDark", (0.12, 0.2, 0.32)),
        "metal": t("Metal", (0.24, 0.26, 0.31)),
        "gun": t("Gun", (0.17, 0.18, 0.21)),
        "armor": t("Armor", (0.42, 0.44, 0.5)),
        "stripe": t("Stripe", (1.0, 0.78, 0.1)),
        "cyan": t("Cyan", (0.25, 0.9, 1.0), emission=3.0),
        "amber": t("AmberGlow", (1.0, 0.62, 0.15), emission=3.0),
        "orb": orb_mat(),
        "red_glow": t("RedGlow", (1.0, 0.18, 0.1), emission=3.0),
        "burnt": t("Burnt", (0.13, 0.12, 0.12)),
        "soot": t("Soot", (0.05, 0.05, 0.05)),
        "ember": t("Ember", (1.0, 0.35, 0.05), emission=2.0),
        "hazard": hazard_mat(),
    }


def orb_mat():
    """Energy orb: hot white-yellow centre fading to deep amber at the rim (LayerWeight facing)."""
    m = bpy.data.materials.new("Orb")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs[0].default_value = 0.5
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    els = ramp.color_ramp.elements
    els[0].position, els[0].color = 0.0, (1.0, 0.95, 0.75, 1)
    els[1].position, els[1].color = 0.85, (0.95, 0.32, 0.03, 1)
    mid = els.new(0.4); mid.color = (1.0, 0.66, 0.18, 1)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs[1].default_value = 1.0
    nt.links.new(lw.outputs["Facing"], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], em.inputs[0])
    nt.links.new(em.outputs[0], out.inputs[0])
    return m


def hazard_mat():
    """Toon material with diagonal yellow/black stripes in object space."""
    m = U.toon("Hazard", (1, 1, 1))
    nt = m.node_tree
    mix = next(n for n in nt.nodes if n.type == "MIX")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    add = nt.nodes.new("ShaderNodeMath"); add.operation = "ADD"
    mul = nt.nodes.new("ShaderNodeMath"); mul.operation = "MULTIPLY"; mul.inputs[1].default_value = 3.2
    frac = nt.nodes.new("ShaderNodeMath"); frac.operation = "FRACT"
    gt = nt.nodes.new("ShaderNodeMath"); gt.operation = "GREATER_THAN"; gt.inputs[1].default_value = 0.5
    col = nt.nodes.new("ShaderNodeMix"); col.data_type = "RGBA"
    U._input(col, "A_Color").default_value = (1.0, 0.78, 0.1, 1)
    U._input(col, "B_Color").default_value = (0.06, 0.06, 0.07, 1)
    nt.links.new(tc.outputs["Object"], sep.inputs[0])
    nt.links.new(sep.outputs[0], add.inputs[0])
    nt.links.new(sep.outputs[2], add.inputs[1])
    nt.links.new(add.outputs[0], mul.inputs[0])
    nt.links.new(mul.outputs[0], frac.inputs[0])
    nt.links.new(frac.outputs[0], gt.inputs[0])
    nt.links.new(gt.outputs[0], U._input(col, "Factor_Float"))
    nt.links.new(next(o for o in col.outputs if o.identifier == "Result_Color"), U._input(mix, "B_Color"))
    return m


def holdout_mat():
    m = bpy.data.materials.new("Holdout")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    h = nt.nodes.new("ShaderNodeHoldout")
    nt.links.new(h.outputs[0], out.inputs[0])
    return m


def scene(ortho, res=(U.RES, U.RES)):
    U.reset(ortho, res)
    U.OUTLINE_MAT = U.outline_mat()
    U.NORMAL_MAT = U.normal_mat()
    U.MATS = mats()
    return U.MATS


def octa(u, r, depth, z, mat, bevel=0.05, outline=True):
    o = U.cyl(u, r, depth, (0, 0, z), mat, axis="Z", bevel=bevel, verts=8, outline=outline)
    o.rotation_euler.z = math.pi / 8
    return o


def burnt_for(base):
    if base in ("Cyan", "AmberGlow", "Orb", "RedGlow", "Orb.001"):
        return "soot" if base == "Orb" else "ember"
    return "burnt"


def set_pass(u, kind, holdout=None):
    """kind: color | normal | burnt | holdout."""
    sc = bpy.context.scene
    for o in u.parts:
        slots = o.material_slots
        if o.get("base_mat") is None:
            o["base_mat"] = slots[0].material.name
        base = o["base_mat"]
        sol = o.modifiers.get("Outline")
        if sol:
            sol.show_render = kind in ("color", "burnt", "holdout")
        if kind == "color":
            slots[0].material = bpy.data.materials[base]
            if len(slots) > 1: slots[1].material = U.OUTLINE_MAT
        elif kind == "normal":
            slots[0].material = U.NORMAL_MAT
        elif kind == "burnt":
            slots[0].material = U.MATS[burnt_for(base)]
        elif kind == "holdout":
            for s in slots: s.material = holdout
    normal = kind == "normal"
    sc.render.film_transparent = not normal
    try:
        sc.view_settings.view_transform = "Raw" if normal else "Standard"
    except TypeError:
        sc.view_settings.view_transform = "Standard"


def shoot(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def hide(u, hidden):
    for o in u.parts:
        o.hide_render = hidden


# ---------------------------------------------------------------- turret

def turret_base():
    M = U.MATS
    u = U.Unit("turret_base")
    for a in range(4):                                   # feet at the diagonals
        ang = math.radians(45 + a * 90)
        U.box(u, (0.7, 0.55, 0.3), (math.cos(ang) * 1.25, math.sin(ang) * 1.25, 0.15), M["steel_dark"], 0.06,
              rot=(0, 0, ang))
        U.box(u, (0.36, 0.42, 0.06), (math.cos(ang) * 1.38, math.sin(ang) * 1.38, 0.31), M["hazard"], 0.02,
              rot=(0, 0, ang), outline=False)
    octa(u, 1.42, 0.36, 0.2, M["steel"], 0.07)
    for a in range(8):                                   # neon strips on the side faces
        ang = math.radians(a * 45)
        U.box(u, (0.05, 0.62, 0.07), (math.cos(ang) * 1.335, math.sin(ang) * 1.335, 0.22), M["cyan"], 0.01,
              rot=(0, 0, ang), outline=False)
    octa(u, 1.12, 0.18, 0.45, M["steel_light"], 0.05)
    for a in range(8):                                   # bolts
        ang = math.radians(22.5 + a * 45)
        U.cyl(u, 0.06, 0.06, (math.cos(ang) * 0.98, math.sin(ang) * 0.98, 0.56), M["armor"], axis="Z",
              bevel=0.01, verts=8, outline=False)
    U.cyl(u, 0.82, 0.14, (0, 0, 0.6), M["gun"], axis="Z", bevel=0.03, verts=32)     # slewing ring
    U.cyl(u, 0.86, 0.04, (0, 0, 0.56), M["cyan"], axis="Z", bevel=0, verts=32, outline=False)
    return u


def turret_head():
    M = U.MATS
    u = U.Unit("turret_head")
    U.cyl(u, 0.7, 0.3, (0, 0, 0.78), M["steel_dark"], axis="Z", bevel=0.05, verts=24)
    U.wedge(u, (1.5, 1.2, 0.5), (0.05, 0, 1.0), M["steel"], slope=0.28, bevel=0.08)
    U.box(u, (0.5, 1.0, 0.3), (-0.75, 0, 0.98), M["steel_dark"], 0.06)                 # counterweight
    U.box(u, (0.12, 0.8, 0.08), (-1.0, 0, 1.05), M["red_glow"], 0.02, outline=False)  # rear light strip
    for s in (-1, 1):
        U.box(u, (0.8, 0.26, 0.42), (-0.1, s * 0.72, 0.95), M["metal"], 0.05)          # ammo boxes
        U.box(u, (0.82, 0.08, 0.1), (-0.1, s * 0.86, 1.02), M["hazard"], 0.01, outline=False)
        U.cyl(u, 0.17, 0.62, (0.85, s * 0.24, MUZZLE_Z), M["steel_dark"], axis="X", bevel=0.03, verts=16)  # shroud
        U.cyl(u, 0.09, 1.25, (1.3, s * 0.24, MUZZLE_Z), M["gun"], axis="X", bevel=0.02, verts=14)        # barrel
        U.cyl(u, 0.13, 0.2, (MUZZLE_X - 0.05, s * 0.24, MUZZLE_Z), M["metal"], axis="X", bevel=0.02, verts=8)  # brake
        U.cyl(u, 0.05, 0.03, (MUZZLE_X + 0.06, s * 0.24, MUZZLE_Z), M["soot"], axis="X", bevel=0, verts=10, outline=False)
    U.cyl(u, 0.3, 0.14, (-0.2, 0, 1.3), M["steel_light"], axis="Z", bevel=0.04, verts=20)  # hatch
    U.box(u, (0.18, 0.5, 0.12), (0.62, 0, 1.2), M["gun"], 0.03)                         # sensor block
    U.box(u, (0.04, 0.36, 0.06), (0.72, 0, 1.21), M["cyan"], 0.01, outline=False)       # sensor eye
    return u


def do_turret():
    scene(TURRET_ORTHO)
    base = turret_base()
    folder = os.path.join(OUT, "turret_base"); os.makedirs(folder, exist_ok=True)
    for kind in ("color", "normal"):
        set_pass(base, kind)
        shoot(os.path.join(folder, f"{kind}_00.png"))

    scene(TURRET_ORTHO)
    head = turret_head()
    folder = os.path.join(OUT, "turret_head"); os.makedirs(folder, exist_ok=True)
    for kind in ("color", "normal"):
        set_pass(head, kind)
        for i in range(HEAD_DIRS):
            head.root.rotation_euler = (0, 0, math.radians(i * 360.0 / HEAD_DIRS))
            shoot(os.path.join(folder, f"{kind}_{i:02d}.png"))


# ---------------------------------------------------------------- core

ORB_Z = 1.2


def core_body():
    M = U.MATS
    u = U.Unit("core")
    octa(u, 1.5, 0.3, 0.15, M["steel_dark"], 0.06)
    for a in range(8):
        ang = math.radians(a * 45)
        U.box(u, (0.05, 0.6, 0.06), (math.cos(ang) * 1.41, math.sin(ang) * 1.41, 0.17), M["amber"], 0.01,
              rot=(0, 0, ang), outline=False)
    octa(u, 1.18, 0.26, 0.42, M["steel"], 0.06)
    U.cyl(u, 0.62, 0.3, (0, 0, 0.7), M["steel_light"], axis="Z", bevel=0.06, verts=24)  # emitter cup
    U.cyl(u, 0.66, 0.05, (0, 0, 0.86), M["cyan"], axis="Z", bevel=0, verts=24, outline=False)
    for a in range(4):                                                                   # pylons
        ang = math.radians(45 + a * 90)
        x, y = math.cos(ang) * 1.0, math.sin(ang) * 1.0
        U.box(u, (0.28, 0.28, 1.25), (x, y, 1.0), M["steel"], 0.06, rot=(0, 0, ang))
        U.box(u, (0.3, 0.06, 0.5), (x * 0.86, y * 0.86, 1.05), M["hazard"], 0.01, rot=(0, 0, ang), outline=False)
        U.box(u, (0.2, 0.2, 0.16), (x, y, 1.7), M["amber"], 0.03, rot=(0, 0, ang))
        U.cyl(u, 0.07, 0.9, (x * 0.6, y * 0.6, 0.6), M["gun"], axis="Z", bevel=0, verts=8)  # conduit
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.5, location=(0, 0, ORB_Z), segments=32, ring_count=16)
    u.add(bpy.context.active_object, M["orb"], bevel=0, outline=True)
    return u


def core_rings():
    M = U.MATS
    u = U.Unit("core_rings")
    rings = []
    for k, (r, tilt) in enumerate(((0.86, 62.0), (0.72, -48.0))):
        piv = bpy.data.objects.new(f"RingPivot{k}", None)
        bpy.context.scene.collection.objects.link(piv)
        piv.parent = u.root
        piv.location = (0, 0, ORB_Z)
        bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=0.05, major_segments=48, minor_segments=8)
        t = bpy.context.active_object
        u.add(t, M["steel_light"], bevel=0, outline=True)
        t.parent = piv
        t.location = (0, 0, 0)
        t.rotation_euler = (math.radians(tilt), 0, 0)
        for b in range(2):                                               # glowing beads show the spin
            a = math.radians(b * 180)
            bpy.ops.mesh.primitive_uv_sphere_add(radius=0.085, segments=12, ring_count=8)
            s = bpy.context.active_object
            u.add(s, M["cyan"] if k == 0 else M["amber"], bevel=0, outline=True)
            s.parent = t
            s.location = (math.cos(a) * r, math.sin(a) * r, 0)
        rings.append(piv)
    return u, rings


def do_core():
    scene(CORE_ORTHO)
    body = core_body()
    folder = os.path.join(OUT, "core"); os.makedirs(folder, exist_ok=True)
    for kind, name in (("color", "body"), ("normal", "normal"), ("burnt", "dead")):
        set_pass(body, kind)
        shoot(os.path.join(folder, f"{name}_00.png"))

    rings, pivots = core_rings()
    hold = holdout_mat()
    set_pass(body, "holdout", hold)
    set_pass(rings, "color")
    for i in range(RING_FRAMES):
        t = i / RING_FRAMES                     # loops: a symmetric ring repeats after 180 deg of precession
        pivots[0].rotation_euler = (0, 0, t * math.pi)
        pivots[1].rotation_euler = (0, 0, -t * math.pi)
        shoot(os.path.join(folder, f"ring_{i:02d}.png"))


# ---------------------------------------------------------------- walls

def wall_piece(u, y0, mirror):
    """One WALL_T-long piece of the left wall starting at y0 (mirror=True builds the right wall)."""
    M = U.MATS
    sx = -1 if mirror else 1
    T = WALL_T

    def B(size, loc, mat, bevel=0.04, outline=True, rot=(0, 0, 0)):
        x, y, z = loc
        return U.box(u, size, (x * sx, y + y0, z), mat, bevel, outline=outline, rot=rot)

    def C(r, depth, loc, mat, axis="Y", bevel=0.0, outline=True, verts=16):
        x, y, z = loc
        return U.cyl(u, r, depth, (x * sx, y + y0, z), mat, axis=axis, bevel=bevel, outline=outline, verts=verts)

    B((2.0, T + 0.002, 0.7), (-1.0, T / 2, 0.35), M["steel_dark"], 0, outline=False)    # continuous core block
    for k, (a, b) in enumerate(((0.06, 1.18), (1.26, T - 0.06))):                     # top panels with seams
        B((1.18, b - a, 0.12), (-1.25, (a + b) / 2, 0.76), M["steel"] if k == 0 else M["steel_light"], 0.03)
    C(0.13, T + 0.002, (-1.82, T / 2, 0.9), M["gun"], verts=16)                       # outer pipe (seamless)
    C(0.09, T + 0.002, (-1.56, T / 2, 0.86), M["metal"], verts=12)
    for y in (0.3, T * 0.5 + 0.3):                                                     # pipe clamps
        C(0.17, 0.08, (-1.82, y, 0.9), M["armor"], verts=16)
    B((0.62, T + 0.002, 0.16), (-0.33, T / 2, 0.78), M["steel_dark"], 0, outline=False)  # inner ledge
    B((0.06, T + 0.002, 0.08), (-0.03, T / 2, 0.88), M["cyan"], 0, outline=False)     # neon edge (seamless)
    B((0.34, 0.42, 1.25), (-0.3, 0.3, 0.62), M["steel"], 0.05)                        # buttress (shows its front face)
    B((0.36, 0.08, 0.5), (-0.3, 0.08, 0.7), M["hazard"], 0.01, outline=False)
    B((0.18, 0.18, 0.1), (-0.3, 0.3, 1.3), M["amber"], 0.02)                          # beacon
    B((0.5, 0.6, 0.14), (-0.95, T * 0.62, 0.9), M["gun"], 0.03)                        # vent
    for j in range(3):
        B((0.42, 0.06, 0.03), (-0.95, T * 0.62 - 0.18 + j * 0.18, 0.98), M["soot"], 0, outline=False)


def do_walls():
    for side, mirror in (("wall_l", False), ("wall_r", True)):
        scene(WALL_W, (WALL_PX_W, WALL_PX_H))
        u = U.Unit(side)
        for c in range(-3, 4):
            wall_piece(u, c * WALL_T - WALL_T / 2, mirror)
        # aim the camera at the frame centre: x in the middle of [-2.2, 0.2] (mirrored for the right wall)
        cam = bpy.context.scene.camera
        cx = (-1.0 if not mirror else 1.0)
        cam.location = Vector((cx, -math.cos(E) * 30, math.sin(E) * 30))
        folder = os.path.join(OUT, side); os.makedirs(folder, exist_ok=True)
        for kind in ("color", "normal"):
            set_pass(u, kind)
            shoot(os.path.join(folder, f"{kind}_00.png"))


def do_gate():
    """Gate pylon at the end of a wall segment: hazard-striped block with a warning lamp. Left side; Unity flips it."""
    scene(3.0)
    M = U.MATS
    u = U.Unit("gate_post")
    U.box(u, (2.1, 0.8, 1.3), (0, 0, 0.65), M["steel_dark"], 0.08)
    U.box(u, (1.7, 0.84, 0.42), (0, 0, 0.6), M["hazard"], 0.02, outline=False)
    for x in (-0.95, 0.95):
        U.box(u, (0.14, 0.86, 1.0), (x, 0, 0.62), M["steel"], 0.03)
    U.box(u, (1.5, 0.05, 0.08), (0, -0.43, 1.08), M["amber"], 0.01, outline=False)
    U.box(u, (1.9, 0.6, 0.12), (0, 0, 1.36), M["steel_light"], 0.04)
    U.cyl(u, 0.17, 0.26, (0.7, 0, 1.55), M["metal"], axis="Z", bevel=0.03, verts=16)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.15, location=(0.7, 0, 1.72), segments=16, ring_count=8)
    u.add(bpy.context.active_object, M["amber"], bevel=0)
    folder = os.path.join(OUT, "gate_post"); os.makedirs(folder, exist_ok=True)
    for kind in ("color", "normal"):
        set_pass(u, kind)
        shoot(os.path.join(folder, f"{kind}_00.png"))


# ---------------------------------------------------------------- floor

FLOOR_W = 8.0                                     # metres across the tile
FLOOR_PX_W, FLOOR_PX_H = 1024, 808
FLOOR_H = FLOOR_W * (FLOOR_PX_H / FLOOR_PX_W) / math.sin(E)   # ground depth of one tile (~8.01 m)


def floor_piece(u, ox, oy, M):
    """One FLOOR_W x FLOOR_H block of deck plating: big plates with seams, inset panels, hatches, vents, bolts."""
    W, H = FLOOR_W, FLOOR_H
    gap = 0.06
    # plate layout in tile-relative fractions (x0, y0, x1, y1, kind)
    plates = [(0, 0, .5, .5, "inset"), (.5, 0, 1, .25, "plain"), (.5, .25, .75, .5, "hatch"), (.75, .25, 1, .5, "plain"),
              (0, .5, .25, 1, "vent"), (.25, .5, .5, .75, "plain"), (.25, .75, .5, 1, "bolts"), (.5, .5, 1, 1, "inset2")]
    for x0, y0, x1, y1, kind in plates:
        cx, cy = ox + (x0 + x1) / 2 * W, oy + (y0 + y1) / 2 * H
        sx, sy = (x1 - x0) * W - gap, (y1 - y0) * H - gap
        U.box(u, (sx, sy, 0.12), (cx, cy, 0.06), M["deck"], 0.03, outline=False)
        if kind in ("inset", "inset2"):
            U.box(u, (sx * 0.7, sy * 0.7, 0.05), (cx, cy, 0.13), M["deck_dark"], 0.02, outline=False)
            U.box(u, (sx * 0.62, sy * 0.62, 0.05), (cx, cy, 0.16), M["deck_light"] if kind == "inset" else M["deck"], 0.03, outline=False)
        elif kind == "hatch":
            U.cyl(u, min(sx, sy) * 0.36, 0.06, (cx, cy, 0.14), M["deck_dark"], axis="Z", bevel=0.02, verts=32, outline=False)
            U.cyl(u, min(sx, sy) * 0.3, 0.06, (cx, cy, 0.17), M["deck_light"], axis="Z", bevel=0.02, verts=32, outline=False)
            U.box(u, (min(sx, sy) * 0.5, 0.08, 0.04), (cx, cy, 0.21), M["deck_dark"], 0.01, outline=False)
        elif kind == "vent":
            for j in range(7):
                U.box(u, (sx * 0.55, 0.1, 0.04), (cx, cy - sy * 0.3 + j * sy * 0.1, 0.13), M["deck_dark"], 0.01, outline=False)
        elif kind == "bolts":
            U.box(u, (sx * 0.8, 0.22, 0.03), (cx, cy, 0.135), M["hazard"], 0.01, outline=False)
        for bx in (-1, 1):                                     # corner bolts
            for by in (-1, 1):
                U.cyl(u, 0.06, 0.04, (cx + bx * (sx / 2 - 0.18), cy + by * (sy / 2 - 0.18), 0.13), M["deck_light"],
                      axis="Z", bevel=0.01, verts=10, outline=False)


def do_floor():
    scene(FLOOR_W, (FLOOR_PX_W, FLOOR_PX_H))
    M = U.MATS
    M["deck"] = U.toon("Deck", (0.19, 0.24, 0.55))
    M["deck_dark"] = U.toon("DeckDark", (0.11, 0.14, 0.35))
    M["deck_light"] = U.toon("DeckLight", (0.25, 0.31, 0.66))
    u = U.Unit("floor")
    for i in range(-1, 2):
        for j in range(-2, 3):
            floor_piece(u, i * FLOOR_W - FLOOR_W / 2, j * FLOOR_H - FLOOR_H / 2, M)
    bpy.context.scene.render.film_transparent = False
    folder = os.path.join(OUT, "floor"); os.makedirs(folder, exist_ok=True)
    for kind in ("color", "normal"):
        set_pass(u, kind)
        if kind == "color":
            bpy.context.scene.render.film_transparent = False
            bg = next(n for n in bpy.context.scene.world.node_tree.nodes if n.type == "BACKGROUND")
            bg.inputs[0].default_value = (0.04, 0.05, 0.15, 1)    # seam colour seen through the gaps
        shoot(os.path.join(folder, f"{kind}_00.png"))


JOBS = {"floor": do_floor, "turret": do_turret, "core": do_core, "walls": do_walls, "gate": do_gate}
for name in (ONLY or JOBS):
    JOBS[name]()
    print(f"[props] {name} done")
print(f"[props] WALL_T={WALL_T:.4f}")

"""Stop the Convoy: pre-rendered 3/4-view vehicle sprites.

Builds chunky cartoon vehicles from beveled primitives, renders each from a tilted orthographic camera in
16 directions (nose along +X at frame 0, counter-clockwise, 22.5 deg steps) in three passes:
  color  - toon shading + inverted-hull outline, transparent background
  normal - camera-space normals (X right, Y up, Z to camera) = tangent-space normal map for URP Light2D
  burnt  - charred version of the same model, for wrecks
Frames go to <out>/<unit>/<pass>_NN.png; Tools/blender/make_sheets.py packs them into 4x4 sheets.

Run: Blender -b --factory-startup -P Tools/blender/units.py -- <out_dir> [unit,unit,...] [--preview]
"""
import bpy, math, os, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0] if argv else "/tmp/cg_units")
ONLY = argv[1].split(",") if len(argv) > 1 and not argv[1].startswith("--") else None
PREVIEW = "--preview" in argv

DIRS = 16
RES = 512
ORTHO = 4.0          # metres across a frame; the same for every unit so relative sizes stay true
ELEVATION = 52.0     # camera angle above the ground (90 = straight down)
OUTLINE = 0.03

# ---------------------------------------------------------------- scene

def reset(ortho=ORTHO, res=(RES, RES)):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    try:
        sc.eevee.taa_render_samples = 32
    except Exception:
        pass
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"

    world = bpy.data.worlds.new("World")
    sc.world = world
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.5, 0.5, 1.0, 1.0)
    bg.inputs[1].default_value = 1.0

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho
    cam = bpy.data.objects.new("Cam", cam_data)
    sc.collection.objects.link(cam)
    e = math.radians(ELEVATION)
    cam.location = Vector((0, -math.cos(e), math.sin(e))) * 30
    cam.rotation_euler = (math.radians(90 - ELEVATION), 0, 0)
    sc.camera = cam

    sun_data = bpy.data.lights.new("Sun", "SUN")
    sun_data.energy = 3.0
    sun = bpy.data.objects.new("Sun", sun_data)
    sc.collection.objects.link(sun)
    # light from top-left-back, fixed relative to the camera -> consistent painted look: tops lit,
    # camera-facing sides in mid/shadow tone, which is what sells the volume
    d = Vector((0.7, -0.45, -1.6)).normalized()
    sun.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    return sc


# ---------------------------------------------------------------- materials

def _input(node, ident):
    return next(s for s in node.inputs if s.identifier == ident)


def toon(name, color, emission=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    s2r = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = "CONSTANT"
    els = ramp.color_ramp.elements
    els[0].position, els[0].color = 0.0, (0.5, 0.5, 0.62, 1)      # shadow (cool, not muddy)
    els[1].position, els[1].color = 0.22, (0.74, 0.74, 0.82, 1)   # mid
    hi = els.new(0.5); hi.color = (0.97, 0.97, 1.0, 1)              # lit
    sp = els.new(0.9); sp.color = (1.22, 1.2, 1.15, 1)              # hot highlight on faces square to the sun
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    _input(mix, "Factor_Float").default_value = 1.0
    _input(mix, "B_Color").default_value = (*color, 1)
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(diff.outputs[0], s2r.inputs[0])
    nt.links.new(s2r.outputs[0], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], _input(mix, "A_Color"))
    nt.links.new(next(o for o in mix.outputs if o.identifier == "Result_Color"), em.inputs[0])
    if emission > 0:
        # glowing parts ignore the ramp
        em.inputs[0].default_value = (*color, 1)
        nt.links.remove(em.inputs[0].links[0])
        em.inputs[1].default_value = emission
    nt.links.new(em.outputs[0], out.inputs[0])
    return m


def outline_mat():
    m = bpy.data.materials.new("Outline")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs[0].default_value = (0.03, 0.03, 0.05, 1)
    nt.links.new(em.outputs[0], out.inputs[0])
    m.use_backface_culling = True
    return m


def normal_mat():
    m = bpy.data.materials.new("NormalPass")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    vt = nt.nodes.new("ShaderNodeVectorTransform")
    vt.vector_type, vt.convert_from, vt.convert_to = "NORMAL", "WORLD", "CAMERA"
    mad = nt.nodes.new("ShaderNodeVectorMath")
    mad.operation = "MULTIPLY_ADD"
    mad.inputs[1].default_value = (0.5, 0.5, -0.5)   # Blender's camera space looks down +Z: flip Z so +Z faces the viewer
    mad.inputs[2].default_value = (0.5, 0.5, 0.5)
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(geo.outputs["Normal"], vt.inputs[0])
    nt.links.new(vt.outputs[0], mad.inputs[0])
    nt.links.new(mad.outputs[0], em.inputs[0])
    nt.links.new(em.outputs[0], out.inputs[0])
    return m


# ---------------------------------------------------------------- modelling helpers

class Unit:
    def __init__(self, name):
        self.name = name
        self.parts = []
        self.root = bpy.data.objects.new(name, None)
        bpy.context.scene.collection.objects.link(self.root)

    def add(self, obj, mat, bevel=0.05, outline=True):
        obj.parent = self.root
        obj.data.materials.append(mat)
        if bevel > 0:
            b = obj.modifiers.new("Bevel", "BEVEL")
            b.width = bevel
            b.segments = 2
            b.limit_method = "ANGLE"
        if outline:
            obj.data.materials.append(OUTLINE_MAT)
            s = obj.modifiers.new("Outline", "SOLIDIFY")
            s.thickness = OUTLINE
            s.offset = 1.0
            s.use_flip_normals = True
            s.material_offset = 1
            s.use_rim = False
        self.parts.append(obj)
        return obj


def box(u, size, loc, mat, bevel=0.06, rot=(0, 0, 0), outline=True):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    return u.add(o, mat, bevel, outline)


def cyl(u, r, depth, loc, mat, axis="Y", bevel=0.04, verts=20, outline=True):
    rot = {"Y": (math.pi / 2, 0, 0), "X": (0, math.pi / 2, 0), "Z": (0, 0, 0)}[axis]
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=depth, location=loc, rotation=rot, vertices=verts)
    o = bpy.context.active_object
    return u.add(o, mat, bevel, outline)


def wedge(u, size, loc, mat, slope=0.5, bevel=0.05):
    """Box whose top front edge is pushed back by `slope` of its length (sloped glacis / windshield)."""
    o = box(u, size, loc, mat, bevel)
    me = o.data
    sx = size[0] / 2
    for v in me.vertices:
        if v.co.z > 0 and v.co.x > 0:
            v.co.x -= size[0] * slope
    return o


def wheels(u, xs, y, r, w, mats):
    tire, hub = mats
    for x in xs:
        for s in (-1, 1):
            cyl(u, r, w, (x, s * y, r), tire, bevel=0.05)
            cyl(u, r * 0.45, w + 0.02, (x, s * y, r), hub, bevel=0.02, outline=False, verts=12)


def lights(u, x, y, z, glow_mat, size=0.13):
    for s in (-1, 1):
        box(u, (0.05, size, size * 0.7), (x, s * y, z), glow_mat, bevel=0.015, outline=False)


# ---------------------------------------------------------------- the vehicles (metres, nose = +X, ground z = 0)

def build(name):
    M = MATS
    u = Unit(name)
    if name == "truck":
        box(u, (2.3, 1.05, 0.28), (0, 0, 0.42), M["metal"])
        wheels(u, (0.78, -0.25, -0.8), 0.58, 0.3, 0.26, (M["tire"], M["hub"]))
        box(u, (0.82, 1.18, 0.62), (0.72, 0, 0.86), M["red"], 0.09)
        wedge(u, (0.3, 1.0, 0.36), (1.0, 0, 1.3), M["glass"], slope=0.45, bevel=0.03)
        box(u, (0.5, 1.02, 0.08), (0.62, 0, 1.22), M["red_dark"], 0.03)
        box(u, (1.32, 1.24, 0.82), (-0.45, 0, 0.98), M["cargo"], 0.08)
        box(u, (1.36, 0.16, 0.14), (-0.45, 0, 1.36), M["stripe"], 0.03)
        box(u, (0.14, 1.12, 0.16), (1.18, 0, 0.55), M["metal"], 0.04)
        lights(u, 1.15, 0.42, 0.82, M["headlight"])
        lights(u, -1.13, 0.48, 0.7, M["taillight"], 0.1)
    elif name == "truck_heavy":
        box(u, (2.6, 1.2, 0.32), (0, 0, 0.46), M["metal"])
        wheels(u, (0.9, -0.15, -0.6, -1.0), 0.66, 0.33, 0.28, (M["tire"], M["hub"]))
        box(u, (0.9, 1.34, 0.7), (0.82, 0, 0.95), M["red_dark"], 0.1)
        wedge(u, (0.3, 1.1, 0.34), (1.12, 0, 1.42), M["glass"], slope=0.5, bevel=0.03)
        box(u, (0.36, 1.46, 0.5), (1.38, 0, 0.62), M["armor"], 0.07)            # ram
        for i in range(4):
            box(u, (0.07, 1.47, 0.12), (1.57, 0, 0.45 + i * 0.12), M["stripe"] if i % 2 == 0 else M["metal"], 0.01, outline=False)
        box(u, (1.6, 1.4, 0.95), (-0.45, 0, 1.08), M["red"], 0.09)
        for x in (-1.0, -0.45, 0.1):
            box(u, (0.42, 1.48, 0.7), (x, 0, 1.05), M["armor"], 0.06)           # bolted plates
        box(u, (0.5, 0.5, 0.18), (-0.45, 0, 1.64), M["metal"], 0.05)
        lights(u, 1.31, 0.5, 1.0, M["headlight"])
        lights(u, -1.27, 0.55, 0.75, M["taillight"], 0.1)
    elif name == "enemy_buggy":
        wheels(u, (0.55, -0.6), 0.62, 0.36, 0.3, (M["tire"], M["hub"]))
        wedge(u, (1.5, 0.8, 0.32), (0, 0, 0.5), M["orange"], slope=0.35, bevel=0.07)
        box(u, (0.5, 0.5, 0.2), (-0.15, 0, 0.75), M["metal"], 0.05)              # seat
        for s in (-1, 1):                                                          # roll cage
            cyl(u, 0.05, 0.75, (-0.15, s * 0.32, 1.0), M["metal"], axis="Z", bevel=0, verts=8)
            cyl(u, 0.05, 0.75, (0.25, s * 0.32, 0.92), M["metal"], axis="Z", bevel=0, verts=8)
        box(u, (0.55, 0.72, 0.07), (0.05, 0, 1.35), M["metal"], 0.03)
        box(u, (0.22, 0.95, 0.06), (-0.78, 0, 0.98), M["orange_dark"], 0.03)     # spoiler
        box(u, (0.06, 0.06, 0.3), (-0.72, 0.3, 0.83), M["metal"], 0, outline=False)
        box(u, (0.06, 0.06, 0.3), (-0.72, -0.3, 0.83), M["metal"], 0, outline=False)
        box(u, (0.12, 0.9, 0.1), (0.8, 0, 0.42), M["stripe"], 0.03)
        lights(u, 0.78, 0.28, 0.6, M["headlight"], 0.1)
    elif name == "enemy_apc":
        box(u, (2.8, 1.36, 0.36), (0, 0, 0.5), M["metal"])
        wheels(u, (1.0, 0.35, -0.35, -1.0), 0.72, 0.34, 0.26, (M["tire"], M["hub"]))
        wedge(u, (2.9, 1.56, 0.62), (0, 0, 0.98), M["maroon"], slope=0.22, bevel=0.08)
        for s in (-1, 1):
            box(u, (2.5, 0.12, 0.34), (-0.05, s * 0.86, 0.66), M["armor"], 0.04)  # side skirts
        cyl(u, 0.48, 0.32, (-0.25, 0, 1.45), M["maroon_dark"], axis="Z", bevel=0.06, verts=24)
        box(u, (0.9, 0.12, 0.12), (0.45, 0, 1.47), M["metal"], 0.03)              # cannon
        box(u, (0.18, 0.18, 0.18), (0.92, 0, 1.47), M["metal"], 0.03)
        box(u, (0.5, 0.18, 0.08), (0.95, 0, 1.12), M["glass"], 0.02)               # vision slit
        box(u, (0.12, 1.3, 0.12), (1.3, 0, 0.74), M["stripe"], 0.03)
        lights(u, 1.42, 0.55, 0.86, M["headlight"], 0.11)
        lights(u, -1.46, 0.6, 0.86, M["taillight"], 0.1)
    else:
        raise ValueError(name)
    return u


UNITS = ["truck", "truck_heavy", "enemy_buggy", "enemy_apc"]

# ---------------------------------------------------------------- passes

def set_pass(u, kind):
    sc = bpy.context.scene
    for o in u.parts:
        sol = o.modifiers.get("Outline")
        if sol:
            sol.show_render = kind != "normal"     # the hull has no meaningful normal
        slots = o.material_slots
        base = o.get("base_mat")
        if base is None:
            o["base_mat"] = slots[0].material.name
            base = o["base_mat"]
        slots[0].material = {"color": bpy.data.materials[base], "normal": NORMAL_MAT, "burnt": burnt_for(base)}[kind]
    if kind == "normal":
        sc.render.film_transparent = False          # background = flat normal (0.5, 0.5, 1)
        try:
            sc.view_settings.view_transform = "Raw"
        except TypeError:
            sc.view_settings.view_transform = "Standard"
    else:
        sc.render.film_transparent = True
        sc.view_settings.view_transform = "Standard"


def burnt_for(base):
    if base in ("Headlight", "Taillight"):
        return MATS["ember"]
    if base == "Glass":
        return MATS["soot"]
    return MATS["burnt"]


def render(u, kind, angles, folder):
    set_pass(u, kind)
    sc = bpy.context.scene
    os.makedirs(folder, exist_ok=True)
    for i, a in angles:
        u.root.rotation_euler = (0, 0, math.radians(a))
        sc.render.filepath = os.path.join(folder, f"{kind}_{i:02d}.png")
        bpy.ops.render.render(write_still=True)


def main():
    global MATS, OUTLINE_MAT, NORMAL_MAT
    for name in (ONLY or UNITS):
        reset()
        OUTLINE_MAT = outline_mat()
        NORMAL_MAT = normal_mat()
        MATS = {
            "red": toon("Red", (0.86, 0.13, 0.1)),
            "red_dark": toon("RedDark", (0.6, 0.07, 0.07)),
            "cargo": toon("Cargo", (0.78, 0.2, 0.14)),
            "orange": toon("Orange", (1.0, 0.45, 0.06)),
            "orange_dark": toon("OrangeDark", (0.7, 0.25, 0.04)),
            "maroon": toon("Maroon", (0.62, 0.1, 0.12)),
            "maroon_dark": toon("MaroonDark", (0.42, 0.06, 0.08)),
            "metal": toon("Metal", (0.24, 0.26, 0.31)),
            "armor": toon("Armor", (0.42, 0.44, 0.5)),
            "tire": toon("Tire", (0.07, 0.07, 0.08)),
            "hub": toon("Hub", (0.55, 0.57, 0.6)),
            "glass": toon("Glass", (0.25, 0.65, 0.85)),
            "stripe": toon("Stripe", (1.0, 0.78, 0.1)),
            "headlight": toon("Headlight", (1.0, 0.92, 0.6), emission=3.0),
            "taillight": toon("Taillight", (1.0, 0.15, 0.1), emission=3.0),
            "burnt": toon("Burnt", (0.13, 0.12, 0.12)),
            "soot": toon("Soot", (0.05, 0.05, 0.05)),
            "ember": toon("Ember", (1.0, 0.35, 0.05), emission=2.0),
        }
        u = build(name)
        folder = os.path.join(OUT, name)
        if PREVIEW:
            angles = [(i, i * 45.0) for i in range(8)]
            render(u, "color", angles, folder)
            render(u, "normal", angles[:2], folder)
            render(u, "burnt", angles[:2], folder)
        else:
            angles = [(i, i * 360.0 / DIRS) for i in range(DIRS)]
            for kind in ("color", "normal", "burnt"):
                render(u, kind, angles, folder)
        print(f"[units] {name} done -> {folder}")


if __name__ == "__main__":
    main()

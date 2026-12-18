"""Export the convoy vehicles as real 3D models (FBX) for the Unity scene.

    blender -b -P Tools/blender/export_models.py -- <out_dir>

Reuses the modelling code of units.py (the same boxes, wedges and wheels the sprite sheets were rendered from),
but with PBR materials instead of the toon ramp, no outline hull, and every unit joined into one mesh.
Model space: nose = +X, up = +Z, metres (Unity's FBX importer turns that into nose = -X, up = +Y).
"""
import bpy, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0] if argv else "/tmp/stc_models")

ns = {"__name__": "units_lib", "__file__": os.path.join(HERE, "units.py")}
exec(compile(open(os.path.join(HERE, "units.py")).read(), "units.py", "exec"), ns)

# name: (colour, metallic, roughness, emission). Gritty military palette: dark rust reds over gunmetal.
PALETTE = {
    "red": ((0.42, 0.07, 0.05), 0.35, 0.55, 0),
    "red_dark": ((0.27, 0.04, 0.04), 0.4, 0.5, 0),
    "cargo": ((0.36, 0.09, 0.06), 0.3, 0.6, 0),
    "orange": ((0.95, 0.38, 0.04), 0.3, 0.45, 0),
    "orange_dark": ((0.55, 0.18, 0.03), 0.3, 0.5, 0),
    "maroon": ((0.30, 0.05, 0.06), 0.4, 0.5, 0),
    "maroon_dark": ((0.20, 0.03, 0.04), 0.45, 0.45, 0),
    "metal": ((0.12, 0.13, 0.16), 0.85, 0.4, 0),
    "armor": ((0.24, 0.25, 0.29), 0.8, 0.45, 0),
    "tire": ((0.03, 0.03, 0.035), 0.0, 0.9, 0),
    "hub": ((0.35, 0.36, 0.4), 0.9, 0.35, 0),
    "glass": ((0.08, 0.35, 0.5), 0.2, 0.15, 0.6),
    "stripe": ((0.9, 0.62, 0.05), 0.2, 0.5, 0),
    "headlight": ((1.0, 0.85, 0.5), 0, 0.3, 6.0),
    "taillight": ((1.0, 0.12, 0.06), 0, 0.3, 5.0),
}


def pbr(name, color, metallic, roughness, emission):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    def put(ident, value):
        s = next((s for s in b.inputs if s.identifier == ident), None)
        if s is not None:
            s.default_value = value
    put("Base Color", (*color, 1))
    put("Metallic", metallic)
    put("Roughness", roughness)
    if emission > 0:
        put("Emission Color", (*color, 1))
        put("Emission", (*color, 1))
        put("Emission Strength", emission)
    return m


def export(name):
    ns["reset"]()
    ns["OUTLINE_MAT"] = bpy.data.materials.new("Unused")
    ns["MATS"] = {k: pbr(k.title().replace("_", ""), *v) for k, v in PALETTE.items()}
    u = ns["build"](name)
    bpy.ops.object.select_all(action="DESELECT")
    for o in u.parts:
        sol = o.modifiers.get("Outline")
        if sol:
            o.modifiers.remove(sol)
        while len(o.data.materials) > 1:
            o.data.materials.pop(index=len(o.data.materials) - 1)
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
        o.select_set(True)
    bpy.context.view_layer.objects.active = u.parts[0]
    for o in u.parts:                      # bake the bevels before joining
        bpy.context.view_layer.objects.active = o
        for mod in list(o.modifiers):
            bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.context.view_layer.objects.active = u.parts[0]
    bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = name
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                             mesh_smooth_type="FACE", add_leaf_bones=False)
    print(f"[models] {name}: {len(obj.data.polygons)} faces -> {path}")


for n in ns["UNITS"]:
    export(n)

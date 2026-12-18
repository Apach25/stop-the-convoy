"""HUD icons rendered from the game's own models (transparent PNG, 256 px).
blender -b -P Tools/blender/icons.py -- Tools/models Assets/Resources/Sprites/Icons"""
import bpy, sys, os, math
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = os.path.abspath(a[0]), os.path.abspath(a[1])
os.makedirs(OUT, exist_ok=True)

def scene_setup():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x = sc.render.resolution_y = 256
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.55, 0.62, 0.72, 1); bg.inputs[1].default_value = 1.1
    for i, (d, e, col) in enumerate((((0.5, -0.6, -1), 5.0, (1, 0.96, 0.9)), ((-1, 0.3, -0.2), 2.5, (0.5, 0.8, 1.0)))):
        s = bpy.data.objects.new(f"Sun{i}", bpy.data.lights.new(f"Sun{i}", "SUN")); s.data.energy = e; s.data.color = col
        sc.collection.objects.link(s); s.rotation_euler = Vector(d).normalized().to_track_quat("-Z", "Y").to_euler()
    return sc

def shoot(sc, direction, name, margin=1.06):
    objs = [o for o in sc.objects if o.type == "MESH"]
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    lo = Vector(map(min, *pts)); hi = Vector(map(max, *pts))
    c = (lo + hi) / 2
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"
    d = Vector(direction).normalized()
    cam.location = c + d * 50
    q = (-d).to_track_quat("-Z", "Y"); cam.rotation_euler = q.to_euler()
    inv = q.to_matrix().inverted()
    ext = [inv @ (p - c) for p in pts]
    cam.data.ortho_scale = 2 * margin * max(max(abs(e.x) for e in ext), max(abs(e.y) for e in ext))
    sc.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)

for model, name, direction in () if os.environ.get("COIN_ONLY") else (("truck", "icon_truck", (0.9, -1.0, 0.75)), ("reactor", "icon_reactor", (0.0, -1.0, 0.55)),
                               ("tanker", "icon_tanker", (0.9, -1.0, 0.75))):
    sc = scene_setup()
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, model + ".glb"))
    shoot(sc, direction, name)

# gold coin
sc = scene_setup()
bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=1, depth=0.2, rotation=(math.radians(90), 0, 0))
coin = bpy.context.object
bev = coin.modifiers.new("b", "BEVEL"); bev.width = 0.05; bev.segments = 3
bpy.ops.object.shade_smooth()
bpy.ops.mesh.primitive_torus_add(major_radius=0.74, minor_radius=0.075, rotation=(math.radians(90), 0, 0), location=(0, -0.1, 0))
ring = bpy.context.object
bpy.ops.mesh.primitive_cylinder_add(vertices=4, radius=0.46, depth=0.16, rotation=(math.radians(90), 0, 0), location=(0, -0.1, 0))
gem = bpy.context.object
m = bpy.data.materials.new("Gold"); m.use_nodes = True
b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
b.inputs["Base Color"].default_value = (1.0, 0.5, 0.06, 1); b.inputs["Metallic"].default_value = 0.55; b.inputs["Roughness"].default_value = 0.38
for o in (coin, ring, gem): o.data.materials.append(m)
shoot(sc, (0.35, -1.0, 0.3), "icon_coin", 1.04)

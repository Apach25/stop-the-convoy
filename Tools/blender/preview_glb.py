"""Render a quick 3/4 preview of a GLB and print its size/orientation. blender -b -P preview_glb.py -- in.glb out.png"""
import bpy, sys, math
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a[0])
objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
lo = Vector((1e9,)*3); hi = Vector((-1e9,)*3); faces = 0
for o in objs:
    faces += len(o.data.polygons)
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
size = hi - lo
print(f"[glb] meshes={len(objs)} faces={faces} size=({size.x:.2f},{size.y:.2f},{size.z:.2f}) min=({lo.x:.2f},{lo.y:.2f},{lo.z:.2f})")
sc = bpy.context.scene
sc.render.engine = "BLENDER_EEVEE"
sc.render.resolution_x, sc.render.resolution_y = 900, 600
w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
next(n for n in w.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (0.05, 0.06, 0.08, 1)
c = (lo + hi) / 2; r = size.length
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.location = c + Vector((r * 0.9, -r * 1.1, r * 0.9)); cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
for i, (d, e) in enumerate((((0.6, -0.5, -1), 4.0), ((-1, 0.4, -0.3), 1.5))):
    s = bpy.data.objects.new(f"Sun{i}", bpy.data.lights.new(f"Sun{i}", "SUN")); s.data.energy = e
    sc.collection.objects.link(s); s.rotation_euler = Vector(d).normalized().to_track_quat("-Z", "Y").to_euler()
sc.render.filepath = a[1]; bpy.ops.render.render(write_still=True)

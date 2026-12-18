"""Tripo GLB -> FBX for Unity, textures written next to it (<name>_c base colour, _n normal, _m metallic + smoothness). blender -b -P glb_to_fbx.py -- in.glb out_dir name [max_tex]

The mesh is joined into one object and laid out the way Tools/blender/export_models.py does it:
nose = +X, up = +Z, standing on z = 0 (Unity's importer turns that into nose = -X, up = +Y).
Textures are scaled down to max_tex (default 1024): the models are a couple of centimetres on a phone screen.
"""
import bpy, os, sys
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]
src, out_dir, name = a[0], a[1], a[2]
max_tex = int(a[3]) if len(a) > 3 else 2048
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
obj = bpy.context.active_object
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
lo = Vector((min(v.co[i] for v in obj.data.vertices) for i in range(3)))
hi = Vector((max(v.co[i] for v in obj.data.vertices) for i in range(3)))
for v in obj.data.vertices:
    v.co -= Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
obj.name = name
os.makedirs(out_dir, exist_ok=True)
# Save the base colour and the normal map under fixed names (<name>_c.png, <name>_n.png): the Unity side
# (Editor/ModelSetup.cs) builds the material from those, so nothing depends on how FBX links textures.
def linked_image(mat, ident):
    b = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    sock = next((s for s in b.inputs if s.identifier == ident), None) if b else None
    node = sock.links[0].from_node if sock and sock.links else None
    for _ in range(4):                       # walk back through normal-map / mix / separate nodes to the image
        if node is None or node.type == "TEX_IMAGE":
            break
        nxt = next((i.links[0].from_node for i in node.inputs if i.links), None)
        node = nxt
    return node.image if node is not None and node.type == "TEX_IMAGE" else None

mat = obj.data.materials[0]
for ident, suffix in (("Base Color", "c"), ("Normal", "n")):
    img = linked_image(mat, ident)
    if img is None:
        print(f"[fbx] no {ident} texture")
        continue
    if max(img.size) > max_tex:
        k = max_tex / max(img.size)
        img.scale(int(img.size[0] * k), int(img.size[1] * k))
    img.filepath_raw = os.path.join(out_dir, f"{name}_{suffix}.png")
    img.file_format = "PNG"
    img.save()
    print(f"[fbx] {name}_{suffix}.png {img.size[0]}x{img.size[1]}")

# glTF packs roughness in G and metallic in B; Unity's URP Lit wants metallic in R and smoothness in A.
orm = linked_image(mat, "Metallic") or linked_image(mat, "Roughness")
if orm is not None:
    import numpy as np
    if max(orm.size) > max_tex:
        k = max_tex / max(orm.size)
        orm.scale(int(orm.size[0] * k), int(orm.size[1] * k))
    w, h = orm.size
    px = np.empty(w * h * 4, dtype=np.float32)
    orm.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    out = np.empty_like(px)
    out[:, 0] = px[:, 2]            # metallic
    out[:, 1] = px[:, 2]
    out[:, 2] = px[:, 2]
    out[:, 3] = 1.0 - px[:, 1]      # smoothness
    mask = bpy.data.images.new(f"{name}_m", w, h, alpha=True)
    mask.colorspace_settings.name = "Non-Color"
    mask.alpha_mode = "STRAIGHT"
    mask.pixels.foreach_set(out.ravel())
    mask.filepath_raw = os.path.join(out_dir, f"{name}_m.png")
    mask.file_format = "PNG"
    mask.save()
    print(f"[fbx] {name}_m.png {w}x{h}")
else:
    print("[fbx] no metallic/roughness texture")
bpy.ops.export_scene.fbx(filepath=os.path.join(out_dir, name + ".fbx"), use_selection=True, object_types={"MESH"},
                         apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True, mesh_smooth_type="FACE",
                         add_leaf_bones=False, path_mode="STRIP")
print(f"[fbx] {name}: {len(obj.data.polygons)} faces size=({hi.x - lo.x:.2f},{hi.y - lo.y:.2f},{hi.z - lo.z:.2f})")

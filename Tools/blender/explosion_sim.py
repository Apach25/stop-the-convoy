# Simulated explosion -> flipbook sheet for the particle system (Juice/ExplosionFx.cs).
# Mantaflow fire+smoke burst, rendered by Cycles with a transparent film, packed into a GRID x GRID sheet
# with premultiplied alpha (fire adds light, smoke covers).
#
#   /Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/explosion_sim.py -- <workdir> <out.png>
# Env: RES (domain resolution, 96), GRID (8), CELL (256), SAMPLES (48), PREVIEW=1 (few frames only), SKIP_BAKE=1.
import bpy, os, sys, math
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
WORK, OUT = os.path.abspath(argv[0]), os.path.abspath(argv[1])
RES = int(os.environ.get("RES", 96))
GRID = int(os.environ.get("GRID", 8))
CELL = int(os.environ.get("CELL", 256))
SAMPLES = int(os.environ.get("SAMPLES", 48))
PREVIEW = os.environ.get("PREVIEW") == "1"
SKIP_BAKE = os.environ.get("SKIP_BAKE") == "1"
FRAMES = GRID * GRID
os.makedirs(WORK, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.frame_start, scene.frame_end = 1, FRAMES
scene.render.fps = 40

# ---- domain: 8 x 8 x 7 m box standing on the ground
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 4.5))
dom = bpy.context.object
dom.name = "Domain"
dom.scale = (11, 11, 9)
bpy.ops.object.transform_apply(scale=True)
bpy.ops.object.modifier_add(type='FLUID')
dom.modifiers["Fluid"].fluid_type = 'DOMAIN'
d = dom.modifiers["Fluid"].domain_settings
d.domain_type = 'GAS'
d.resolution_max = RES
d.use_adaptive_domain = False
d.time_scale = float(os.environ.get('TS', 1.6))
d.vorticity = 0.9
d.alpha = 0.6          # smoke buoyancy
d.beta = 1.6           # heat buoyancy
d.burning_rate = float(os.environ.get('BURN', 0.38))
d.flame_smoke = 3.0
d.flame_vorticity = 0.8
d.flame_ignition = 1.5
d.flame_max_temp = 3.0
d.use_dissolve_smoke = True
d.dissolve_speed = int(os.environ.get('DISS', 40))
d.use_dissolve_smoke_log = False
d.use_noise = True
d.noise_scale = 2
d.noise_strength = 1.0
d.cache_type = 'ALL'
d.cache_directory = os.path.join(WORK, "cache")
d.cache_frame_start, d.cache_frame_end = 1, FRAMES

# ---- flow: several lumps of fuel thrown outward for the first frames -> a lobed fireball, not a ball
import random
random.seed(int(os.environ.get("SEED", 3)))
tex = bpy.data.textures.new("lump", 'CLOUDS'); tex.noise_scale = 0.5
LOBES = [(0, 0, 1.0, 0.75, (0, 0, 6.0))]
for i in range(6):
    ang = i / 6 * math.tau + random.uniform(-0.4, 0.4)
    r = random.uniform(0.5, 0.9)
    up = random.uniform(0.5, 6.0)
    out_v = random.uniform(4.0, 9.0)
    LOBES.append((math.cos(ang) * r, math.sin(ang) * r, random.uniform(0.6, 1.3), random.uniform(0.35, 0.55),
                  (math.cos(ang) * out_v, math.sin(ang) * out_v, up)))
for (x, y, z, rad, vel) in LOBES:
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=rad, location=(x, y, z))
    flow = bpy.context.object
    disp = flow.modifiers.new("lump", 'DISPLACE'); disp.texture = tex; disp.strength = 0.5
    bpy.ops.object.modifier_add(type='FLUID')
    flow.modifiers["Fluid"].fluid_type = 'FLOW'
    f = flow.modifiers["Fluid"].flow_settings
    f.flow_type = 'BOTH'
    f.flow_behavior = 'INFLOW'
    f.fuel_amount = float(os.environ.get('FUEL', 3.0))
    f.density = 1.0
    f.temperature = 2.5
    f.surface_distance = 1.0
    f.use_initial_velocity = True
    f.velocity_normal = float(os.environ.get('VN', 7.0))
    f.velocity_coord = vel
    f.use_inflow = True
    f.keyframe_insert("use_inflow", frame=1)
    f.keyframe_insert("use_inflow", frame=5)
    f.use_inflow = False
    f.keyframe_insert("use_inflow", frame=6)
    flow.hide_render = True

# ---- volume material: dark smoke + fire from the "flame" grid
mat = bpy.data.materials.new("Explosion")
mat.use_nodes = True
nt = mat.node_tree
nt.nodes.clear()
out = nt.nodes.new("ShaderNodeOutputMaterial")
vol = nt.nodes.new("ShaderNodeVolumePrincipled")
vol.inputs["Color"].default_value = (0.09, 0.085, 0.08, 1)
vol.inputs["Density"].default_value = 12.0
vol.inputs["Anisotropy"].default_value = 0.2
vol.inputs["Blackbody Intensity"].default_value = 0.0
flame = nt.nodes.new("ShaderNodeAttribute"); flame.attribute_name = "flame"
ramp = nt.nodes.new("ShaderNodeValToRGB")
cr = ramp.color_ramp
cr.elements[0].position = 0.0;  cr.elements[0].color = (0, 0, 0, 1)
cr.elements[1].position = 1.0;  cr.elements[1].color = (1.0, 0.82, 0.45, 1)
e = cr.elements.new(0.12); e.color = (0.75, 0.07, 0.01, 1)
e = cr.elements.new(0.45); e.color = (1.0, 0.33, 0.04, 1)
power = nt.nodes.new("ShaderNodeMath"); power.operation = 'POWER'; power.inputs[1].default_value = 1.6
mul = nt.nodes.new("ShaderNodeMath"); mul.operation = 'MULTIPLY'; mul.inputs[1].default_value = float(os.environ.get('EMIT', 40.0))
nt.links.new(flame.outputs["Fac"], ramp.inputs["Fac"])
nt.links.new(ramp.outputs["Color"], vol.inputs["Emission Color"])
nt.links.new(flame.outputs["Fac"], power.inputs[0])
nt.links.new(power.outputs[0], mul.inputs[0])
nt.links.new(mul.outputs[0], vol.inputs["Emission Strength"])
nt.links.new(vol.outputs["Volume"], out.inputs["Volume"])
dom.data.materials.append(mat)

# ---- light and camera (the game camera looks down at ~57 deg; a 30 deg elevation reads well on a billboard)
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN'))
sun.data.energy = 2.5
sun.rotation_euler = (math.radians(50), 0, math.radians(35))
scene.collection.objects.link(sun)
world = bpy.data.worlds.new("W"); scene.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.5, 0.55, 0.65, 1)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.35

cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
scene.collection.objects.link(cam)
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 10.5
elev = math.radians(30)
target = (0, 0, 3.9)
dist = 30
cam.location = (0, -dist * math.cos(elev), target[2] + dist * math.sin(elev))
cam.rotation_euler = (math.radians(90) - elev, 0, 0)
scene.camera = cam

scene.render.engine = 'CYCLES'
try:
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = 'METAL'
    prefs.get_devices()
    for dev in prefs.devices: dev.use = True
    scene.cycles.device = 'GPU'
except Exception as ex:
    print("GPU setup failed:", ex)
scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True
scene.cycles.volume_bounces = 2
scene.cycles.max_bounces = 4
scene.render.film_transparent = True
scene.render.resolution_x = scene.render.resolution_y = CELL
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'OPEN_EXR'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.image_settings.color_depth = '16'
scene.view_settings.view_transform = 'Standard'

# ---- bake
if not SKIP_BAKE:
    bpy.context.view_layer.objects.active = dom
    for o in scene.objects: o.select_set(o is dom)
    with bpy.context.temp_override(object=dom, active_object=dom, selected_objects=[dom]):
        print("bake:", bpy.ops.fluid.bake_all())

# ---- render
frames = [2, 5, 9, 14, 20, 28, 38, 50, 64] if PREVIEW else list(range(1, FRAMES + 1))
frames = [fr for fr in frames if fr <= FRAMES]
for fr in frames:
    scene.frame_set(fr)
    scene.render.filepath = os.path.join(WORK, f"f_{fr:03d}.exr")
    bpy.ops.render.render(write_still=True)

# ---- pack: linear premultiplied EXR -> tonemapped, gamma-encoded, premultiplied 8-bit sheet
def load(fr):
    img = bpy.data.images.load(os.path.join(WORK, f"f_{fr:03d}.exr"))
    a = np.empty(CELL * CELL * 4, dtype=np.float32)
    img.pixels.foreach_get(a)
    bpy.data.images.remove(img)
    return a.reshape(CELL, CELL, 4)

def encode(px):
    rgb, a = np.clip(px[..., :3], 0, None), np.clip(px[..., 3:], 0, 1)
    rgb = 1.0 - np.exp(-rgb * 0.9)                 # soft shoulder: keeps the gradient inside the fire
    rgb = np.power(rgb, 1 / 2.2)
    rgb = np.minimum(rgb, 1.0)
    return np.concatenate([rgb, a], axis=-1)

cols = 3 if PREVIEW else GRID
rows = math.ceil(len(frames) / cols)
sheet = np.zeros((rows * CELL, cols * CELL, 4), dtype=np.float32)
for i, fr in enumerate(frames):
    r, c = divmod(i, cols)
    y0 = (rows - 1 - r) * CELL   # row 0 is the top row of the sheet (Unity's flipbook order)
    sheet[y0:y0 + CELL, c * CELL:(c + 1) * CELL] = encode(load(fr))

if PREVIEW:   # over a dark deck colour, to judge by eye
    bg = np.array([0.10, 0.11, 0.13], dtype=np.float32)
    sheet[..., :3] = sheet[..., :3] + bg * (1 - sheet[..., 3:])
    sheet[..., 3] = 1

img = bpy.data.images.new("sheet", cols * CELL, rows * CELL, alpha=True)
img.alpha_mode = 'CHANNEL_PACKED'   # write the channels as they are
img.colorspace_settings.name = 'Non-Color'
img.pixels.foreach_set(sheet.ravel())
img.filepath_raw = OUT
img.file_format = 'PNG'
img.save()
print("saved", OUT)

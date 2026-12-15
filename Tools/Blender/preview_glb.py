"""Importa um GLB, mostra triângulos e renderiza de 4 ângulos (frente, 3/4, lado e câmera do jogo).
Uso: blender -b -P Tools/Blender/preview_glb.py -- entrada.glb saida.png [alvo_tris]
"""
import bpy, sys, math
from mathutils import Vector
argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
target = int(argv[2]) if len(argv) > 2 else 0
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
for o in meshes:
    if target:
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
        m = o.modifiers.new("dec", "DECIMATE"); m.ratio = min(1.0, target / max(tris, 1))
        bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="dec")
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes)
print("TRIS", tris)
pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
ctr, size = (mn + mx) / 2, max(mx - mn)
sc = bpy.context.scene
for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try: sc.render.engine = eng; break
    except TypeError: pass
sc.render.resolution_x = sc.render.resolution_y = 512
sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True
bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (0.08, 0.08, 0.1, 1); bg.inputs[1].default_value = 0.6
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 3; sun.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(sun)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"; cam.data.ortho_scale = size * 1.3
views = [(0, 10), (35, 20), (90, 10), (0, 48.75)]  # (yaw, pitch); último = câmera do jogo
import os
tiles = []
for i, (yaw, pitch) in enumerate(views):
    y, p = math.radians(yaw), math.radians(pitch)
    d = Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))) * size * 3
    cam.location = ctr + d
    cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
    f = out.replace(".png", f"_{i}.png"); sc.render.filepath = f
    bpy.ops.render.render(write_still=True); tiles.append(f)
# junta os 4 em uma tira
imgs = [bpy.data.images.load(t) for t in tiles]
W = 512; strip = bpy.data.images.new("strip", W * 4, W)
px = [0.0] * (W * 4 * W * 4)
for k, im in enumerate(imgs):
    s = list(im.pixels)
    for row in range(W):
        a = row * W * 4; b = (row * W * 4 * 4) + k * W * 4
        px[b:b + W * 4] = s[a:a + W * 4]
strip.pixels = px; strip.filepath_raw = out; strip.file_format = "PNG"; strip.save()
for t in tiles: os.remove(t)

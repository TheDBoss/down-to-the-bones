"""Renderiza o esqueleto por cima da malha (raio-x) em 3 vistas, para conferir um rig gerado.
Uso: blender -b arquivo.blend -P Tools/Blender/show_rig.py -- saida.png [ACTION FRAME ...]
Com ACTION e quadros, aplica a ação e renderiza cada quadro numa linha (para ver a deformação).
"""
import bpy, sys, os, colorsys
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
out = argv[0]
action = argv[1] if len(argv) > 1 else None
frames = [int(f) for f in argv[2:]] or [1]
sc = bpy.context.scene
rig = next(o for o in sc.objects if o.type == "ARMATURE")
mesh = next(o for o in sc.objects if o.type == "MESH")
if action:
    rig.animation_data_create()
    rig.animation_data.action = bpy.data.actions[action]
    if hasattr(rig.animation_data, "action_slot") and bpy.data.actions[action].slots:
        rig.animation_data.action_slot = bpy.data.actions[action].slots[0]

chains = {}
for b in rig.data.bones:
    chains.setdefault(b.name.rsplit("_", 1)[0] if b.name[-2:].isdigit() else b.name, []).append(b.name)
keys = sorted(chains)
color = {}
for i, k in enumerate(keys):
    r, g, b_ = colorsys.hsv_to_rgb(i / max(len(keys), 1), 0.9, 1.0)
    for n in chains[k]:
        color[n] = (r, g, b_, 1)

bars = []


def make_bars():
    for o in bars:
        bpy.data.objects.remove(o, do_unlink=True)
    bars.clear()
    dg = bpy.context.evaluated_depsgraph_get()
    for pb in rig.pose.bones:
        h = rig.matrix_world @ pb.head; t = rig.matrix_world @ pb.tail
        L = (t - h).length
        if L < 1e-4:
            continue
        bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=max(0.02, L * 0.12), radius2=0.005, depth=L)
        o = bpy.context.active_object
        o.location = (h + t) / 2
        o.rotation_euler = (t - h).to_track_quat("Z", "Y").to_euler()
        o.color = color.get(pb.name, (1, 1, 1, 1))
        o.show_in_front = True
        bars.append(o)


sc.render.engine = "BLENDER_WORKBENCH"
sh = sc.display.shading
sh.light = "STUDIO"; sh.color_type = "OBJECT"; sh.show_xray = True; sh.xray_alpha = 0.35
mesh.color = (0.85, 0.85, 0.8, 1)
sc.render.resolution_x, sc.render.resolution_y = 512, 512
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"
dims = mesh.dimensions
cam.data.ortho_scale = max(dims) * 1.25
c = Vector((0, 0, dims.z / 2))
views = [Vector((0, -10, 0)), Vector((10, 0, 0)), Vector((0, -6, 8))]
tiles = []
for f in frames:
    sc.frame_set(f)
    make_bars()
    for k, d in enumerate(views):
        cam.location = c + d
        cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
        p = os.path.splitext(out)[0] + f"_{f}_{k}.png"
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        tiles.append(p)

# junta numa imagem só (linhas = quadros, colunas = vistas)
imgs = [bpy.data.images.load(p) for p in tiles]
W, Hh = 512 * len(views), 512 * len(frames)
big = bpy.data.images.new("sheet", W, Hh)
px = [0.0] * (W * Hh * 4)
for idx, im in enumerate(imgs):
    row, col = divmod(idx, len(views))
    src = list(im.pixels)
    y0 = (len(frames) - 1 - row) * 512
    for y in range(512):
        a = (y * 512) * 4
        b = ((y0 + y) * W + col * 512) * 4
        px[b:b + 512 * 4] = src[a:a + 512 * 4]
big.pixels = px
big.filepath_raw = out; big.file_format = "PNG"; big.save()
for p in tiles:
    os.remove(p)
print("RIGSHOT", out)

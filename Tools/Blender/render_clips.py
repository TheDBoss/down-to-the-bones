"""Renderiza clipes de um rig em quadros PNG (para virar GIF), com câmera parecida com a do jogo.
Uso: blender -b rig.blend -P Tools/Blender/render_clips.py -- pasta_saida PASSO ACAO [ACAO ...]
PASSO: renderiza 1 a cada PASSO quadros. Os quadros saem como 0000.png, 0001.png... na ordem das ações.
"""
import bpy, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
out, step, acts = argv[0], int(argv[1]), argv[2:]
os.makedirs(out, exist_ok=True)
sc = bpy.context.scene
rig = next(o for o in sc.objects if o.type == "ARMATURE")
mesh = next(o for o in sc.objects if o.type == "MESH")
H = mesh.dimensions.z
for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try:
        sc.render.engine = eng; break
    except TypeError:
        pass
sc.render.resolution_x, sc.render.resolution_y = 480, 400
sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True
bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value = (0.05, 0.05, 0.06, 1); bg.inputs[1].default_value = 1.0
bpy.ops.mesh.primitive_plane_add(size=40)
floor = bpy.context.active_object
fm = bpy.data.materials.new("floor"); fm.use_nodes = True
next(n for n in fm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.12, 0.11, 0.1, 1)
floor.data.materials.append(fm)
key = bpy.data.objects.new("key", bpy.data.lights.new("key", "SUN")); key.data.energy = 3
key.rotation_euler = (math.radians(45), 0, math.radians(-30)); sc.collection.objects.link(key)
torch = bpy.data.objects.new("torch", bpy.data.lights.new("torch", "POINT")); torch.data.energy = 900
torch.data.color = (1.0, 0.6, 0.3); torch.location = (-2.5, -3, 3.5); sc.collection.objects.link(torch)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.lens = 50
c = Vector((0, 0, H * 0.6))
d = Vector((0.35, -1, 1.1)).normalized() * H * 2.9
cam.location = c + d
cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
n = 0
rig.animation_data_create()
for a in acts:
    act = bpy.data.actions[a]
    rig.animation_data.action = act
    if act.slots:
        rig.animation_data.action_slot = act.slots[0]
    f0, f1 = (int(x) for x in act.frame_range)
    for f in range(f0, f1 + 1, step):
        sc.frame_set(f)
        sc.render.filepath = os.path.join(out, f"{n:04d}.png")
        bpy.ops.render.render(write_still=True)
        n += 1
print("FRAMES", n, out)

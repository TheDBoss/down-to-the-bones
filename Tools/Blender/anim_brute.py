"""Clipes da Hidra Bruta (chefe Falsas Hidras), feitos por script sobre o rig de rig_creature.py.

Clipes (30 fps): Idle (laço), Bite (boca grande), Jump_Slam (pula e esmaga), Strike_<pescoço> (bote de cada
cabeça pequena da frente), Hit, Death (afunda no chão), Emerge (sai do chão).
Uso:
  blender -b _work/mesh3d/brute_rig.blend -P Tools/Blender/anim_brute.py -- saida.fbx [previa.png]
Salva também <saida>.blend com as ações.
"""
import bpy, sys, os, math
from mathutils import Vector, Quaternion

argv = sys.argv[sys.argv.index("--") + 1:]
dst = argv[0]
preview = argv[1] if len(argv) > 1 else None
sc = bpy.context.scene
sc.render.fps = 30
rig = next(o for o in sc.objects if o.type == "ARMATURE")
mesh = next(o for o in sc.objects if o.type == "MESH")
P = rig.pose.bones
for pb in P:
    pb.rotation_mode = "QUATERNION"
H = mesh.dimensions.z
FRONT = Vector((0, -1, 0))
DOWN = Vector((0, 0, -1))

chains = {}
for b in rig.data.bones:
    if b.name[-2:].isdigit() and "_" in b.name:
        chains.setdefault(b.name.rsplit("_", 1)[0], []).append(b.name)
for k in chains:
    chains[k].sort()
necks = [k for k in chains if k.startswith("neck")]
legs = [k for k in chains if k.startswith("leg")]
front_necks = [k for k in necks if (rig.data.bones[chains[k][-1]].tail_local.y < -0.3 * H / 3)]
print("NECKS", necks, "FRONT", front_necks)


def rest3(name):
    return rig.data.bones[name].matrix_local.to_3x3()


def local_q(name, axis_arm, ang):
    """Rotação em torno de um eixo do espaço da armadura, escrita no espaço local do osso."""
    M = rest3(name)
    ax = (M.inverted() @ Vector(axis_arm)).normalized()
    return Quaternion(ax, ang)


def aim_q(name, target_dir, amount):
    b = rig.data.bones[name]
    cur = (b.tail_local - b.head_local).normalized()
    q = cur.rotation_difference(Vector(target_dir).normalized())
    ang = q.angle * amount
    if ang < 1e-5:
        return Quaternion()
    return local_q(name, q.axis, ang)


def side_axis(name):
    """Eixo para dobrar o osso para frente e para baixo (perpendicular a ele e ao 'para cima')."""
    b = rig.data.bones[name]
    d = (b.tail_local - b.head_local).normalized()
    ax = d.cross(Vector((0, 0, 1)))
    return ax.normalized() if ax.length > 1e-3 else Vector((1, 0, 0))


def new_action(name):
    a = bpy.data.actions.new(name)
    a.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = a
    for pb in P:
        pb.rotation_quaternion = Quaternion(); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
    return a


def key(frame, pose):
    """pose: {osso: (quat|None, loc_mundo|None, escala|None)}; ossos fora do dicionário ficam em repouso."""
    sc.frame_set(frame)
    for pb in P:
        q, loc, scl = pose.get(pb.name, (None, None, None))
        pb.rotation_quaternion = q if q is not None else Quaternion()
        pb.location = (rest3(pb.name).inverted() @ Vector(loc)) if loc is not None else Vector()
        pb.scale = scl if scl is not None else (1, 1, 1)
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        pb.keyframe_insert("location", frame=frame)
        pb.keyframe_insert("scale", frame=frame)


def merge(*poses):
    out = {}
    for p in poses:
        for n, (q, l, s) in p.items():
            q0, l0, s0 = out.get(n, (None, None, None))
            out[n] = (q if q0 is None else (q0 @ q if q is not None else q0), l if l is not None else l0, s if s is not None else s0)
    return out


def body(lean=0.0, head=0.0, jaw=0.0, chest=None):
    """lean: inclina o tronco para frente (rad); jaw: abre a boca grande (rad)."""
    x = Vector((1, 0, 0))
    p = {"belly": (local_q("belly", x, lean * 0.3), None, None),
         "chest": (local_q("chest", x, lean * 0.4 if chest is None else chest), None, None),
         "neck_main": (local_q("neck_main", x, lean * 0.3), None, None),
         "head": (local_q("head", x, head), None, None)}
    if "jaw" in P:
        p["jaw"] = (local_q("jaw", x, jaw), None, None)
    return p


def sway(t, amp, phase=0.0):
    p = {}
    for ci, c in enumerate(necks):
        for k, n in enumerate(chains[c]):
            a = amp * (0.5 + 0.5 * k / len(chains[c]))
            ph = 2 * math.pi * t + ci * 1.7 + k * 0.55 + phase
            ax1 = side_axis(n)
            q = local_q(n, ax1, a * math.sin(ph)) @ local_q(n, (0, 0, 1), a * 0.6 * math.cos(ph))
            p[n] = (q, None, None)
    return p


def droop(amount):
    p = {}
    for c in necks:
        for k, n in enumerate(chains[c]):
            p[n] = (local_q(n, side_axis(n), amount * (0.6 if k == 0 else 0.25)), None, None)
    return p


def root(z=0.0, sx=1.0, sz=1.0, y=0.0):
    """Sobe/desce e achata/estica a criatura inteira pela raiz (a raiz fica no chão, então os pés não afundam)."""
    # A raiz só escala (no Unity, a curva de posição do osso mais alto vira movimento de raiz e se perde);
    # o deslocamento vai no quadril, que carrega o corpo inteiro.
    return {"root": (None, None, _scale_root(sx, sz)), "hips": (None, (0, y, z), None)}


def _scale_root(sx, sz):
    M = rest3("root").inverted()
    v = M @ Vector((sx, sx, sz))
    return (abs(v.x), abs(v.y), abs(v.z))


made = []
# ---- Idle (laço de 2 s) ----
new_action("Idle")
for f in range(1, 62, 5):
    t = (f - 1) / 60
    br = math.sin(2 * math.pi * t)
    key(f, merge(sway(t, math.radians(7)), body(lean=math.radians(2) * br, jaw=math.radians(4) * (0.5 + 0.5 * br)),
                 root(sx=1 + 0.015 * br, sz=1 - 0.02 * br)))
made.append("Idle")

# ---- Bite: mordida da boca grande ----
new_action("Bite")
key(1, merge(sway(0, math.radians(7)), body()))
key(8, merge(sway(0.1, math.radians(7)), body(lean=math.radians(-14), head=math.radians(-8), jaw=math.radians(12))))
key(13, merge(sway(0.2, math.radians(9)), body(lean=math.radians(34), head=math.radians(14), jaw=math.radians(42)), root(y=-0.35)))
key(16, merge(sway(0.25, math.radians(9)), body(lean=math.radians(30), head=math.radians(10), jaw=0), root(y=-0.35)))
key(24, merge(sway(0.35, math.radians(7)), body(lean=math.radians(10))))
key(32, merge(sway(0.45, math.radians(7)), body()))
made.append("Bite")

# ---- Jump_Slam: agacha, pula, cai esmagando ----
new_action("Jump_Slam")
up = math.radians(-25); dn = math.radians(35)
key(1, merge(sway(0, math.radians(6)), body()))
key(10, merge(droop(math.radians(15)), body(lean=math.radians(12)), root(sx=1.14, sz=0.76)))
key(15, merge(droop(math.radians(25)), body(lean=math.radians(-6)), root(z=0.7, sx=0.9, sz=1.16)))
key(22, merge(droop(math.radians(10)), body(lean=math.radians(-4), jaw=math.radians(25)), root(z=2.1)))
key(28, merge(droop(up), body(lean=math.radians(10), jaw=math.radians(30)), root(z=0.9, sx=0.93, sz=1.1)))
key(31, merge(droop(dn), body(lean=math.radians(18), jaw=0), root(z=0.0, sx=1.28, sz=0.62)))
key(36, merge(droop(math.radians(10)), body(lean=math.radians(4)), root(sx=0.96, sz=1.06)))
key(46, merge(sway(0, math.radians(6)), body()))
made.append("Jump_Slam")

# ---- Strike_<pescoço>: bote de uma cabeça pequena ----
for c in front_necks:
    name = "Strike_" + c
    new_action(name)
    b0, b1 = chains[c][0], chains[c][1]
    tip = rig.data.bones[chains[c][-1]].tail_local
    base = rig.data.bones[b0].head_local
    target = Vector((tip.x * 0.4, -1.6 * H / 3, 0.35 * H)) - base
    back = (base - Vector((tip.x * 0.4, -1.6 * H / 3, 0.35 * H))) + Vector((0, 0, 0.8 * H))
    calm = sway(0, math.radians(6))

    def strike_pose(amount, curl, src=target):
        p = dict(calm)
        p[b0] = (aim_q(b0, src, amount), None, None)
        p[b1] = (local_q(b1, side_axis(b1), curl), None, None)
        for n in chains[c][2:]:
            p[n] = (local_q(n, side_axis(n), curl * 0.5), None, None)
        return p

    key(1, merge(calm, body()))
    key(7, merge(strike_pose(0.35, math.radians(-25), back), body()))
    key(11, merge(strike_pose(0.9, math.radians(20)), body(lean=math.radians(6))))
    key(15, merge(strike_pose(0.85, math.radians(10)), body(lean=math.radians(4))))
    key(24, merge(calm, body()))
    made.append(name)

# ---- Hit ----
new_action("Hit")
key(1, merge(sway(0, math.radians(6)), body()))
key(4, merge(droop(math.radians(-15)), body(lean=math.radians(-16), head=math.radians(-10), jaw=math.radians(20)), root(sx=0.95, sz=1.05)))
key(13, merge(sway(0, math.radians(6)), body()))
made.append("Hit")

# ---- Death: desaba e afunda ----
new_action("Death")
key(1, merge(sway(0, math.radians(6)), body()))
key(14, merge(droop(math.radians(-20)), body(lean=math.radians(-18), jaw=math.radians(45))))
key(30, merge(droop(math.radians(60)), body(lean=math.radians(30), jaw=math.radians(30)), root(sx=1.1, sz=0.8)))
key(70, merge(droop(math.radians(70)), body(lean=math.radians(35), jaw=math.radians(30)), root(z=-H * 0.9, sx=1.1, sz=0.8)))
made.append("Death")

# ---- Emerge: sai do chão ----
new_action("Emerge")
key(1, merge(droop(math.radians(50)), body(lean=math.radians(25)), root(z=-H * 0.95)))
key(30, merge(droop(math.radians(20)), body(lean=math.radians(8), jaw=math.radians(30)), root(z=-0.1, sx=0.92, sz=1.12)))
key(38, merge(droop(math.radians(-12)), body(lean=math.radians(-10), jaw=math.radians(40)), root(sx=1.06, sz=0.94)))
key(50, merge(sway(0, math.radians(6)), body()))
made.append("Emerge")

for a in bpy.data.actions:
    a.frame_range  # força o cálculo
print("ACTIONS", [(a.name, tuple(int(x) for x in a.frame_range)) for a in bpy.data.actions])

# ---- exporta ----
rig.animation_data.action = bpy.data.actions["Idle"]
sc.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=os.path.splitext(os.path.abspath(dst))[0] + ".blend", copy=True)
bpy.ops.object.select_all(action="DESELECT")
rig.select_set(True); mesh.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                         axis_forward="-Z", axis_up="Y", object_types={"MESH", "ARMATURE"},
                         add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                         bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
                         path_mode="STRIP", embed_textures=False)
print("EXPORTED", dst)

# ---- prévia: poses-chave renderizadas com textura ----
if preview:
    shots = [("Idle", 1), ("Bite", 8), ("Bite", 13), ("Jump_Slam", 10), ("Jump_Slam", 22), ("Jump_Slam", 31)]
    if made and any(m.startswith("Strike_") for m in made):
        shots.append((next(m for m in made if m.startswith("Strike_")), 11))
    shots += [("Death", 30), ("Emerge", 30)]
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            sc.render.engine = eng; break
        except TypeError:
            pass
    sc.render.resolution_x = sc.render.resolution_y = 420
    sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.08, 0.08, 0.1, 1); bg.inputs[1].default_value = 1.2
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 3.5
    sun.rotation_euler = (math.radians(50), 0, math.radians(-35)); sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = H * 2.3
    c = Vector((0, 0, H * 0.55))
    cam.location = c + Vector((H * 1.6, -H * 2.6, H * 1.3))
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
    tiles = []
    for act, f in shots:
        rig.animation_data.action = bpy.data.actions[act]
        sc.frame_set(f)
        p = os.path.splitext(preview)[0] + f"_{act}_{f}.png"
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        tiles.append(p)
    imgs = [bpy.data.images.load(p) for p in tiles]
    cols = 3; rows = math.ceil(len(imgs) / cols); S = 420
    big = bpy.data.images.new("sheet", S * cols, S * rows)
    px = [0.0] * (S * cols * S * rows * 4)
    for i, im in enumerate(imgs):
        r, cc = divmod(i, cols)
        srcp = list(im.pixels)
        y0 = (rows - 1 - r) * S
        for y in range(S):
            a = y * S * 4; b = ((y0 + y) * S * cols + cc * S) * 4
            px[b:b + S * 4] = srcp[a:a + S * 4]
    big.pixels = px
    big.filepath_raw = preview; big.file_format = "PNG"; big.save()
    for p in tiles:
        os.remove(p)
    print("PREVIEW", preview, [f"{a}:{f}" for a, f in shots])

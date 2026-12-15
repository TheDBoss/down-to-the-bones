"""Ajudantes comuns para clipes de criatura feitos por script (rigs de rig_creature.py).
Carregar com exec(open(caminho).read()) depois de definir argv; deixa rig, mesh, P, H, chains, necks,
legs, front_necks e as funções de pose (local_q, aim_q, side_axis, new_action, key, merge, body, sway,
droop, root) no escopo de quem chama.
"""
import bpy, math
from mathutils import Vector, Quaternion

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



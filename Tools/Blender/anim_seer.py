"""Clipes da Hidra Vidente (chefe Falsas Hidras: a mágica e psiônica), sobre o rig de rig_creature.py.

Clipes (30 fps): Idle (laço), Cast (conjura para a frente), Chant (canto psiônico, laço), Channel (canaliza,
laço), Peck_<pescoço> (bicada de cada cabeça), Hit, Death (desaba e afunda), Emerge (sai do chão).
Uso:
  blender -b _work/mesh3d/seer_rig.blend -P Tools/Blender/anim_seer.py -- saida.fbx
Salva também <saida>.blend com as ações.
"""
import bpy, sys, os, math
from mathutils import Vector, Quaternion

argv = sys.argv[sys.argv.index("--") + 1:]
dst = argv[0]
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "creature_anim_common.py"), encoding="utf-8").read())

roots_ = [k for k in chains if k.startswith(("tail", "leg"))]
UP = Vector((0, 0, 1))


def wiggle(t, amp, speed=1.0):
    """Raízes e braços da base mexendo devagar, como dedos."""
    p = {}
    for ci, c in enumerate(roots_):
        for k, n in enumerate(chains[c]):
            ph = 2 * math.pi * t * speed + ci * 2.1 + k * 0.8
            p[n] = (local_q(n, side_axis(n), amp * math.sin(ph)), None, None)
    return p


def column(t, amp):
    """A coluna balança em S (cada osso do corpo com fase diferente)."""
    p = {}
    for k, n in enumerate(("belly", "chest", "neck_main", "head")):
        if n in P:
            ph = 2 * math.pi * t + k * 0.9
            p[n] = (local_q(n, (1, 0, 0), amp * math.sin(ph)) @ local_q(n, (0, 1, 0), amp * 0.7 * math.cos(ph)), None, None)
    return p


def raise_necks(amount, dir_vec=UP, spread=0.0):
    """Ergue os pescoços na direção dir_vec (mistura com o repouso por amount); spread abre para os lados."""
    p = {}
    for c in necks:
        b0 = rig.data.bones[chains[c][0]]
        out = Vector((b0.tail_local.x, b0.tail_local.y, 0))
        out = out.normalized() if out.length > 1e-3 else Vector((1, 0, 0))
        target = (Vector(dir_vec).normalized() + out * spread).normalized()
        p[chains[c][0]] = (aim_q(chains[c][0], target, amount), None, None)
        for n in chains[c][1:]:
            p[n] = (local_q(n, side_axis(n), -0.12 * amount), None, None)
    return p


made = []
# ---- Idle (laço de 3 s): balanço lento e estranho ----
new_action("Idle")
for f in range(1, 92, 6):
    t = (f - 1) / 90
    key(f, merge(sway(t, math.radians(8)), column(t, math.radians(2.5)), wiggle(t, math.radians(5))))
made.append("Idle")

# ---- Cast: recua, ergue as cabeças e lança para a frente ----
new_action("Cast")
fwd = Vector((0, -1, 0.35))
key(1, merge(sway(0, math.radians(8)), wiggle(0, math.radians(5))))
key(12, merge(raise_necks(0.7, Vector((0, 0.4, 1))), body(lean=math.radians(-14)), wiggle(0.1, math.radians(10)), root(sx=0.97, sz=1.04)))
key(18, merge(raise_necks(0.85, fwd), body(lean=math.radians(16)), wiggle(0.2, math.radians(12)), root(sx=1.03, sz=0.97)))
key(26, merge(raise_necks(0.6, fwd), body(lean=math.radians(8)), wiggle(0.3, math.radians(6))))
key(38, merge(sway(0.4, math.radians(8)), wiggle(0.4, math.radians(5))))
made.append("Cast")

# ---- Chant (laço de 2 s): pescoços em pé, tremor rápido, corpo pulsando ----
new_action("Chant")
for f in range(1, 62, 2):
    t = (f - 1) / 60
    tr = math.radians(3) * math.sin(2 * math.pi * t * 7)
    pul = math.sin(2 * math.pi * t * 2)
    key(f, merge(raise_necks(0.8, UP, spread=0.25), sway(t * 7, math.radians(2.5)), column(t * 3, tr),
                 wiggle(t, math.radians(8), 2.0), root(sx=1 + 0.02 * pul, sz=1 - 0.02 * pul)))
made.append("Chant")

# ---- Channel (laço de 2 s): pescoços abertos girando devagar em volta ----
new_action("Channel")
for f in range(1, 62, 5):
    t = (f - 1) / 60
    p = {}
    for ci, c in enumerate(necks):
        ang = 2 * math.pi * t + ci * (2 * math.pi / max(len(necks), 1))
        d = Vector((math.cos(ang) * 0.9, math.sin(ang) * 0.9, 0.6))
        p[chains[c][0]] = (aim_q(chains[c][0], d, 0.55), None, None)
    key(f, merge(p, column(t, math.radians(2)), wiggle(t, math.radians(6))))
made.append("Channel")

# ---- Peck_<pescoço>: bicada de cada cabeça ----
for c in necks:
    name = "Peck_" + c
    new_action(name)
    b0, b1 = chains[c][0], chains[c][1]
    tip = rig.data.bones[chains[c][-1]].tail_local
    base = rig.data.bones[b0].head_local
    aim_pt = Vector((tip.x * 0.5, -0.45 * H, 0.15 * H))
    calm = merge(sway(0, math.radians(8)), wiggle(0, math.radians(5)))

    def peck(amount, curl, src):
        p = dict(calm)
        p[b0] = (aim_q(b0, src, amount), None, None)
        p[b1] = (local_q(b1, side_axis(b1), curl), None, None)
        for n in chains[c][2:]:
            p[n] = (local_q(n, side_axis(n), curl * 0.6), None, None)
        return p

    key(1, calm)
    key(6, peck(0.4, math.radians(-30), (base + Vector((0, 0.3 * H, 0.5 * H))) - base))
    key(10, peck(0.9, math.radians(25), aim_pt - base))
    key(13, peck(0.85, math.radians(15), aim_pt - base))
    key(22, calm)
    made.append(name)

# ---- Hit ----
new_action("Hit")
key(1, merge(sway(0, math.radians(8)), wiggle(0, math.radians(5))))
key(4, merge(raise_necks(0.3, Vector((0, 0.6, 1))), body(lean=math.radians(-12)), wiggle(0.1, math.radians(14)), root(sx=0.96, sz=1.04)))
key(14, merge(sway(0.1, math.radians(8)), wiggle(0.2, math.radians(5))))
made.append("Hit")

# ---- Death: a coluna dobra, os pescoços caem e tudo afunda ----
new_action("Death")
key(1, merge(sway(0, math.radians(8)), wiggle(0, math.radians(5))))
key(12, merge(raise_necks(0.9, UP, spread=0.4), body(lean=math.radians(-10)), wiggle(0.2, math.radians(18))))
key(32, merge(droop(math.radians(70)), body(lean=math.radians(40), head=math.radians(20)), wiggle(0.4, math.radians(10))))
key(75, merge(droop(math.radians(80)), body(lean=math.radians(50), head=math.radians(25)), root(z=-H * 0.85, sx=1.05, sz=0.85)))
made.append("Death")

# ---- Emerge: sobe do chão desenrolando ----
new_action("Emerge")
key(1, merge(droop(math.radians(60)), body(lean=math.radians(20)), root(z=-H * 0.95, sz=0.8)))
key(32, merge(droop(math.radians(25)), body(lean=math.radians(6)), wiggle(0.3, math.radians(15)), root(z=-0.15, sz=1.05)))
key(42, merge(raise_necks(0.7, UP, spread=0.3), body(lean=math.radians(-6)), wiggle(0.5, math.radians(10))))
key(56, merge(sway(0, math.radians(8)), wiggle(0, math.radians(5))))
made.append("Emerge")

print("ACTIONS", [(a.name, tuple(int(x) for x in a.frame_range)) for a in bpy.data.actions])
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

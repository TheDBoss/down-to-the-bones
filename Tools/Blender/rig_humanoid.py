"""Põe um esqueleto humanoide em um personagem gerado por IA (malha única, em pé, de frente para -Y).

O esqueleto usa os mesmos nomes de ossos do KayKit Rig_Medium (hips, spine, chest, head, upperarm.l, ...),
então o Unity mapeia como Humanoid e reaproveita as animações do KayKit por retarget.
As juntas são achadas pela forma da malha (proporções humanas + pontos extremos dos braços e pés).
Uso:
  blender -b -P Tools/Blender/rig_humanoid.py -- entrada.glb saida.fbx [pose.png]
Com pose.png, também renderiza o personagem posado (braços e pernas mexidos) para conferir os pesos.
"""
import bpy, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst = argv[0], argv[1]
pose_png = argv[2] if len(argv) > 2 else None

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
mesh = next(o for o in bpy.context.scene.objects if o.type == "MESH")
bpy.context.view_layer.objects.active = mesh
mesh.select_set(True)
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
V = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
H = max(v.z for v in V)


def band(z0, z1, side=0):
    pts = [v for v in V if z0 * H <= v.z <= z1 * H]
    if side:
        pts = [v for v in pts if v.x * side > 0.02 * H]
    return pts


def mean(pts):
    n = max(len(pts), 1)
    return Vector((sum(p.x for p in pts) / n, sum(p.y for p in pts) / n, sum(p.z for p in pts) / n))


def pct(vals, q):
    vals = sorted(vals)
    return vals[min(len(vals) - 1, int(q * len(vals)))]


j = {}
cy = mean(band(0.45, 0.75)).y
j["hips"] = Vector((0, cy, 0.52 * H))
j["spine"] = Vector((0, cy, 0.60 * H))
j["chest"] = Vector((0, cy, 0.70 * H))
j["head"] = Vector((0, mean(band(0.86, 0.95)).y, 0.85 * H))
head_top = Vector((0, j["head"].y, H))
torso_x = pct([abs(v.x) for v in band(0.70, 0.76)], 0.80)
for s, sfx in ((1, "l"), (-1, "r")):
    leg = band(0.30, 0.45, s)
    lx = mean(leg).x if leg else s * 0.09 * H
    foot = band(0.0, 0.05, s)
    fm = mean(foot) if foot else Vector((lx, cy, 0))
    toe_y = min(v.y for v in foot) if foot else fm.y - 0.06 * H
    j["upperleg." + sfx] = Vector((lx, cy, 0.50 * H))
    j["lowerleg." + sfx] = Vector((lx * 0.95 + fm.x * 0.05, cy - 0.01 * H, 0.28 * H))
    j["foot." + sfx] = Vector((fm.x, fm.y + 0.02 * H, 0.06 * H))
    j["toes." + sfx] = Vector((fm.x, toe_y + 0.02 * H, 0.015 * H))
    j["toes_end." + sfx] = Vector((fm.x, toe_y, 0.015 * H))
    # mão: ponto mais afastado do tronco entre 35% e 62% da altura
    arm = band(0.33, 0.62, s)
    far = pct([abs(v.x) for v in arm], 0.93) if arm else torso_x * 1.4
    hand_pts = [v for v in arm if abs(v.x) >= far]
    hm = mean(hand_pts) if hand_pts else Vector((s * far, cy, 0.45 * H))
    sh = Vector((s * torso_x * 0.85, cy, 0.80 * H))
    j["upperarm." + sfx] = sh
    j["lowerarm." + sfx] = sh.lerp(hm, 0.47) + Vector((0, 0.015 * H, 0))
    j["wrist." + sfx] = sh.lerp(hm, 0.86)
    j["hand." + sfx] = sh.lerp(hm, 0.93)
    j["handslot." + sfx] = hm + (hm - sh).normalized() * 0.04 * H
    j["handslot_end." + sfx] = j["handslot." + sfx] + (hm - sh).normalized() * 0.04 * H

# esqueleto com a mesma hierarquia do KayKit Rig_Medium
parents = {"hips": "root", "spine": "hips", "chest": "spine", "head": "chest"}
for sfx in ("l", "r"):
    parents.update({f"upperarm.{sfx}": "chest", f"lowerarm.{sfx}": f"upperarm.{sfx}", f"wrist.{sfx}": f"lowerarm.{sfx}",
                    f"hand.{sfx}": f"wrist.{sfx}", f"handslot.{sfx}": f"hand.{sfx}",
                    f"upperleg.{sfx}": "hips", f"lowerleg.{sfx}": f"upperleg.{sfx}", f"foot.{sfx}": f"lowerleg.{sfx}",
                    f"toes.{sfx}": f"foot.{sfx}"})
tails = {"hips": j["spine"], "spine": j["chest"], "chest": j["head"], "head": head_top}
for sfx in ("l", "r"):
    tails.update({f"upperarm.{sfx}": j[f"lowerarm.{sfx}"], f"lowerarm.{sfx}": j[f"wrist.{sfx}"],
                  f"wrist.{sfx}": j[f"hand.{sfx}"], f"hand.{sfx}": j[f"handslot.{sfx}"],
                  f"handslot.{sfx}": j[f"handslot_end.{sfx}"],
                  f"upperleg.{sfx}": j[f"lowerleg.{sfx}"], f"lowerleg.{sfx}": j[f"foot.{sfx}"],
                  f"foot.{sfx}": j[f"toes.{sfx}"], f"toes.{sfx}": j[f"toes_end.{sfx}"]})

arm_data = bpy.data.armatures.new("Rig_Medium")
rig = bpy.data.objects.new("Rig_Medium", arm_data)
bpy.context.scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
eb = arm_data.edit_bones
root = eb.new("root"); root.head = (0, 0, 0); root.tail = (0, 0, 0.1 * H)
order = ["hips", "spine", "chest", "head"] + [f"{b}.{s}" for s in ("l", "r") for b in
          ("upperarm", "lowerarm", "wrist", "hand", "handslot", "upperleg", "lowerleg", "foot", "toes")]
for name in order:
    b = eb.new(name)
    b.head = j[name]; b.tail = tails[name]
    if (b.tail - b.head).length < 1e-3:
        b.tail = b.head + Vector((0, 0, 0.02 * H))
for name in order:
    p = eb[parents[name]]
    eb[name].parent = p
    eb[name].use_connect = False
bpy.ops.object.mode_set(mode="OBJECT")

# pesos automáticos (calor dos ossos); handslot não deforma
for name in ("handslot.l", "handslot.r", "root"):
    arm_data.bones[name].use_deform = False
bpy.ops.object.select_all(action="DESELECT")
mesh.select_set(True); rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.parent_set(type="ARMATURE_AUTO")
unweighted = sum(1 for v in mesh.data.vertices if not v.groups)
print("HEAT_UNWEIGHTED", unweighted, "of", len(mesh.data.vertices))
if unweighted > 0.02 * len(mesh.data.vertices):
    # Calor falhou (malha gerada por IA costuma ter partes soltas): peso pela distância até cada osso.
    deform = [b for b in arm_data.bones if b.use_deform]
    segs = [(b.name, Vector(b.head_local), Vector(b.tail_local)) for b in deform]
    for g in list(mesh.vertex_groups):
        mesh.vertex_groups.remove(g)
    groups = {n: mesh.vertex_groups.new(name=n) for n, _, _ in segs}

    def seg_dist(p, a, b):
        ab = b - a
        t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
        return (p - (a + ab * t)).length

    for v in mesh.data.vertices:
        p = v.co
        ds = sorted(((seg_dist(p, a, b), n) for n, a, b in segs))[:3]
        side = 1 if p.x > 0.03 * H else (-1 if p.x < -0.03 * H else 0)
        # não deixa um lado do corpo puxar o outro
        ds = [(d, n) for d, n in ds if not ((n.endswith(".l") and side < 0) or (n.endswith(".r") and side > 0))] or ds
        w = [(1.0 / max(d, 1e-4) ** 4, n) for d, n in ds]
        tot = sum(x for x, _ in w)
        for x, n in w:
            if x / tot > 0.02:
                groups[n].add([v.index], x / tot, "REPLACE")
print("UNWEIGHTED", sum(1 for v in mesh.data.vertices if not v.groups))

name = os.path.splitext(os.path.basename(dst))[0]
mesh.name = name
bpy.ops.object.select_all(action="DESELECT")
mesh.select_set(True); rig.select_set(True)
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                         axis_forward="-Z", axis_up="Y", object_types={"MESH", "ARMATURE"},
                         add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
                         use_armature_deform_only=False, bake_anim=False, path_mode="STRIP", embed_textures=False)
print("EXPORTED", dst)

if pose_png:
    pb = rig.pose.bones
    pb["upperarm.l"].rotation_mode = pb["upperarm.r"].rotation_mode = "XYZ"
    pb["upperarm.l"].rotation_euler = (math.radians(-70), 0, 0)
    pb["lowerarm.l"].rotation_mode = "XYZ"; pb["lowerarm.l"].rotation_euler = (math.radians(-60), 0, 0)
    pb["upperleg.r"].rotation_mode = "XYZ"; pb["upperleg.r"].rotation_euler = (math.radians(-40), 0, 0)
    pb["lowerleg.r"].rotation_mode = "XYZ"; pb["lowerleg.r"].rotation_euler = (math.radians(50), 0, 0)
    pb["head"].rotation_mode = "XYZ"; pb["head"].rotation_euler = (0, 0, math.radians(30))
    sc = bpy.context.scene
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try: sc.render.engine = eng; break
        except TypeError: pass
    sc.render.resolution_x, sc.render.resolution_y = 1024, 512
    sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[1].default_value = 1.5
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = H * 2.4
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 4
    sun.rotation_euler = (math.radians(50), 0, math.radians(-30)); sc.collection.objects.link(sun)
    cam.location = (H * 1.2, -H * 3.0, H * 0.6)
    cam.rotation_euler = (Vector((0, 0, H * 0.5)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = pose_png
    bpy.ops.render.render(write_still=True)

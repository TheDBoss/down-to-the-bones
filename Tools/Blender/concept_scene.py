"""Concept art da identidade visual do Down to the Bones (Docs/arte/guia-de-estilo.md).

Monta uma sala de masmorra low poly com a paleta mestre (dtb_palette.py), o baú real
(SM_Chest_Loot), um aventureiro, um esqueleto, tochas e loot nas 6 cores de raridade,
e renderiza com a câmera do jogo (48,75°, FOV 33,5°, 24 m) e de perto.

Rodar (gere o baú antes com chest_loot.py, que cria _work/chest_loot/SM_Chest_Loot.blend):
  python .claude/skills/blender-lpm-skill/scripts/bl.py --script Tools/Blender/concept_scene.py -- --out Docs/img
"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, ".claude", "skills", "blender-lpm-skill", "scripts"))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
import lpm  # noqa: E402
import dtb_palette  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[argv.index("--out") + 1] if "--out" in argv else os.path.join(ROOT, "Docs", "img"))
FAST = "--fast" in argv
CHEST_BLEND = os.path.join(ROOT, "_work", "chest_loot", "SM_Chest_Loot.blend")

lpm.reset()
P = lpm.Palette(dtb_palette.ENTRIES)
SHARED = {"mat": None}
TRIS = {}
OUTLINED = []
rng = random.Random(7)


def build(name, parts, loc=(0, 0, 0), rot=0.0, budget=None, outline=0.0, count=True, ground=True):
    ob = lpm.finish(name, parts, P, budget=budget, ground=ground, center=ground)
    made = ob.data.materials[0]
    if SHARED["mat"] is None:
        SHARED["mat"] = made
    else:                                   # uma paleta, um material para tudo
        ob.data.materials.clear()
        ob.data.materials.append(SHARED["mat"])
        for key in ("lpm_base_image", "lpm_mask_image", "lpm_emission_image"):
            if key in made and made[key] in bpy.data.images:
                bpy.data.images.remove(bpy.data.images[made[key]])
        bpy.data.materials.remove(made)
    ob.location = loc
    ob.rotation_euler = (0, 0, math.radians(rot))
    if count:
        base = name.split(".")[0].rstrip("0123456789_")
        TRIS.setdefault(base, lpm.tri_count(ob))
    if outline:
        OUTLINED.append((ob, outline))
    return ob


# --------------------------------------------------------------------------- personagens

def hero():
    p = []
    for s in (-1, 1):
        p.append(lpm.box(f"boot{s}", (0.17, 0.25, 0.17), at=(s * 0.11, -0.02, 0), color=P["leather"], taper=(0.95, 0.85)))
        p.append(lpm.box(f"leg{s}", (0.15, 0.16, 0.30), at=(s * 0.11, 0, 0.16), color=P["hair"]))
        p.append(lpm.box(f"arm{s}", (0.13, 0.15, 0.36), at=(s * 0.31, 0, 0.56), color=P["cloth_teal"]))
        p.append(lpm.box(f"glove{s}", (0.14, 0.15, 0.13), at=(s * 0.31, 0, 0.44), color=P["leather"]))
        p.append(lpm.box(f"pad{s}", (0.20, 0.24, 0.12), at=(s * 0.30, 0, 0.88), color=P["iron"], taper=(0.7, 0.8)))
    p.append(lpm.box("tunic", (0.44, 0.28, 0.20), at=(0, 0, 0.44), color=P["cloth_teal"], taper=(0.95, 0.95)))
    p.append(lpm.box("chest", (0.46, 0.30, 0.36), at=(0, 0, 0.60), color=P["cloth_teal"], taper=(1.08, 1.0)))
    p.append(lpm.box("belt", (0.47, 0.31, 0.07), at=(0, 0, 0.58), color=P["leather"]))
    p.append(lpm.box("buckle", (0.08, 0.02, 0.06), at=(0, -0.16, 0.585), color=P["gold"]))
    p.append(lpm.box("strap", (0.07, 0.31, 0.38), at=(0.08, 0, 0.62), color=P["leather"]))
    p.append(lpm.box("neck", (0.16, 0.16, 0.06), at=(0, 0, 0.96), color=P["skin"]))
    # cabeça de 8 lados: lê como "redonda" sem virar cubo de Roblox/Minecraft
    p.append(lpm.prism("head", 8, 0.205, 0.34, at=(0, 0, 0.98), color=P["skin"], radius_top=0.18, rotate=22.5))
    p.append(lpm.prism("hair", 8, 0.215, 0.10, at=(0, 0.01, 1.27), color=P["hair"], radius_top=0.14, rotate=22.5))
    p.append(lpm.box("hair_back", (0.36, 0.10, 0.26), at=(0, 0.15, 1.04), color=P["hair"]))
    p.append(lpm.box("fringe", (0.30, 0.05, 0.07), at=(0.03, -0.175, 1.22), color=P["hair"], taper=(0.8, 1.0)))
    p.append(lpm.box("nose", (0.05, 0.03, 0.05), at=(0, -0.195, 1.08), color=P["skin"]))
    for s in (-1, 1):
        p.append(lpm.box(f"eye{s}", (0.045, 0.02, 0.065), at=(s * 0.075, -0.19, 1.12), color=P["black"]))
    p.append(lpm.box("cape", (0.40, 0.05, 0.62), at=(0, 0.18, 0.30), color=P["cloth_red"], taper=(1.1, 1.0)))
    # espada na mão direita, apontada para a frente
    sw = [lpm.box("grip", (0.04, 0.04, 0.14), at=(0, 0, -0.07), color=P["leather"]),
          lpm.box("guard", (0.20, 0.05, 0.04), at=(0, 0, 0.07), color=P["iron_dark"]),
          lpm.box("blade", (0.07, 0.025, 0.62), at=(0, 0, 0.11), color=P["iron"], taper=(0.6, 1.0)),
          lpm.box("pommel", (0.06, 0.06, 0.05), at=(0, 0, -0.12), color=P["gold"])]
    for o in sw:
        lpm.rotate(o, -70, "X")
        lpm.move(o, 0.31, -0.05, 0.50)
    p += sw
    # escudo redondo no braço esquerdo
    sh = [lpm.prism("shield", 8, 0.25, 0.05, at=(0, 0, 0), color=P["wood"], rotate=22.5),
          lpm.prism("shield_rim", 8, 0.27, 0.04, at=(0, 0, 0.005), color=P["iron_dark"], rotate=22.5),
          lpm.prism("boss", 6, 0.07, 0.05, at=(0, 0, 0.04), color=P["iron"], radius_top=0.04)]
    for o in sh:
        lpm.rotate(o, -90, "Y")
        lpm.move(o, -0.40, -0.02, 0.62)
    p += sh
    for o in p:
        lpm.scale(o, 1.2, 1.2, 1.2)
    return p


def skeleton(alive=True):
    p = []
    for s in (-1, 1):
        p.append(lpm.box(f"foot{s}", (0.11, 0.20, 0.06), at=(s * 0.10, -0.03, 0), color=P["bone"]))
        p.append(lpm.box(f"shin{s}", (0.06, 0.06, 0.25), at=(s * 0.10, 0, 0.06), color=P["bone"]))
        p.append(lpm.box(f"knee{s}", (0.09, 0.09, 0.06), at=(s * 0.10, 0, 0.30), color=P["bone_shadow"]))
        p.append(lpm.box(f"thigh{s}", (0.07, 0.07, 0.20), at=(s * 0.10, 0, 0.35), color=P["bone"]))
        p.append(lpm.box(f"uarm{s}", (0.06, 0.06, 0.24), at=(s * 0.27, 0, 0.60), color=P["bone"]))
        p.append(lpm.box(f"farm{s}", (0.05, 0.05, 0.22), at=(s * 0.27, 0, 0.38), color=P["bone"]))
        p.append(lpm.box(f"hand{s}", (0.08, 0.08, 0.08), at=(s * 0.27, 0, 0.32), color=P["bone_shadow"]))
    p.append(lpm.box("pelvis", (0.30, 0.16, 0.10), at=(0, 0, 0.54), color=P["bone"], taper=(1.1, 1.0)))
    p.append(lpm.box("spine", (0.06, 0.06, 0.20), at=(0, 0.03, 0.62), color=P["bone_shadow"]))
    for i, z in enumerate((0.66, 0.73, 0.80)):
        p.append(lpm.box(f"rib{i}", (0.36 - i * 0.0 + (0.04 if i == 2 else 0), 0.22, 0.04), at=(0, 0, z), color=P["bone"]))
    p.append(lpm.box("collar", (0.48, 0.12, 0.06), at=(0, 0.02, 0.86), color=P["bone"]))
    p.append(lpm.box("rags", (0.34, 0.18, 0.14), at=(0, 0, 0.47), color=P["leather"], taper=(1.15, 1.0)))
    p.append(lpm.box("skull", (0.36, 0.34, 0.30), at=(0, 0, 0.96), color=P["bone"], taper=(1.0, 0.95)))
    p.append(lpm.box("jaw", (0.26, 0.26, 0.08), at=(0, -0.02, 0.89), color=P["bone_shadow"]))
    p.append(lpm.box("teeth", (0.20, 0.02, 0.04), at=(0, -0.156, 0.95), color=P["cloth_cream"]))
    for s in (-1, 1):
        p.append(lpm.box(f"socket{s}", (0.10, 0.02, 0.09), at=(s * 0.08, -0.172, 1.03), color=P["black"]))
        if alive:
            p.append(lpm.box(f"glow{s}", (0.04, 0.02, 0.04), at=(s * 0.08, -0.18, 1.055), color=P["soul"]))
    p.append(lpm.box("nose", (0.04, 0.02, 0.05), at=(0, -0.172, 0.98), color=P["black"]))
    if alive:   # espada enferrujada erguida
        sw = [lpm.box("s_grip", (0.04, 0.04, 0.12), at=(0, 0, -0.06), color=P["wood_dark"]),
              lpm.box("s_guard", (0.16, 0.05, 0.04), at=(0, 0, 0.06), color=P["rust"]),
              lpm.box("s_blade", (0.07, 0.025, 0.55), at=(0, 0, 0.10), color=P["iron_dark"], taper=(0.5, 1.0))]
        for o in sw:
            lpm.rotate(o, -40, "X")
            lpm.move(o, 0.27, -0.04, 0.36)
        p += sw
    for o in p:
        lpm.scale(o, 1.25, 1.25, 1.25)
    return p


def bone_pile():
    p = [lpm.box("pile_skull", (0.30, 0.28, 0.24), at=(0.1, 0, 0), color=P["bone"], taper=(1.0, 0.95)),
         lpm.box("pile_sock", (0.20, 0.02, 0.08), at=(0.1, -0.15, 0.11), color=P["black"])]
    for i in range(6):
        b = lpm.box(f"pile_b{i}", (0.06, 0.40, 0.06), at=(0, 0, 0), color=P["bone"] if i % 2 else P["bone_shadow"])
        lpm.rotate(b, rng.uniform(0, 180), "Z")
        lpm.move(b, rng.uniform(-0.35, 0.25), rng.uniform(-0.2, 0.25), 0.0)
        p.append(b)
    p.append(lpm.box("pile_rib", (0.34, 0.20, 0.05), at=(-0.25, 0.15, 0), color=P["bone"]))
    return p


# --------------------------------------------------------------------------- props

def torch(wall_axis="y"):
    p = [lpm.box("bracket", (0.10, 0.20, 0.06), at=(0, 0.10, 0), color=P["iron_dark"]),
         lpm.box("plate", (0.14, 0.03, 0.22), at=(0, 0.19, -0.08), color=P["iron_dark"]),
         lpm.prism("stick", 6, 0.035, 0.36, at=(0, 0, -0.12), color=P["wood"], radius_top=0.05),
         lpm.prism("wrap", 6, 0.065, 0.08, at=(0, 0, 0.20), color=P["leather"]),
         lpm.prism("flame", 6, 0.09, 0.30, at=(0, 0, 0.26), color=P["flame"], radius_top=0.0),
         lpm.prism("flame_core", 5, 0.05, 0.18, at=(0, -0.01, 0.27), color=P["flame_core"], radius_top=0.0)]
    return p


def barrel():
    p = [lpm.prism("barrel", 10, 0.30, 0.80, at=(0, 0, 0), color=P["wood"]),
         lpm.prism("barrel_top", 10, 0.27, 0.02, at=(0, 0, 0.80), color=P["wood_dark"])]
    for z in (0.10, 0.62):
        p.append(lpm.prism(f"band{z}", 10, 0.315, 0.07, at=(0, 0, z), color=P["iron_dark"]))
    return p


def crate(size=0.7):
    s = size
    p = [lpm.box("crate", (s, s, s), at=(0, 0, 0), color=P["wood_light"])]
    for x in (-1, 1):
        for y in (-1, 1):
            p.append(lpm.box(f"edge{x}{y}", (0.08, 0.08, s + 0.01), at=(x * (s / 2 - 0.03), y * (s / 2 - 0.03), -0.005), color=P["wood_dark"]))
    p.append(lpm.box("lidplank", (s + 0.02, 0.10, 0.03), at=(0, 0, s), color=P["wood_dark"]))
    return p


def sack():
    return [lpm.prism("sack", 7, 0.28, 0.42, at=(0, 0, 0), color=P["cloth_cream"], radius_top=0.20),
            lpm.prism("sack_neck", 7, 0.11, 0.14, at=(0, 0, 0.42), color=P["cloth_cream"], radius_top=0.14),
            lpm.prism("sack_tie", 7, 0.12, 0.04, at=(0, 0, 0.44), color=P["leather"])]


def banner():
    return [lpm.box("pole", (1.0, 0.06, 0.06), at=(0, 0, 1.6), color=P["wood_dark"]),
            lpm.box("cloth", (0.8, 0.03, 1.5), at=(0, 0, 0.1), color=P["cloth_red"], taper=(0.85, 1.0)),
            lpm.box("emblem", (0.30, 0.02, 0.30), at=(0, -0.02, 0.85), color=P["bone"], taper=(0.7, 1.0)),
            lpm.box("emblem_eye", (0.18, 0.02, 0.05), at=(0, -0.035, 1.0), color=P["black"])]


def coins():
    p = []
    for i in range(9):
        p.append(lpm.prism(f"coin{i}", 6, 0.06, 0.02, at=(rng.uniform(-0.25, 0.25), rng.uniform(-0.12, 0.12), rng.uniform(0, 0.05)), color=P["gold"]))
    return p


# --------------------------------------------------------------------------- loot (um item por raridade)

def item(kind):
    if kind == "dagger":
        return [lpm.box("d_grip", (0.04, 0.04, 0.12), at=(0, 0, 0), color=P["leather"]),
                lpm.box("d_guard", (0.14, 0.04, 0.03), at=(0, 0, 0.12), color=P["iron_dark"]),
                lpm.box("d_blade", (0.06, 0.02, 0.30), at=(0, 0, 0.15), color=P["iron"], taper=(0.3, 1.0))]
    if kind == "axe":
        return [lpm.box("a_handle", (0.05, 0.05, 0.70), at=(0, 0, 0), color=P["wood"]),
                lpm.box("a_head", (0.28, 0.04, 0.20), at=(0.10, 0, 0.50), color=P["iron"], taper=(1.0, 1.0)),
                lpm.box("a_edge", (0.04, 0.045, 0.26), at=(0.25, 0, 0.47), color=P["iron_dark"])]
    if kind == "staff":
        return [lpm.prism("st_pole", 6, 0.03, 0.90, at=(0, 0, 0), color=P["wood_dark"]),
                lpm.prism("st_claw", 6, 0.05, 0.10, at=(0, 0, 0.88), color=P["gold"], radius_top=0.08),
                lpm.prism("st_gem", 6, 0.07, 0.16, at=(0, 0, 0.96), color=P["glass"], radius_top=0.0)]
    if kind == "tome":
        return [lpm.box("t_cover", (0.36, 0.08, 0.44), at=(0, 0, 0), color=P["wood_dark"]),
                lpm.box("t_pages", (0.32, 0.085, 0.40), at=(0.01, 0, 0.02), color=P["cloth_cream"]),
                lpm.box("t_skull", (0.14, 0.02, 0.14), at=(0, -0.05, 0.15), color=P["bone"], taper=(0.8, 1.0)),
                lpm.box("t_eyes", (0.09, 0.02, 0.03), at=(0, -0.062, 0.23), color=P["black"])]
    if kind == "crown":
        p = [lpm.prism("c_band", 8, 0.17, 0.08, at=(0, 0, 0), color=P["gold"], rotate=22.5)]
        for i in range(4):
            a = math.radians(45 + 90 * i)
            p.append(lpm.prism(f"c_spike{i}", 4, 0.05, 0.12, at=(0.15 * math.cos(a), 0.15 * math.sin(a), 0.08), color=P["gold"], radius_top=0.0))
        p.append(lpm.box("c_gem", (0.06, 0.02, 0.05), at=(0, -0.17, 0.02), color=P["cloth_red"]))
        return p
    if kind == "seasonal_sword":
        return [lpm.box("ss_grip", (0.05, 0.05, 0.16), at=(0, 0, 0), color=P["cloth_red"]),
                lpm.box("ss_guard", (0.26, 0.06, 0.05), at=(0, 0, 0.16), color=P["gold"], taper=(0.7, 1.0)),
                lpm.box("ss_blade", (0.09, 0.03, 0.72), at=(0, 0, 0.21), color=P["iron"], taper=(0.3, 1.0)),
                lpm.box("ss_pommel", (0.07, 0.07, 0.06), at=(0, 0, -0.05), color=P["cloth_red"])]
    raise ValueError(kind)


LOOT = [("dagger", "rar_common"), ("axe", "rar_uncommon"), ("staff", "rar_rare"),
        ("tome", "rar_epic"), ("crown", "rar_legendary"), ("seasonal_sword", "rar_seasonal")]


def vfx_material(name, hexcol, alpha, strength):
    lin = [lpm._srgb_to_linear(v) for v in lpm._hex(hexcol)]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*lin, 1)
    b.inputs["Emission Color"].default_value = (*lin, 1)
    b.inputs["Emission Strength"].default_value = strength
    b.inputs["Alpha"].default_value = alpha
    for attr, val in (("surface_render_method", "BLENDED"), ("blend_method", "BLEND")):
        try:
            setattr(m, attr, val)
        except (AttributeError, TypeError):
            pass
    m.use_backface_culling = False
    return m


def loot_drop(kind, rarity, loc, rot=0.0, beam=True):
    hexcol = dict((e[0], e[1]) for e in dtb_palette.ENTRIES)[rarity]
    parts = item(kind)
    for o in parts:
        lpm.scale(o, 1.5, 1.5, 1.5)   # loot é maior que o real: tem que ser lido a 24 m
    ob = build(f"SM_Loot_{kind}", parts, outline=0.012)
    # o item fica deitado no chão, levemente inclinado, como drop
    if kind in ("crown",):
        ob.rotation_euler = (0, 0, math.radians(rot))
        ob.location = (loc[0], loc[1], 0.05)
    elif kind == "tome":
        ob.rotation_euler = (math.radians(-80), 0, math.radians(rot))
        ob.location = (loc[0], loc[1] + 0.2, 0.08)
    else:
        ob.rotation_euler = (math.radians(-88), 0, math.radians(rot))
        ob.location = (loc[0], loc[1] + 0.3, 0.07)
    m = vfx_material(f"VFX_{rarity}", hexcol, 0.5, 2.0)
    ring = lpm.prism(f"ring_{rarity}", 12, 0.42, 0.012, at=(0, 0, 0), color=0)
    ring.data.materials.append(vfx_material(f"VFX_{rarity}_ring", hexcol, 0.35, 1.2))
    ring.location = (loc[0], loc[1], 0.005)
    if beam:
        bm = lpm.prism(f"beam_{rarity}", 8, 0.06, 1.5 if rarity != "rar_common" else 0.6, at=(0, 0, 0), color=0, radius_top=0.0, cap=False)
        bm.data.materials.append(m)
        bm.location = (loc[0], loc[1], 0.0)
    return ob


# --------------------------------------------------------------------------- sala

def room():
    parts = []
    for ix in range(-4, 4):
        for iy in range(-4, 3):
            x, y = ix * 2 + 1, iy * 2 + 1
            col = P["floor"] if (ix + iy) % 2 else P["stone"]
            if rng.random() < 0.12:
                col = P["stone_dark"]
            h = 0.10 + rng.uniform(-0.02, 0.02)
            parts.append(lpm.box(f"tile{ix}{iy}", (1.94, 1.94, h), at=(x, y, -0.1), color=col, taper=(0.98, 0.98)))
    parts.append(lpm.box("grout", (16.4, 14.4, 0.06), at=(0, -1, -0.12), color=P["stone_dark"]))
    floor = build("SM_Dungeon_Floor", parts, ground=False)

    w = []
    # parede do fundo (norte) com porta no meio
    for i, x in enumerate(range(-8, 8, 2)):
        if x in (-2, 0):
            continue
        h = 3.0 + rng.uniform(-0.05, 0.05)
        w.append(lpm.box(f"wall_n{i}", (2.0, 0.8, h), at=(x + 1, 5.4, 0), color=P["stone"]))
        w.append(lpm.box(f"trim_n{i}", (2.04, 0.9, 0.25), at=(x + 1, 5.4, h), color=P["stone_light"], taper=(0.95, 0.9)))
        for k in range(3):   # blocos salientes dão textura sem textura
            bx = x + rng.uniform(0.3, 1.7)
            bz = rng.uniform(0.3, 2.4)
            w.append(lpm.box(f"brick_n{i}{k}", (rng.uniform(0.4, 0.7), 0.06, 0.28), at=(bx, 4.98, bz), color=P["stone_light"] if k % 2 else P["stone_dark"]))
    w.append(lpm.box("door_arch", (4.0, 0.9, 0.9), at=(0, 5.4, 2.6), color=P["stone_light"]))
    w.append(lpm.box("door_void", (3.4, 0.4, 2.62), at=(0, 5.6, 0), color=P["black"]))
    for x in (-1.25, -0.42, 0.42, 1.25):
        w.append(lpm.box(f"plank{x}", (0.80, 0.12, 2.4), at=(x, 5.15, 0), color=P["wood"] if x < 0 else P["wood_dark"]))
    for z in (0.5, 1.8):
        w.append(lpm.box(f"door_band{z}", (3.4, 0.14, 0.12), at=(0, 5.12, z), color=P["iron_dark"]))
    w.append(lpm.box("door_ring", (0.18, 0.06, 0.18), at=(0.6, 5.05, 1.1), color=P["iron"]))
    for x in (-2.15, 2.15, -6.1, 6.1):   # pilares
        w.append(lpm.box(f"pillar{x}", (0.7, 0.6, 3.3), at=(x, 4.95, 0), color=P["stone_dark"]))
        w.append(lpm.box(f"pillar_cap{x}", (0.9, 0.75, 0.25), at=(x, 4.95, 3.3), color=P["stone_light"]))
    # paredes laterais (mais baixas, para não esconder o jogo)
    for s in (-1, 1):
        for j, y in enumerate(range(-7, 5, 2)):
            h = 2.2 + rng.uniform(-0.05, 0.05)
            w.append(lpm.box(f"wall_s{s}{j}", (0.8, 2.0, h), at=(s * 8.4, y + 1, 0), color=P["stone"]))
            w.append(lpm.box(f"trim_s{s}{j}", (0.9, 2.04, 0.22), at=(s * 8.4, y + 1, h), color=P["stone_light"], taper=(0.9, 0.95)))
    for s in (-1, 1):   # cantos
        w.append(lpm.box(f"corner{s}", (1.0, 1.0, 3.3), at=(s * 8.3, 5.3, 0), color=P["stone_dark"]))
    walls = build("SM_Dungeon_Walls", w, ground=False)
    walls.location = (0, 0, 0)

    moss = []
    for i, (x, y, sx, sy) in enumerate([(-7.2, 4.3, 1.4, 0.9), (6.8, -2.0, 0.9, 1.6), (-3.5, 4.4, 1.0, 0.6), (5.0, 4.3, 1.6, 0.7)]):
        moss.append(lpm.box(f"moss{i}", (sx, sy, 0.03), at=(x, y, 0), color=P["moss"], taper=(0.8, 0.8)))
    build("SM_Dungeon_Moss", moss, ground=False)
    return floor, walls


# --------------------------------------------------------------------------- montagem da cena do jogo

room()
TORCHES = [(-4.0, 4.95, 1.9), (4.0, 4.95, 1.9)]
for i, (x, y, z) in enumerate(TORCHES):
    t = build(f"SM_Torch_Wall{i}", torch(), ground=False)
    t.location = (x, y - 0.22, z)
for i, (y) in enumerate((-2.0,)):
    t = build("SM_Torch_Wall_side", torch(), ground=False)
    t.location = (-7.78, y, 1.5)
    t.rotation_euler = (0, 0, math.radians(90))
    TORCHES.append((-7.78 + 0.22, y, 1.5))

build("SM_Banner_A", banner(), loc=(-6.1, 4.62, 0.9), ground=False)
build("SM_Banner_B", banner(), loc=(6.1, 4.62, 0.9), ground=False)
build("SM_Barrel_A", barrel(), loc=(-6.9, 3.8, 0))
build("SM_Barrel_B", barrel(), loc=(-6.2, 4.1, 0))
build("SM_Crate_A", crate(), loc=(7.0, 3.6, 0), rot=12)
build("SM_Crate_B", crate(0.5), loc=(7.1, 3.6, 0.7), rot=-20, count=False)
build("SM_Crate_C", crate(), loc=(6.9, 1.2, 0), rot=-8, count=False)
build("SM_Sack_A", sack(), loc=(-6.9, 2.6, 0))
build("SM_BonePile_A", bone_pile(), loc=(-3.2, 2.6, 0), rot=30)
build("SM_BonePile_B", bone_pile(), loc=(5.2, -4.4, 0), rot=-60, count=False)

HERO = build("SK_Hero_Adventurer", hero(), loc=(-1.4, -0.6, 0), rot=60, budget=4000, outline=0.02)
SKEL = build("SK_Skeleton_Warrior", skeleton(), loc=(1.5, 1.1, 0), rot=-120, budget=2500, outline=0.02)
SKEL2 = build("SK_Skeleton_Warrior2", skeleton(), loc=(3.8, -0.8, 0), rot=-75, outline=0.02, count=False)

# baú real (o mesmo FBX do jogo)
with bpy.data.libraries.load(CHEST_BLEND, link=False) as (src, dst):
    dst.objects = [n for n in src.objects if n.startswith("SM_Chest_Loot")]
CHESTS = []
for ob in dst.objects:
    if ob is None:
        continue
    bpy.context.scene.collection.objects.link(ob)
    if ob.parent is None:
        CHESTS.append(ob)
chest = CHESTS[0]
lid = next(o for o in dst.objects if o and o.parent is chest)
chest.location = (3.0, 2.9, 0)
chest.rotation_euler = (0, 0, math.radians(-25))
lid.rotation_euler = (math.radians(-110), 0, 0)
TRIS["SM_Chest_Loot"] = lpm.tri_count(chest) + lpm.tri_count(lid)
OUTLINED += [(chest, 0.012), (lid, 0.012)]
cn = build("SM_Coins", coins(), ground=False)
cn.location = (3.0, 2.9, 0.40)
cn.rotation_euler = (0, 0, math.radians(-25))

DROPS = [(-4.6, -2.6, 20), (-2.9, -3.4, -40), (-0.4, -3.0, 70), (1.7, -3.5, -15), (4.0, -2.8, 35), (5.6, -1.2, -50)]
for (kind, rar), (x, y, r) in zip(LOOT, DROPS):
    loot_drop(kind, rar, (x, y), r)

# --------------------------------------------------------------------------- vitrine (lado a lado, com escala)
SX = 60.0
vit = []
for ix in range(-4, 5):
    for iy in range(-2, 2):
        vit.append(lpm.box(f"vtile{ix}{iy}", (0.98, 0.98, 0.05), at=(SX + ix, iy + 0.5, -0.05), color=P["floor"] if (ix + iy) % 2 else P["stone"]))
build("Showcase_Floor", vit, ground=False, count=False)
build("Show_Hero", hero(), loc=(SX - 3.2, 0, 0), budget=None, outline=0.02, count=False)
build("Show_Skeleton", skeleton(), loc=(SX - 1.8, 0, 0), outline=0.02, count=False)
c2 = chest.copy(); c2.data = chest.data; bpy.context.scene.collection.objects.link(c2)
l2 = lid.copy(); bpy.context.scene.collection.objects.link(l2); l2.parent = c2
c2.location = (SX - 0.4, 0, 0); c2.rotation_euler = (0, 0, 0); l2.rotation_euler = (0, 0, 0)
OUTLINED += [(c2, 0.012), (l2, 0.012)]
build("Show_Barrel", barrel(), loc=(SX + 0.8, 0.1, 0), count=False)
for i, (kind, rar) in enumerate(LOOT):
    x = SX + 1.8 + i * 0.55
    loot_drop(kind, rar, (x, -0.9), 0, beam=True)

# --------------------------------------------------------------------------- contorno (casca invertida)
OUT_MAT = bpy.data.materials.new("M_Outline")
OUT_MAT.use_nodes = True
_b = next(n for n in OUT_MAT.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
_b.inputs["Base Color"].default_value = (0.012, 0.010, 0.014, 1)
_b.inputs["Roughness"].default_value = 1.0
OUT_MAT.use_backface_culling = True
if hasattr(OUT_MAT, "use_backface_culling_shadow"):   # a casca não projeta sombra (igual ao passe de contorno no Unity)
    OUT_MAT.use_backface_culling_shadow = True
for ob, th in OUTLINED:
    if ob.type != "MESH":
        continue
    if ob.data.users > 1:
        ob.data = ob.data.copy()
    n = len(ob.data.materials)
    ob.data.materials.append(OUT_MAT)
    md = ob.modifiers.new("Outline", "SOLIDIFY")
    md.thickness = th
    md.offset = 1.0
    md.use_flip_normals = True
    md.use_rim = False
    md.material_offset = n

# --------------------------------------------------------------------------- luz
scene = bpy.context.scene
world = bpy.data.worlds.new("W_Dungeon")
scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs["Color"].default_value = (0.10, 0.11, 0.17, 1)
bg.inputs["Strength"].default_value = 2.2


def light(name, kind, loc, energy, color, size=0.1, rot=None):
    ld = bpy.data.lights.new(name, kind)
    ld.energy = energy
    ld.color = color
    if kind == "SUN":
        ld.angle = math.radians(size)
    else:
        ld.shadow_soft_size = size
    lo = bpy.data.objects.new(name, ld)
    lo.location = loc
    if rot:
        lo.rotation_euler = [math.radians(a) for a in rot]
    scene.collection.objects.link(lo)
    return lo


light("Key_Moon", "SUN", (0, 0, 20), 2.6, (0.78, 0.84, 1.0), size=6, rot=(38, 0, -30))
for i, (x, y, z) in enumerate(TORCHES):
    light(f"Torch_L{i}", "POINT", (x, y - 0.35 if y > 0 else y, z + 0.45), 260, (1.0, 0.55, 0.22), size=0.25)
light("Chest_Glow", "POINT", (3.0, 2.9, 0.75), 35, (1.0, 0.78, 0.35), size=0.2)
# luz própria do jogador: segue o personagem, deixa o herói sempre legível e tira o clima sinistro
light("Player_Light", "POINT", (-1.4, -1.2, 2.6), 220, (1.0, 0.88, 0.70), size=0.6)
light("Show_Key", "SUN", (SX, -5, 10), 0.0, (1, 1, 1))  # só para a vitrine (ligada no render dela)
for kind, rar in LOOT:   # brilho de raridade no chão
    pass

# --------------------------------------------------------------------------- render
try:
    scene.render.engine = "BLENDER_EEVEE"
except TypeError as e:
    print("engine enum:", e)
    scene.render.engine = "BLENDER_EEVEE_NEXT"
scene.eevee.taa_render_samples = 16 if FAST else 64
for attr, val in (("use_shadows", True), ("use_raytracing", False)):
    if hasattr(scene.eevee, attr):
        setattr(scene.eevee, attr, val)
vs = scene.view_settings
try:
    vs.view_transform = "Standard"
    looks = [i.identifier for i in bpy.types.ColorManagedViewSettings.bl_rna.properties["look"].enum_items]
    for want in ("AgX - Punchy", "Punchy"):
        if want in looks:
            vs.look = want
            break
except TypeError:
    pass
vs.exposure = 0.0
scene.render.resolution_x = 1920
scene.render.resolution_y = 1080
scene.render.resolution_percentage = 50 if FAST else 100
scene.render.image_settings.file_format = "PNG"


def camera(name, target, pitch, yaw, dist, fov):
    cd = bpy.data.cameras.new(name)
    cd.sensor_fit = "VERTICAL"
    cd.angle_y = math.radians(fov)
    cd.clip_end = 200
    co = bpy.data.objects.new(name, cd)
    t = Vector(target)
    p, y = math.radians(pitch), math.radians(yaw)
    off = Vector((-math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))) * dist
    co.location = t + off
    co.rotation_euler = (math.radians(90 - pitch), 0, y)
    scene.collection.objects.link(co)
    return co


cams = {
    "concept-jogo": camera("CAM_Game", (0.5, 0.0, 0.0), 48.75, 0, 24, 33.5),
    "concept-perto": camera("CAM_Close", (0.4, -0.4, 0.6), 48.75, 0, 10.5, 33.5),
    "concept-vitrine": camera("CAM_Show", (SX + 0.4, -0.2, 0.7), 22, 0, 9.5, 33.5),
}
show_key = bpy.data.objects["Show_Key"]
os.makedirs(OUT, exist_ok=True)
for fname, cam in cams.items():
    scene.camera = cam
    show_key.data.energy = 2.2 if fname == "concept-vitrine" else 0.0
    scene.render.filepath = os.path.join(OUT, fname + ".png")
    bpy.ops.render.render(write_still=True)
    print("[concept] wrote", scene.render.filepath)

print("[concept] triangulos por asset:")
for k, v in sorted(TRIS.items()):
    print(f"  {k}: {v}")
lpm.save(os.path.join(ROOT, "_work", "concept", "concept_scene.blend"))

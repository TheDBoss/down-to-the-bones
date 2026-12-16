"""Kit de cenário próprio da masmorra (SM_DK_*): paredes, ruínas, pilares, enchimento.

Low poly, flat shading, paleta mestre (dtb_palette.py): todas as peças usam a mesma textura
T_DTB_Palette (128 x 64), então no Unity os props desenham em lote com um material.
As peças de pedra recebem no Unity o material M_H_Stone (textura pelo mundo, estilo H); a cor da
paleta delas só vale aqui no Blender.

Grade das salas: célula de 4 m, parede de 4 m de altura no meio da borda, colisor de 1 m de espessura.
Toda peça tem pivô no centro da base. Parede corre em X, espessura em Y. Orçamento: 500 tris por peça.

Rodar (BLENDER_EXE definido):
  python .claude/skills/blender-lpm-skill/scripts/bl.py --script Tools/Blender/dungeon_kit.py -- --out Assets/_Project/Art/Models/Dungeon --render Docs/img/sala-final/kit.png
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
import bmesh  # noqa: E402
from mathutils import Vector  # noqa: E402
import lpm  # noqa: E402
import dtb_palette  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.join(ROOT, argv[argv.index("--out") + 1] if "--out" in argv else "_work/dungeon_kit")
RENDER = argv[argv.index("--render") + 1] if "--render" in argv else None
BUDGET = 500

lpm.reset()
P = lpm.Palette(dtb_palette.ENTRIES)
S, SD, SL, FL = P["stone"], P["stone_dark"], P["stone_light"], P["floor"]


def rnd(seed):
    return random.Random(seed)


def quad(name, verts, color):
    """Plano de um lado só (teia)."""
    bm = bmesh.new()
    vs = [bm.verts.new(Vector(v)) for v in verts]
    bm.faces.new(vs)
    bm.faces.new(list(reversed([bm.verts.new(Vector(v)) for v in verts])))  # verso
    return lpm._object(name, bm, color)


def chunk(name, size, at, r, color, tilt=18):
    """Bloco de pedra com topo afinado e um tombo aleatório."""
    b = lpm.box(name, size, at=(0, 0, 0), color=color, taper=(r.uniform(0.7, 0.95), r.uniform(0.7, 0.95)))
    lpm.rotate(b, r.uniform(-tilt, tilt), "X")
    lpm.rotate(b, r.uniform(-tilt, tilt), "Y")
    lpm.rotate(b, r.uniform(0, 360), "Z")
    return lpm.move(b, *at)


# ---------------------------------------------------------------- arquitetura

def wall(seed, length=4.0, height=4.0, depth=0.9, broken=False, bricks=8):
    """Parede reta: núcleo, base saliente, topo irregular em blocos e pedras saltando das duas faces."""
    r = rnd(seed)
    parts = [lpm.box("core", (length, depth * 0.88, height - 0.55), color=S)]
    parts.append(lpm.box("plinth", (length, depth + 0.16, 0.32), color=SD, taper=(1.0, 0.85)))
    x = -length / 2
    while x < length / 2 - 0.05:                                        # topo em blocos de alturas diferentes
        w = min(r.uniform(0.55, 0.95), length / 2 - x)
        top = r.uniform(0.15, 0.75)
        if broken and x > 0.2:
            top -= r.uniform(0.6, 1.3)                                    # ponta ruída
        parts.append(lpm.box("top", (w - 0.03, depth * r.uniform(0.82, 0.95), 0.55 + top),
                             at=(x + w / 2, r.uniform(-0.04, 0.04), height - 0.55 - 0.01), color=r.choice((S, SL, S)),
                             taper=(r.uniform(0.85, 1.0), 0.9)))
        x += w
    for side in (-1, 1):                                                 # pedras salientes nas duas faces
        for i in range(bricks):
            w, h = r.uniform(0.45, 0.9), r.uniform(0.26, 0.45)
            px = r.uniform(-length / 2 + w / 2 + 0.05, length / 2 - w / 2 - 0.05)
            pz = r.uniform(0.4, height - 1.1)
            b = lpm.box("brick", (w, 0.09, h), at=(px, side * (depth * 0.44 + 0.03), pz), color=r.choice((SL, S, SD)))
            parts.append(b)
    if broken:
        for i in range(4):
            parts.append(chunk("fallen", (r.uniform(0.3, 0.5), r.uniform(0.25, 0.4), r.uniform(0.2, 0.3)),
                               (r.uniform(0.3, 1.8), r.choice((-1, 1)) * r.uniform(0.55, 0.85), 0), r, r.choice((S, SL))))
    return parts


def ruin_low(seed, length=4.0, gap=0.0):
    """Mureta ruída (lados virados para a câmera): blocos de 0,5 a 1,3 m e entulho na base. gap = vão de porta no meio."""
    r = rnd(seed)
    parts = []
    x = -length / 2
    while x < length / 2 - 0.05:
        w = min(r.uniform(0.5, 0.9), length / 2 - x)
        cx = x + w / 2
        if abs(cx) > gap / 2 + 0.05 or gap == 0:
            if gap and abs(cx) - w / 2 < gap / 2:                         # recorta o bloco na borda do vão
                w = abs(cx) + w / 2 - gap / 2
                cx = math.copysign(gap / 2 + w / 2, cx)
            h = r.uniform(0.5, 1.3)
            parts.append(lpm.box("blk", (w - 0.03, r.uniform(0.75, 0.9), h), at=(cx, r.uniform(-0.05, 0.05), 0),
                                 color=r.choice((S, SL, SD)), taper=(r.uniform(0.8, 1.0), 0.88)))
            if r.random() < 0.6:                                           # bloco solto por cima
                parts.append(chunk("cap", (w * 0.6, 0.5, 0.25), (cx + r.uniform(-0.1, 0.1), 0, h - 0.05), r, SL, tilt=10))
        x += w
    for i in range(6):
        px = r.uniform(-length / 2 + 0.3, length / 2 - 0.3)
        if gap and abs(px) < gap / 2 + 0.3:
            continue
        parts.append(chunk("rub", (r.uniform(0.2, 0.4), r.uniform(0.2, 0.35), r.uniform(0.15, 0.25)),
                           (px, r.choice((-1, 1)) * r.uniform(0.5, 0.7), 0), r, r.choice((S, SD))))
    return parts


def doorway(seed):
    """Moldura de porta: duas meias paredes de 1 m, ombreiras e arco de aduelas sobre o vão de 2 m."""
    r = rnd(seed)
    parts = []
    for sx in (-1, 1):
        seg = wall(seed + sx, length=1.0, height=4.0, bricks=2)
        for p in seg:
            lpm.move(p, sx * 1.5)
        parts += seg
        parts.append(lpm.box("jamb", (0.4, 1.12, 2.7), at=(sx * 1.2, 0, 0), color=SL, taper=(0.92, 0.95)))
    n = 7
    for i in range(n):                                                   # arco: aduelas em meio círculo
        a = math.pi * (i + 0.5) / n
        cx, cz = -math.cos(a) * 1.15, 2.6 + math.sin(a) * 0.75
        b = lpm.box("voussoir", (0.42, 1.08, 0.42), at=(0, 0, -0.21), color=SL if i != n // 2 else S)
        lpm.rotate(b, math.degrees(a) - 90, "Y")
        parts.append(lpm.move(b, cx, 0, cz))
    parts.append(lpm.box("spandrel", (2.4, 0.85, 0.7), at=(0, 0, 3.3), color=S, taper=(0.96, 1)))
    return parts


def corner():
    r = rnd(7)
    parts = [lpm.box("corner", (1.4, 1.4, 3.6), color=S, taper=(0.95, 0.95)),
             lpm.box("cbase", (1.6, 1.6, 0.4), color=SD, taper=(0.92, 0.92))]
    for i in range(4):
        parts.append(lpm.box("ctop", (0.7, 0.7, r.uniform(0.4, 0.9)), at=((i % 2 - 0.5) * 0.7, (i // 2 - 0.5) * 0.7, 3.58),
                             color=r.choice((S, SL)), taper=(0.9, 0.9)))
    for i in range(6):
        sx, sy = r.choice(((1, 0), (-1, 0), (0, 1), (0, -1)))
        parts.append(lpm.box("cbrick", (0.5 if sx == 0 else 0.08, 0.5 if sy == 0 else 0.08, 0.35),
                             at=(sx * 0.72 + (0 if sx else r.uniform(-0.4, 0.4)), sy * 0.72 + (0 if sy else r.uniform(-0.4, 0.4)), r.uniform(0.5, 3.0)),
                             color=SL))
    return parts


def pillar():
    """Pilar grosso: base em dois degraus, fuste de 8 lados com anéis, capitel e topo lascado."""
    parts = [lpm.box("base", (1.5, 1.5, 0.3), color=SD, taper=(0.9, 0.9)),
             lpm.box("base2", (1.25, 1.25, 0.25), at=(0, 0, 0.3), color=S, taper=(0.92, 0.92)),
             lpm.prism("shaft", 8, 0.56, 3.0, at=(0, 0, 0.55), color=S, radius_top=0.5, rotate=22.5)]
    for z in (1.4, 2.5):
        parts.append(lpm.prism("ring", 8, 0.6, 0.16, at=(0, 0, z), color=SL, rotate=22.5))
    parts.append(lpm.box("cap", (1.25, 1.25, 0.3), at=(0, 0, 3.55), color=SL, taper=(1.08, 1.08)))
    parts.append(lpm.box("abacus", (1.1, 1.1, 0.25), at=(0.05, -0.05, 3.85), color=S, taper=(0.85, 0.9)))
    return parts


def rubble(seed=11):
    r = rnd(seed)
    parts = [chunk("mound", (1.2, 0.9, 0.3), (0, 0, 0), r, SD, tilt=3)]
    for i in range(13):
        a, d = r.uniform(0, 6.28), r.uniform(0, 0.75)
        s = r.uniform(0.18, 0.42)
        parts.append(chunk("rock", (s, s * r.uniform(0.7, 1.2), s * r.uniform(0.5, 0.9)),
                           (math.cos(a) * d, math.sin(a) * d * 0.75, max(0, 0.25 - d * 0.3)), r, r.choice((S, SL, SD))))
    return parts


def fallen_blocks(seed=12):
    """Cobertura: dois blocos grandes caídos e um encostado, cabe no colisor de 2 x 2 m."""
    r = rnd(seed)
    parts = [lpm.box("b1", (1.5, 0.9, 0.8), at=(-0.15, -0.35, 0), color=S, taper=(0.92, 0.9)),
             lpm.box("b2", (1.1, 0.85, 0.75), at=(0.25, 0.45, 0), color=SL, taper=(0.9, 0.9))]
    lpm.rotate(parts[0], 12, "Z"); lpm.rotate(parts[1], -25, "Z")
    b3 = lpm.box("b3", (1.0, 0.7, 0.6), at=(0, 0, 0), color=S, taper=(0.9, 0.85))
    lpm.rotate(b3, -28, "X"); lpm.rotate(b3, 40, "Z"); lpm.move(b3, 0.05, 0.05, 0.75)
    parts.append(b3)
    for i in range(6):
        parts.append(chunk("chip", (r.uniform(0.15, 0.3),) * 2 + (0.15,), (r.uniform(-1, 1), r.uniform(-1, 1), 0), r, r.choice((S, SD))))
    return parts


def steps():
    """Desnível: plataforma de 4 x 1,6 m e 0,2 m com degrau na frente (-Y) e borda rachada."""
    r = rnd(13)
    parts = []
    x = -2.0
    while x < 1.95:                                                       # lajes da plataforma
        w = min(r.uniform(0.7, 1.1), 2.0 - x)
        parts.append(lpm.box("slab", (w - 0.04, 1.2, 0.2 + r.uniform(-0.02, 0.02)), at=(x + w / 2, 0.2, 0), color=r.choice((FL, S))))
        x += w
    x = -1.6
    while x < 1.55:                                                       # degrau
        w = min(r.uniform(0.6, 0.9), 1.6 - x)
        parts.append(lpm.box("step", (w - 0.04, 0.4, 0.1), at=(x + w / 2, -0.6, 0), color=r.choice((SL, S))))
        x += w
    for i in range(4):                                                    # lascas na quina
        parts.append(chunk("chip", (0.25, 0.2, 0.08), (r.uniform(-1.9, 1.9), -0.4 + r.uniform(-0.05, 0.05), 0.1), r, SD, tilt=12))
    return parts


def floor_border(seed=14):
    """Borda de chão rachada (ao pé das paredes): lajes tortas de 4 x 0,7 m, 6 cm de altura."""
    r = rnd(seed)
    parts = []
    x = -2.0
    while x < 1.95:
        w = min(r.uniform(0.5, 0.9), 2.0 - x)
        b = lpm.box("slab", (w - 0.06, r.uniform(0.55, 0.7), 0.06), at=(x + w / 2, r.uniform(-0.05, 0.05), 0), color=r.choice((FL, SD, S)),
                    taper=(0.95, 0.95))
        lpm.rotate(b, r.uniform(-4, 4), "Z")
        parts.append(b)
        x += w
    return parts


# ---------------------------------------------------------------- enchimento

def skull(name, at, r, yaw=None):
    parts = [lpm.box(name, (0.2, 0.24, 0.17), color=P["bone"], taper=(0.85, 0.8)),
             lpm.box(name + "j", (0.13, 0.08, 0.06), at=(0, -0.09, 0), color=P["bone_shadow"])]
    for ex in (-0.045, 0.045):
        parts.append(lpm.box(name + "e", (0.05, 0.02, 0.045), at=(ex, -0.12, 0.075), color=P["black"]))
    yaw = r.uniform(0, 360) if yaw is None else yaw
    for p in parts:
        lpm.rotate(p, r.uniform(-15, 15), "X"); lpm.rotate(p, yaw, "Z"); lpm.move(p, *at)
    return parts


def bones_pile(seed=21):
    r = rnd(seed)
    parts = []
    for i in range(3):
        parts += skull("skull", (r.uniform(-0.4, 0.4), r.uniform(-0.3, 0.3), r.uniform(0, 0.12)), r, yaw=r.uniform(120, 240))
    for i in range(14):
        b = lpm.box("bone", (r.uniform(0.35, 0.6), 0.06, 0.06), color=r.choice((P["bone"], P["bone_shadow"])))
        lpm.rotate(b, r.uniform(-25, 25), "Y"); lpm.rotate(b, r.uniform(0, 180), "Z")
        d, a = r.uniform(0, 0.6), r.uniform(0, 6.28)
        parts.append(lpm.move(b, math.cos(a) * d, math.sin(a) * d, r.uniform(0, 0.15)))
    return parts


def chains(seed=22):
    """Argola de ferro na parede com duas correntes penduradas (face -Y, para dentro da sala)."""
    r = rnd(seed)
    parts = [lpm.box("plate", (0.9, 0.06, 0.18), at=(0, 0, 1.6), color=P["iron_dark"])]
    for cx, n in ((-0.3, 7), (0.3, 5)):
        for i in range(n):
            link = lpm.box("link", (0.03, 0.03, 0.16) if i % 2 else (0.1, 0.03, 0.16), at=(cx, -0.05, 1.6 - 0.14 * (i + 1)),
                           color=P["iron"] if i % 2 else P["iron_dark"])
            parts.append(link)
        parts.append(lpm.box("shackle", (0.16, 0.05, 0.1), at=(cx, -0.05, 1.6 - 0.14 * (n + 1) - 0.02), color=P["rust"]))
    return parts


def candles(seed=23):
    r = rnd(seed)
    parts = [lpm.prism("wax", 7, 0.32, 0.025, color=P["cloth_cream"], rotate=10)]
    for i in range(4):
        a, d = r.uniform(0, 6.28), r.uniform(0.05, 0.24)
        h = r.uniform(0.12, 0.32)
        x, y = math.cos(a) * d, math.sin(a) * d
        parts.append(lpm.prism("candle", 5, 0.035, h, at=(x, y, 0), color=P["cloth_cream"]))
        parts.append(lpm.prism("flame", 4, 0.025, 0.07, at=(x, y, h), color=P["flame_core"], radius_top=0.002))
    return parts


def brazier():
    parts = [lpm.prism("bowl", 8, 0.28, 0.24, at=(0, 0, 0.6), color=P["iron_dark"], radius_top=0.42, rotate=22.5),
             lpm.prism("coal", 8, 0.36, 0.05, at=(0, 0, 0.78), color=P["rust"], rotate=22.5)]
    for i in range(3):
        leg = lpm.box("leg", (0.06, 0.06, 0.66), color=P["iron_dark"])
        lpm.rotate(leg, 10, "Y"); lpm.move(leg, 0.25, 0, 0); lpm.rotate(leg, 120 * i, "Z")
        parts.append(leg)
    parts.append(lpm.prism("fire", 5, 0.26, 0.45, at=(0, 0, 0.8), color=P["flame"], radius_top=0.02))
    parts.append(lpm.prism("fire2", 4, 0.14, 0.32, at=(0.05, 0.03, 0.82), color=P["flame_core"], radius_top=0.01))
    return parts


def web():
    """Teia de canto (planos finos), para o canto entre duas paredes."""
    parts = []
    ox, oy, oz = 0, 0, 3.2
    for i in range(6):                                                    # fios radiais
        a = math.radians(-10 - 70 * i / 5)
        x1, z1 = math.cos(a) * 1.2, oz + math.sin(a) * 1.2
        parts.append(quad("ray", [(ox, oy, oz), (x1, oy, z1), (x1, oy - 0.02, z1 + 0.02), (ox, oy - 0.02, oz + 0.02)], P["bone_shadow"]))
    for rr in (0.4, 0.75, 1.05):                                           # anéis
        for i in range(5):
            a0, a1 = math.radians(-10 - 70 * i / 5), math.radians(-10 - 70 * (i + 1) / 5)
            p0 = (math.cos(a0) * rr, oy, oz + math.sin(a0) * rr)
            p1 = (math.cos(a1) * rr * 0.92, oy, oz + math.sin(a1) * rr * 0.92)
            parts.append(quad("ring", [p0, p1, (p1[0], p1[1], p1[2] + 0.025), (p0[0], p0[1], p0[2] + 0.025)], P["bone_shadow"]))
    return parts


def planks(seed=24):
    r = rnd(seed)
    parts = []
    for i in range(4):
        b = lpm.box("plank", (r.uniform(0.9, 1.4), 0.2, 0.05), color=r.choice((P["wood"], P["wood_dark"], P["wood_light"])))
        lpm.rotate(b, r.uniform(-8, 8), "Y"); lpm.rotate(b, r.uniform(-50, 50), "Z")
        parts.append(lpm.move(b, r.uniform(-0.3, 0.3), r.uniform(-0.35, 0.35), 0.05 * i))
    return parts


def barrel():
    """Barril de 0,9 m (personagem tem 1,75 m): duas metades afinadas, aros de ferro e tampa."""
    parts = [lpm.prism("low", 8, 0.3, 0.45, color=P["wood"], radius_top=0.35, rotate=22.5),
             lpm.prism("high", 8, 0.35, 0.45, at=(0, 0, 0.45), color=P["wood"], radius_top=0.3, rotate=22.5),
             lpm.prism("lid", 8, 0.27, 0.02, at=(0, 0, 0.9), color=P["wood_dark"], rotate=22.5)]
    for z, rr in ((0.12, 0.32), (0.7, 0.34)):
        parts.append(lpm.prism("hoop", 8, rr + 0.012, 0.06, at=(0, 0, z), color=P["iron_dark"], rotate=22.5))
    return parts


def crate():
    """Caixa de 0,8 m com moldura."""
    s = 0.8
    parts = [lpm.box("body", (s - 0.04, s - 0.04, s - 0.04), at=(0, 0, 0.02), color=P["wood"])]
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(lpm.box("post", (0.1, 0.1, s), at=(sx * (s / 2 - 0.05), sy * (s / 2 - 0.05), 0), color=P["wood_dark"]))
    for z in (0, s - 0.1):
        for sy in (-1, 1):
            parts.append(lpm.box("railx", (s, 0.1, 0.1), at=(0, sy * (s / 2 - 0.05), z), color=P["wood_dark"]))
            parts.append(lpm.box("raily", (0.1, s, 0.1), at=(sy * (s / 2 - 0.05), 0, z), color=P["wood_dark"]))
    diag = lpm.box("diag", (s * 1.2, 0.04, 0.09), at=(0, 0, 0), color=P["wood_light"])
    lpm.rotate(diag, 45, "Y"); lpm.move(diag, 0, -s / 2, s / 2)
    parts.append(diag)
    return parts


PIECES = [
    ("SM_DK_Wall_A", lambda: wall(1)),
    ("SM_DK_Wall_B", lambda: wall(2, broken=True)),
    ("SM_DK_Corner", corner),
    ("SM_DK_Pillar", pillar),
    ("SM_DK_Doorway", lambda: doorway(3)),
    ("SM_DK_RuinLow", lambda: ruin_low(4)),
    ("SM_DK_RuinLowDoor", lambda: ruin_low(5, gap=2.0)),
    ("SM_DK_Rubble", rubble),
    ("SM_DK_FallenBlocks", fallen_blocks),
    ("SM_DK_Steps", steps),
    ("SM_DK_FloorBorder", floor_border),
    ("SM_DK_Bones", bones_pile),
    ("SM_DK_Chains", chains),
    ("SM_DK_Candles", candles),
    ("SM_DK_Brazier", brazier),
    ("SM_DK_Web", web),
    ("SM_DK_Planks", planks),
    ("SM_DK_Barrel", barrel),
    ("SM_DK_Crate", crate),
]


def export_fbx(ob, path):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_mesh_modifiers=True,
                             mesh_smooth_type="FACE", object_types={"MESH"}, bake_anim=False, path_mode="STRIP", embed_textures=False)


os.makedirs(OUT, exist_ok=True)
built, x = [], 0.0
for name, make in PIECES:
    ob = lpm.finish(name, make(), P, budget=BUDGET, center=False)
    export_fbx(ob, os.path.join(OUT, name + ".fbx"))
    built.append(ob)
    print(f"##KIT {name} tris={lpm.tri_count(ob)} dims={tuple(round(d, 2) for d in ob.dimensions)}")

# Textura da paleta mestre (uma para o kit inteiro) e a de emissão, gravadas em sRGB (o Palette do lpm guarda
# valores lineares no PNG, o que escurece tudo no Unity).
def write_palette(path, emissive):
    cols, rows, cell = P.cols, P.rows, P.cell
    w, h = cols * cell, rows * cell
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=False)
    img.colorspace_settings.name = "Non-Color"
    px = [0.0] * (w * h * 4)
    for i, (_n, hx, _m, _r, em) in enumerate(P.entries):
        r_, c_ = divmod(i, cols)
        rgb = lpm._hex(hx) if (em > 0 or not emissive) else (0.0, 0.0, 0.0)
        for y in range(r_ * cell, (r_ + 1) * cell):
            yy = h - 1 - y
            for x in range(c_ * cell, (c_ + 1) * cell):
                o = (yy * w + x) * 4
                px[o:o + 4] = [rgb[0], rgb[1], rgb[2], 1.0]
    img.pixels = px
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()


write_palette(os.path.join(OUT, "T_DTB_Palette.png"), False)
write_palette(os.path.join(OUT, "T_DTB_Palette_Emission.png"), True)

if RENDER:
    # Prancha do kit: peças lado a lado em 3 fileiras, câmera de cima como no jogo.
    rows = [built[:7], built[7:13], built[13:]]
    for ri, row in enumerate(rows):
        x = 0.0
        for ob in row:
            w = ob.dimensions.x
            ob.location = (x + w / 2, ri * -5.5, 0)
            x += w + 0.8
    bpy.ops.object.light_add(type="SUN", rotation=(math.radians(50), 0, math.radians(30)))
    bpy.context.object.data.energy = 4.5
    world = bpy.data.worlds.new("W"); bpy.context.scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.05, 0.07, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 1.2
    cam = bpy.data.cameras.new("cam"); cam.type = "ORTHO"; cam.ortho_scale = 33
    co = bpy.data.objects.new("cam", cam); bpy.context.scene.collection.objects.link(co)
    co.location = (14.5, -27, 26); co.rotation_euler = (math.radians(48), 0, 0)
    sc = bpy.context.scene; sc.camera = co
    try:
        sc.render.engine = "BLENDER_EEVEE"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    sc.render.resolution_x, sc.render.resolution_y = 1800, 1100
    sc.render.filepath = os.path.join(ROOT, RENDER)
    bpy.ops.render.render(write_still=True)
    print("##RENDER", sc.render.filepath)

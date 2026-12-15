"""SM_Chest_Loot: baÃº de loot do Down to the Bones (low poly, flat-shaded, uma paleta).

0,90 x 0,56 x ~0,62 m, pivÃ´ no centro da base. A tampa Ã© um objeto separado (SM_Chest_Loot_Lid),
filho do corpo, com o pivÃ´ na dobradiÃ§a (borda de trÃ¡s), para abrir girando em X no Unity.
OrÃ§amento: 500 triÃ¢ngulos no total (Docs/desempenho.md, prop mÃ©dio).

Rodar (BLENDER_EXE definido):
  python .claude/skills/blender-lpm-skill/scripts/bl.py --script Tools/Blender/chest_loot.py -- --out _work/chest_loot/SM_Chest_Loot
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, ".claude", "skills", "blender-lpm-skill", "scripts"))
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
import lpm  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[argv.index("--out") + 1] if "--out" in argv else "_work/chest_loot/SM_Chest_Loot"

BUDGET = 500
lpm.reset()
P = lpm.Palette([
    ("wood_dark", "#5c3920", 0.0, 0.80),
    ("wood", "#80502c", 0.0, 0.75),
    ("iron", "#8a8f98", 0.4, 0.55),
    ("iron_dark", "#4d5058", 0.4, 0.65),
    ("bone", "#ddd2b2", 0.0, 0.70),
    ("black", "#141212", 0.0, 0.90),
])

# ---- medidas (metros, Z para cima, frente = -Y)
BW, BD, BH, Z0 = 0.84, 0.50, 0.38, 0.05     # corpo de madeira
TOP = Z0 + BH                               # 0,43
RIM_TOP = TOP + 0.005                       # aro de ferro passa 5 mm acima da madeira
HINGE_Z = RIM_TOP + 0.002
LID_R, LID_H, LID_SEG = 0.255, 0.15, 6

# ---- corpo
body = []
body.append(lpm.box("base", (0.90, 0.56, 0.06), at=(0, 0, 0), color=P["iron_dark"], taper=(0.97, 0.95)))
body.append(lpm.box("body", (BW, BD, BH), at=(0, 0, Z0), color=P["wood"]))
for x in (-0.24, 0.24):                                                      # cintas verticais
    body.append(lpm.box(f"strap{x:+.2f}", (0.07, BD + 0.02, BH - 0.005), at=(x, 0, Z0), color=P["iron"]))
for sx in (-1, 1):                                                           # cantoneiras
    for sy in (-1, 1):
        body.append(lpm.box(f"post{sx}{sy}", (0.07, 0.07, BH + 0.005 - 0.01), at=(sx * 0.415, sy * 0.245, Z0), color=P["iron_dark"]))
body.append(lpm.box("rim", (BW + 0.02, BD + 0.02, 0.035), at=(0, 0, RIM_TOP - 0.035), color=P["iron"]))
body.append(lpm.box("lock", (0.15, 0.02, 0.15), at=(0, -BD / 2 - 0.01, 0.24), color=P["iron_dark"]))
# caveira na fechadura
SK_Y = -BD / 2 - 0.035
body.append(lpm.box("skull", (0.11, 0.035, 0.085), at=(0, SK_Y, 0.285), color=P["bone"], taper=(0.8, 0.9)))
body.append(lpm.box("jaw", (0.06, 0.03, 0.035), at=(0, SK_Y + 0.003, 0.252), color=P["bone"]))
for x in (-0.022, 0.022):
    body.append(lpm.box(f"eye{x:+.3f}", (0.028, 0.006, 0.024), at=(x, SK_Y - 0.0205, 0.302), color=P["black"]))
body.append(lpm.box("nose", (0.012, 0.006, 0.014), at=(0, SK_Y - 0.0205, 0.291), color=P["black"]))
for sx in (-1, 1):                                                           # alÃ§as laterais
    body.append(lpm.box(f"handle{sx}", (0.03, 0.18, 0.035), at=(sx * (BW / 2 + 0.02), 0, 0.28), color=P["iron"]))

chest = lpm.finish("SM_Chest_Loot", body, P, budget=None)


# ---- tampa (barril achatado), montada em coordenadas do mundo
def arc(r, h, seg):
    return [(r * math.cos(math.pi * i / seg), h * math.sin(math.pi * i / seg)) for i in range(seg + 1)]


def lid_piece(name, r, h, length, x, z, color):
    ob = lpm.sweep(name, arc(r, h, LID_SEG), length, at=(0, 0, 0), color=color)   # perfil em X-Z, extrudado em Y
    lpm.rotate(ob, 90, "Z")                                                       # perfil passa para Y-Z, extrusÃ£o em X
    lpm.move(ob, x, 0, z)
    return ob


lid = [lid_piece("lid", LID_R, LID_H, BW, 0, HINGE_Z + 0.002, P["wood_dark"])]
for x in (-0.24, 0.24):
    lid.append(lid_piece(f"lid_strap{x:+.2f}", LID_R + 0.008, LID_H + 0.008, 0.07, x, HINGE_Z, P["iron"]))
lid.append(lpm.box("lid_lip", (BW + 0.02, 0.03, 0.035), at=(0, -LID_R, HINGE_Z), color=P["iron_dark"]))
lid.append(lpm.box("hasp", (0.07, 0.015, 0.085), at=(0, -BD / 2 - 0.0295, 0.375), color=P["iron"]))

lid_ob = lpm.finish("SM_Chest_Loot_Lid", lid, P, budget=None, ground=False, center=False)

# mesmo material do corpo (uma paleta sÃ³)
extra_mat = lid_ob.data.materials[0]
lid_ob.data.materials.clear()
lid_ob.data.materials.append(chest.data.materials[0])
for key in ("lpm_base_image", "lpm_mask_image"):
    if key in extra_mat:
        bpy.data.images.remove(bpy.data.images[extra_mat[key]])
bpy.data.materials.remove(extra_mat)

# pivÃ´ da tampa na dobradiÃ§a (borda de trÃ¡s) e tampa filha do corpo
hinge = Vector((0, LID_R, HINGE_Z))
lid_ob.data.transform(Matrix.Translation(-hinge))
lid_ob.location = hinge
lid_ob.parent = chest
lid_ob.matrix_parent_inverse = Matrix.Identity(4)

total = lpm.tri_count(chest) + lpm.tri_count(lid_ob)
chest["lpm_budget"] = BUDGET
print(f"[lpm] SM_Chest_Loot: corpo {lpm.tri_count(chest)} + tampa {lpm.tri_count(lid_ob)} = {total} tris / budget {BUDGET} -> {'OK' if total <= BUDGET else 'OVER BUDGET'}")
lpm.export_unity(chest, OUT, extra=[lid_ob])

"""Transforma um modelo gerado por IA (pesado, ~40 mil triângulos) em um modelo de jogo leve.

Passos: remesh por voxel (fecha buracos e tira as farpas), reduz até o alvo de triângulos,
abre UV nova e assa do modelo original no leve (Cycles, selected-to-active): cor com oclusão multiplicada
e mapa de normais.
Uso:
  blender -b -P Tools/Blender/bake_lowpoly.py -- entrada.glb saida.glb ALVO_TRIS [TEX_PX] [ALTURA_M] [VOXEL_DIV]
ALTURA_M escala o modelo para a altura real no jogo (ex.: 1.8 para um humano, 0.7 para um baú).
"""
import bpy, sys, os
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst, target = argv[0], argv[1], int(argv[2])
tex_px = int(argv[3]) if len(argv) > 3 else 512
height = float(argv[4]) if len(argv) > 4 else 0.0
VOXEL_DIV = float(argv[5]) if len(argv) > 5 else 160  # maior = remesh mais fino (formas finas, como pescoços)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
high = bpy.context.view_layer.objects.active
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# escala para a altura real e apoia no chão (Z para cima no Blender)
pts = [Vector(v.co) for v in high.data.vertices]
mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
s = height / (mx.z - mn.z) if height else 1.0
for v in high.data.vertices:
    v.co = Vector(((v.co.x - (mn.x + mx.x) / 2) * s, (v.co.y - (mn.y + mx.y) / 2) * s, (v.co.z - mn.z) * s))
size = max(mx - mn) * s

# modelo leve: cópia, remesh por voxel e redução
low = high.copy(); low.data = high.data.copy(); low.name = "low"
bpy.context.scene.collection.objects.link(low)
low.data.materials.clear()
r = low.modifiers.new("remesh", "REMESH"); r.mode = "VOXEL"; r.voxel_size = size / VOXEL_DIV
bpy.context.view_layer.objects.active = low
bpy.ops.object.modifier_apply(modifier="remesh")
tris = sum(len(p.vertices) - 2 for p in low.data.polygons)
d = low.modifiers.new("dec", "DECIMATE"); d.ratio = min(1.0, target / max(tris, 1))
bpy.ops.object.modifier_apply(modifier="dec")
while low.data.uv_layers:  # o remesh pode manter as UVs antigas; o Unity leria a errada
    low.data.uv_layers.remove(low.data.uv_layers[0])
low.data.uv_layers.new(name="UVMap")
for a in [a.name for a in low.data.color_attributes]:
    low.data.color_attributes.remove(low.data.color_attributes[a])
bpy.ops.object.select_all(action="DESELECT"); low.select_set(True)
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.mesh.quads_convert_to_tris()
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.01)
bpy.ops.object.mode_set(mode="OBJECT")
bpy.ops.object.shade_smooth()

# textura de destino
img = bpy.data.images.new("albedo", tex_px, tex_px)
mat = bpy.data.materials.new("M_" + os.path.splitext(os.path.basename(dst))[0]); mat.use_nodes = True
nt = mat.node_tree
bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = img
nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.85
low.data.materials.append(mat)
nt.nodes.active = tex

# assa a cor do modelo pesado no leve
sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.samples = 4
try:
    sc.cycles.device = "GPU"
except Exception:
    pass
bk = sc.render.bake
bk.use_selected_to_active = True
bk.cage_extrusion = size * 0.02
bk.max_ray_distance = size * 0.05
bk.margin = 4
bpy.ops.object.select_all(action="DESELECT")
high.select_set(True); low.select_set(True)
bpy.context.view_layer.objects.active = low
bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"})

# Detalhe do modelo pesado que a redução perde: oclusão (escurece as dobras, multiplicada na cor)
# e mapa de normais (relevo na luz). Saem <dst>_albedo.png e <dst>_normal.png.
ao_img = bpy.data.images.new("ao", tex_px, tex_px)
ao_node = nt.nodes.new("ShaderNodeTexImage"); ao_node.image = ao_img
nt.nodes.active = ao_node
sc.cycles.samples = 64
bpy.ops.object.bake(type="AO")
nrm_img = bpy.data.images.new("normal", tex_px, tex_px)
nrm_img.colorspace_settings.name = "Non-Color"
nrm_node = nt.nodes.new("ShaderNodeTexImage"); nrm_node.image = nrm_img
nt.nodes.active = nrm_node
bk.normal_space = "TANGENT"
bpy.ops.object.bake(type="NORMAL")

AO_STRENGTH = 0.8
px = list(img.pixels); ao = list(ao_img.pixels)
for i in range(0, len(px), 4):
    k = 1.0 - AO_STRENGTH * (1.0 - ao[i])
    px[i] *= k; px[i + 1] *= k; px[i + 2] *= k
img.pixels = px
nt.nodes.remove(ao_node)
nmap = nt.nodes.new("ShaderNodeNormalMap")
nt.links.new(nrm_node.outputs["Color"], nmap.inputs["Color"])
nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

png = os.path.splitext(dst)[0] + "_albedo.png"
img.filepath_raw = png; img.file_format = "PNG"; img.save()
nrm_img.filepath_raw = os.path.splitext(dst)[0] + "_normal.png"; nrm_img.file_format = "PNG"; nrm_img.save()

bpy.data.objects.remove(high, do_unlink=True)
low.name = os.path.splitext(os.path.basename(dst))[0]
bpy.ops.object.select_all(action="SELECT")
if dst.lower().endswith(".fbx"):  # para o Unity: mesmos eixos do resto do projeto
    bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_mesh_modifiers=True, use_tspace=True,
                             mesh_smooth_type="FACE", object_types={"MESH"}, bake_anim=False,
                             path_mode="STRIP", embed_textures=False)
else:
    bpy.ops.export_scene.gltf(filepath=dst, use_selection=True, export_format="GLB")
print("TRIS", sum(len(p.vertices) - 2 for p in low.data.polygons), "->", dst)

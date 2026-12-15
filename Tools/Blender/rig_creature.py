"""Esqueleto automático para criaturas geradas por IA (várias cabeças, pescoços, patas, caudas).

Ideia: o corpo é o que sobra do volume depois de "abrir" (erodir e dilatar) a malha em voxels; tudo que é
fino (pescoço, pata, cauda) some na abertura. Das bordas do corpo, caminhos geodésicos pela malha até as
pontas mais distantes viram correntes de ossos (o ponto do caminho é trocado pelo centro da seção).
Pesos: tools de skill blender-character-rigging (bind_mesh, voxel proxy quando o calor falha).
A boca grande é achada pela cor vermelha da textura na cabeça do corpo e ganha um osso de mandíbula.

Uso:
  blender -b -P Tools/Blender/rig_creature.py -- entrada.glb saida.blend [ERODE_VOX] [GRID]
Frente da criatura: -Y (como sai do bake_lowpoly). Imprime o resumo dos ossos.
"""
import bpy, bmesh, sys, os, heapq, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
ERODE = int(argv[2]) if len(argv) > 2 else 3
GRID = int(argv[3]) if len(argv) > 3 else 72
SKILL = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".claude", "skills",
                     "blender-character-rigging", "scripts")
sys.path.insert(0, os.path.abspath(SKILL))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
mesh = next(o for o in bpy.context.scene.objects if o.type == "MESH")
bpy.context.view_layer.objects.active = mesh
mesh.select_set(True)
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for o in list(bpy.context.scene.objects):
    if o is not mesh:
        bpy.data.objects.remove(o, do_unlink=True)
mesh.name = os.path.splitext(os.path.basename(out))[0].replace("_rig", "")

me = mesh.data
V = np.array([v.co[:] for v in me.vertices])
N = len(V)
H = V[:, 2].max()
lo, hi = V.min(0), V.max(0)

# ---------- volume em voxels e abertura ----------
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
bvh = BVHTree.FromBMesh(bm)
step = (hi - lo).max() / GRID
dims = np.ceil((hi - lo) / step).astype(int) + 3
origin = lo - step
inside = np.zeros(dims, bool)
for i in range(dims[0]):
    for j in range(dims[1]):
        for k in range(dims[2]):
            p = Vector(origin + step * np.array([i + .5, j + .5, k + .5]))
            loc, nrm, idx, d = bvh.find_nearest(p)
            if loc is not None and (p - loc).dot(nrm) < 0:
                inside[i, j, k] = True


def shift_and(a):
    b = a.copy()
    for ax in range(3):
        for s in (1, -1):
            b &= np.roll(a, s, axis=ax)
    return b


def shift_or(a):
    b = a.copy()
    for ax in range(3):
        for s in (1, -1):
            b |= np.roll(a, s, axis=ax)
    return b


core = inside.copy()
for _ in range(ERODE):
    core = shift_and(core)
# fica só o maior pedaço (o corpo)
lab = np.zeros(dims, int); best = (0, 0); cur = 0
for idx in zip(*np.nonzero(core)):
    if lab[idx]:
        continue
    cur += 1; stack = [idx]; lab[idx] = cur; n = 0
    while stack:
        c = stack.pop(); n += 1
        for ax in range(3):
            for s in (1, -1):
                q = list(c); q[ax] += s; q = tuple(q)
                if 0 <= q[ax] < dims[ax] and core[q] and not lab[q]:
                    lab[q] = cur; stack.append(q)
    if n > best[1]:
        best = (cur, n)
core = lab == best[0]
body_vol = core.copy()
for _ in range(ERODE + 1):
    body_vol = shift_or(body_vol) & inside
near_body = shift_or(shift_or(body_vol))  # a superfície fica 1 ou 2 voxels fora do "dentro"
vi = np.clip(((V - origin) / step).astype(int), 0, dims - 1)
is_body = near_body[vi[:, 0], vi[:, 1], vi[:, 2]]
print("VOX", dims, "inside", inside.sum(), "body", body_vol.sum(), "bodyverts", is_body.sum(), "of", N)

# ---------- grafo da malha e galhos ----------
# o glTF separa vértices nas costuras da UV: solda por posição para o grafo ficar conectado
key = {}
weld = np.zeros(N, int)
for i, p in enumerate(np.round(V / (1e-4 * H)).astype(np.int64)):
    weld[i] = key.setdefault(tuple(p), weld[key[tuple(p)]] if tuple(p) in key else i)
adj = [[] for _ in range(N)]
for e in me.edges:
    a, b = weld[e.vertices[0]], weld[e.vertices[1]]
    if a == b:
        continue
    w = float(np.linalg.norm(V[a] - V[b]))
    adj[a].append((b, w)); adj[b].append((a, w))
for i in range(N):  # cópia da costura liga ao representante
    if weld[i] != i:
        adj[i].append((weld[i], 0.0)); adj[weld[i]].append((i, 0.0))


def dijkstra(src_mask):
    dist = np.full(N, np.inf); pred = np.full(N, -1)
    h = []
    for s in np.nonzero(src_mask)[0]:
        dist[s] = 0; h.append((0.0, int(s)))
    heapq.heapify(h)
    while h:
        d, u = heapq.heappop(h)
        if d > dist[u]:
            continue
        for v, w in adj[u]:
            nd = d + w
            if nd < dist[v]:
                dist[v] = nd; pred[v] = u; heapq.heappush(h, (nd, v))
    return dist, pred


MIN_LEN = 0.12 * H
MIN_SUB = 0.22 * H
src = is_body.copy()
owner = np.full(N, -1)  # -1 corpo; i = galho i
branches = []
for _ in range(20):
    dist, pred = dijkstra(src)
    cand = np.where(src | ~np.isfinite(dist), -1, dist)
    tip = int(cand.argmax())
    if cand[tip] < MIN_LEN:
        break
    path = [tip]
    while not src[path[-1]]:
        path.append(int(pred[path[-1]]))
    attach = path[-1]
    if not is_body[attach] and cand[tip] < MIN_SUB:
        # galho curto saindo de outro galho = calombo da cabeça ou garra; não vira osso
        for p in path[:-1]:
            src[p] = True
            owner[p] = owner[attach]  # o calombo pertence ao galho de onde sai
        continue
    path = path[::-1]
    parent = int(owner[attach]) if not is_body[attach] else -1
    bi = len(branches)
    for p in path[1:]:
        src[p] = True; owner[p] = bi
    branches.append({"path": path, "len": float(cand[tip]), "parent": parent, "attach": attach})
for i, b in enumerate(branches):
    print("BR", i, round(b["len"], 2), b["parent"], "tip", np.round(V[b["path"][-1]], 2), "root", np.round(V[b["path"][0]], 2), "peakz", round(float(V[b["path"]][:, 2].max()), 2))

# região de cada vértice não-corpo: galho mais próximo pela malha (para achar o centro da seção)
dist_all, pred_all = dijkstra(src)
region = np.full(N, -1)
for v in range(N):
    u = v
    while u >= 0 and owner[u] < 0 and not is_body[u]:
        u = pred_all[u]
    region[v] = owner[u] if u >= 0 else -1


def center_line(b, bi):
    pts = V[b["path"]]
    seg = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
    mine = np.nonzero(region == bi)[0]
    out_pts = []
    for p in pts:
        if len(mine):
            d = np.linalg.norm(V[mine] - p, axis=1)
            sel = mine[d < 0.06 * H]
            out_pts.append(V[sel].mean(0) if len(sel) >= 3 else p)
        else:
            out_pts.append(p)
    return np.array(out_pts), seg


def resample(pts, seg, n):
    t = np.linspace(0, seg[-1], n + 1)
    return np.array([np.array([np.interp(x, seg, pts[:, k]) for k in range(3)]) for x in t])


# ---------- eixo do corpo ----------
bv = np.argwhere(body_vol)
bz = bv[:, 2]
zs = np.linspace(bz.min(), bz.max(), 6)
spine = []
for z0, z1 in zip(zs[:-1], zs[1:]):
    s = bv[(bz >= z0) & (bz <= z1)]
    spine.append(origin + step * (s.mean(0) + .5))
body_top = origin[2] + step * (bz.max() + 1)
body_bot = origin[2] + step * bz.min()
spine = [np.array([spine[0][0], spine[0][1], max(body_bot, 0.0)])] + spine + [np.array([spine[-1][0], spine[-1][1], body_top])]

# ---------- boca grande pela cor ----------
tex = None
for m in me.materials:
    if m and m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type == "TEX_IMAGE" and n.image and "normal" not in n.image.name.lower():
                tex = n.image
mouth = None
if tex is not None:
    w, h = tex.size
    pix = np.array(tex.pixels[:]).reshape(h, w, 4)
    uv = me.uv_layers.active.data
    red = np.zeros(N, bool)
    for poly in me.polygons:
        for li in poly.loop_indices:
            u, vv = uv[li].uv
            r, g, b_, _ = pix[min(h - 1, int(vv * h)), min(w - 1, int(u * w))]
            if r > 0.35 and r > 1.8 * g and r > 1.8 * b_:
                red[me.loops[li].vertex_index] = True
    cand = red & is_body & (V[:, 2] > 0.5 * H) & (V[:, 1] < np.median(V[is_body, 1]))
    if cand.sum() >= 3:
        mouth = V[cand].mean(0)
print("MOUTH", None if mouth is None else np.round(mouth, 2))

# ---------- armadura ----------
arm_data = bpy.data.armatures.new("Rig_" + mesh.name)
rig = bpy.data.objects.new("Rig_" + mesh.name, arm_data)
bpy.context.scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
eb = arm_data.edit_bones
root = eb.new("root"); root.head = (0, 0, 0); root.tail = (0, 0.25 * H, 0)
names = ["hips", "belly", "chest", "neck_main", "head"]
prev = root; body_bones = []
for i, nm in enumerate(names):
    b = eb.new(nm); b.head = Vector(spine[i]); b.tail = Vector(spine[i + 1])
    if (b.tail - b.head).length < 1e-3:
        b.tail = b.head + Vector((0, 0, 0.05 * H))
    b.parent = prev; b.use_connect = i > 0; prev = b; body_bones.append(b)
if mouth is not None:
    head_b = eb["head"]
    jaw = eb.new("jaw")
    pivot = Vector((spine[-2][0], spine[-2][1] + 0.15 * (hi[1] - lo[1]), mouth[2] + 0.04 * H))
    jaw.head = pivot; jaw.tail = Vector(mouth) + Vector((0, -0.03 * H, -0.03 * H)); jaw.parent = head_b


def body_bone_for(p):
    best, bd = "hips", 1e9
    for b in body_bones:
        a, c = np.array(b.head), np.array(b.tail)
        ab = c - a; t = np.clip(np.dot(p - a, ab) / max(np.dot(ab, ab), 1e-9), 0, 1)
        d = np.linalg.norm(p - (a + ab * t))
        if d < bd:
            best, bd = b.name, d
    return best


chain_bones = {}
counters = {}
for bi, b in enumerate(branches):
    pts, seg = center_line(b, bi)
    tip = V[b["path"][-1]]
    kind = "neck" if tip[2] > 0.35 * H else ("leg" if b["len"] < 0.35 * H else "tail")
    nb = {"neck": max(3, min(7, round(b["len"] / (0.09 * H)))), "leg": 2, "tail": max(2, min(5, round(b["len"] / (0.12 * H))))}[kind]
    side = "L" if pts[-1][0] > 0.03 * H else ("R" if pts[-1][0] < -0.03 * H else "C")
    counters[(kind, side)] = counters.get((kind, side), 0) + 1
    base = f"{kind}_{side}{counters[(kind, side)]}"
    knots = resample(pts, seg, nb)
    if b["parent"] < 0:
        par = eb[body_bone_for(knots[0])]
    else:
        pb = chain_bones[b["parent"]]
        par = eb[min(pb, key=lambda n: (eb[n].head - Vector(V[b["attach"]])).length)]
    made = []
    for k in range(nb):
        bone = eb.new(f"{base}_{k + 1:02d}")
        bone.head = Vector(knots[k]); bone.tail = Vector(knots[k + 1])
        bone.parent = par if k == 0 else eb[made[-1]]
        bone.use_connect = k > 0
        made.append(bone.name)
    chain_bones[bi] = made
    b["kind"], b["name"] = kind, base
bpy.ops.object.mode_set(mode="OBJECT")
arm_data.bones["root"].use_deform = False

# ---------- pesos ----------
import bind_mesh  # noqa: E402  (skill blender-character-rigging)
res = bind_mesh.run(armature=rig.name, meshes=[mesh.name], method="auto", limit=4)
print("BIND", res)
if res["meshes"][mesh.name]["unweighted_verts"] > 0.02 * N:
    # Calor falhou até no proxy: peso por distância até os ossos, mas só os ossos da região do vértice
    # (a corrente do galho dele, ou o corpo), para um pescoço não puxar o vizinho. Depois suaviza pela malha.
    for g in list(mesh.vertex_groups):
        mesh.vertex_groups.remove(g)
    segs = {b.name: (np.array(b.head_local), np.array(b.tail_local)) for b in arm_data.bones if b.use_deform}
    body_names = [n for n in ("hips", "belly", "chest", "neck_main", "head", "jaw") if n in segs]

    def seg_d(p, ab):
        a, c = ab; d = c - a
        t = np.clip(np.dot(p - a, d) / max(np.dot(d, d), 1e-9), 0, 1)
        return float(np.linalg.norm(p - (a + d * t)))

    W = np.zeros((N, len(segs))); names_all = list(segs)
    col = {n: i for i, n in enumerate(names_all)}
    for v in range(N):
        r = region[v]
        cands = list(body_names)
        if r >= 0:
            cands = chain_bones[r] + [eb_parent for eb_parent in [arm_data.bones[chain_bones[r][0]].parent.name] if eb_parent in segs]
        ds = sorted((seg_d(V[v], segs[n]), n) for n in cands)[:3]
        ws = [(1.0 / max(d, 1e-3) ** 4, n) for d, n in ds]
        tot = sum(w for w, _ in ws)
        for w, n in ws:
            W[v, col[n]] = w / tot
    for _ in range(4):  # suaviza nas junções
        W2 = W.copy()
        for v in range(N):
            if adj[v]:
                nb = [u for u, _w in adj[v]]
                W2[v] = 0.5 * W[v] + 0.5 * W[nb].mean(0)
        W = W2 / W2.sum(1, keepdims=True)
    groups = {n: mesh.vertex_groups.new(name=n) for n in names_all}
    for v in range(N):
        top = np.argsort(W[v])[-4:]
        tw = W[v, top]; tw = tw / tw.sum()
        for i, w in zip(top, tw):
            if w > 0.01:
                groups[names_all[i]].add([v], float(w), "REPLACE")
    print("WEIGHTS fallback: região + distância")
if mouth is not None and "jaw" in mesh.vertex_groups:
    jaw_g = mesh.vertex_groups["jaw"]
    head_g = mesh.vertex_groups.get("head")
    hsize = 0.18 * H
    for v in me.vertices:
        p = np.array(v.co)
        if not is_body[v.index] or p[1] > mouth[1] + 0.25 * hsize:
            continue
        dz = mouth[2] - p[2]
        if -0.02 * H < dz < hsize and np.linalg.norm(p[:2] - mouth[:2]) < 1.4 * hsize:
            w = min(1.0, max(0.0, (dz + 0.02 * H) / (0.06 * H)))
            jaw_g.add([v.index], w, "REPLACE")
            if head_g is not None:
                head_g.add([v.index], 1.0 - w, "REPLACE")

# vértices que o calor não alcançou herdam o peso do vizinho mais próximo pela malha
deform_idx = {g.index for g in mesh.vertex_groups if g.name in arm_data.bones and arm_data.bones[g.name].use_deform}
has_w = np.array([any(g.group in deform_idx and g.weight > 1e-4 for g in v.groups) for v in me.vertices])
fixed = 0
for _ in range(20):
    todo = np.nonzero(~has_w)[0]
    if not len(todo):
        break
    for v in todo:
        for u, _w in adj[v]:
            if has_w[u]:
                for g in me.vertices[u].groups:
                    if g.group in deform_idx:
                        mesh.vertex_groups[g.group].add([int(v)], g.weight, "REPLACE")
                has_w[v] = True; fixed += 1
                break
import rig_check  # noqa: E402
print("FILLED", fixed, "CHECK", rig_check.run(armature=rig.name, meshes=[mesh.name], fix=True, limit=4))

print("CHAINS", {b["name"]: (b["kind"], len(chain_bones[i]), round(b["len"], 2)) for i, b in enumerate(branches)})
os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out))
print("SAVED", out)

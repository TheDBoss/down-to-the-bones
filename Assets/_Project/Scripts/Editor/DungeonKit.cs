using System.Collections.Generic;
using System.IO;
using Game.Client;
using Game.Shared;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Kit de cenário próprio (Tools/Blender/dungeon_kit.py -> Assets/_Project/Art/Models/Dungeon/SM_DK_*.fbx).
    /// Peças de pedra recebem o M_H_Stone do estilo H (StyleHBuilder); props usam a paleta mestre (M_DK_Props).
    /// Nada aqui cria colisor: o enchimento é só visual e não muda NavMesh, sockets nem marcadores.
    /// </summary>
    public static class DungeonKit
    {
        public const string Folder = "Assets/_Project/Art/Models/Dungeon/";
        public const string PropsMatPath = "Assets/_Project/Art/Materials/StyleH/M_DK_Props.mat";

        /// <summary>Salas montadas com o kit (as outras seguem com o KayKit).</summary>
        public static readonly HashSet<string> Rooms = new() { "combat_a", "combat_b", "combat_c" };

        private static readonly HashSet<string> Props = new()
        {
            "SM_DK_Bones", "SM_DK_Chains", "SM_DK_Candles", "SM_DK_Brazier", "SM_DK_Web", "SM_DK_Planks", "SM_DK_Barrel", "SM_DK_Crate",
        };

        /// <summary>
        /// Giro extra para a frente das peças (-Y no Blender). Medido com Probe(): a exportação (-Z para a frente,
        /// Y para cima, bake_space_transform) já deixa a frente do Blender em +Z no Unity, então é zero.
        /// </summary>
        public const float FrontYaw = 0f;

        public static bool IsKit(string name) => name.StartsWith("SM_DK_");

        public static GameObject Instantiate(string name, Transform parent)
        {
            string path = Folder + name + ".fbx";
            EnsureImport(path);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            Material m = Props.Contains(name) ? PropsMaterial() : StyleHBuilder.Stone;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterials = new[] { m };
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // só a luz principal teria sombra, e ela está quase apagada
            }
            return go;
        }

        private static void EnsureImport(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter imp)) return;
            if (imp.materialImportMode == ModelImporterMaterialImportMode.None && !imp.importAnimation) return;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importAnimation = false;
            imp.importBlendShapes = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.isReadable = false;
            imp.SaveAndReimport();
        }

        public static Material PropsMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(PropsMatPath);
            if (m == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PropsMatPath));
                m = new Material(Shader.Find("DTB/InkLit"));
                AssetDatabase.CreateAsset(m, PropsMatPath);
            }
            m.shader = Shader.Find("DTB/InkLit");
            m.SetFloat("_Triplanar", 0f);
            m.SetTexture("_BaseMap", PaletteTexture("T_DTB_Palette.png"));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.15f);
            m.SetFloat("_OutlineWidth", 0f);
            m.SetFloat("_HatchStrength", 0.45f);
            m.SetFloat("_HatchStart", 0.12f);
            m.SetTexture("_EmissionMap", PaletteTexture("T_DTB_Palette_Emission.png"));
            m.SetColor("_EmissionColor", Color.white * 2.2f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Texture2D PaletteTexture(string file)
        {
            string path = Folder + file;
            if (AssetImporter.GetAtPath(path) is TextureImporter imp && (imp.filterMode != FilterMode.Point || imp.mipmapEnabled))
            {
                imp.filterMode = FilterMode.Point;  // células chapadas, sem borrar a vizinha
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed; // 128 x 64: 32 KB
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Confere a orientação da exportação: onde fica o degrau (frente, -Y no Blender) no Unity.</summary>
        public static void Probe()
        {
            EnsureImport(Folder + "SM_DK_Steps.fbx");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "SM_DK_Steps.fbx");
            Mesh mesh = model.GetComponentInChildren<MeshFilter>().sharedMesh;
            Transform t = model.GetComponentInChildren<MeshFilter>().transform;
            Vector3 sum = Vector3.zero; int n = 0;
            var verts = new List<Vector3>();
            mesh.GetVertices(verts);
            foreach (Vector3 v in verts)
            {
                Vector3 w = t.TransformPoint(v);
                if (w.y > 0.05f && w.y < 0.115f) { sum += w; n++; }
            }
            Debug.Log($"[Kit] degrau: centro={sum / Mathf.Max(1, n)} n={n} bounds={mesh.bounds} rot={t.localEulerAngles} escala={t.lossyScale}");
        }

        // ---------------------------------------------------------------- decoração da sala

        private struct Ctx
        {
            public RoomTemplate T;
            public float W, H;
            public List<Vector3> Spawns;
            public List<Bounds> Blocked;
            public System.Random Rng;
        }

        /// <summary>
        /// Enchimento de uma sala de Combate: pilastras nas emendas das paredes altas, borda de chão, um desnível
        /// encostado na parede norte, props espalhados por seed nas bordas e cantos e as poças de luz quente.
        /// </summary>
        public static void Decorate(RoomTemplate t, Transform room)
        {
            float cell = RoomCatalog.CellSize;
            var ctx = new Ctx
            {
                T = t, W = t.Width * cell, H = t.Height * cell,
                Spawns = new List<Vector3>(), Blocked = new List<Bounds>(),
                Rng = new System.Random(StableHash(t.Id)),
            };
            foreach (RoomMarker m in room.GetComponentsInChildren<RoomMarker>(true))
                ctx.Spawns.Add(m.transform.localPosition + (m.transform.parent != null ? m.transform.parent.localPosition : Vector3.zero));
            Transform content = room.Find("Conteudo");
            foreach (BoxCollider b in content.GetComponentsInChildren<BoxCollider>(true))
            {
                Vector3 c = room.InverseTransformPoint(b.transform.TransformPoint(b.center));
                var bounds = new Bounds(c, b.size + new Vector3(0.8f, 0f, 0.8f));
                ctx.Blocked.Add(bounds);
            }

            Transform deco = Child(room, "Decoracao");
            Pilasters(ctx, deco);
            FloorBorders(ctx, deco);
            Vector3 dais = Dais(ctx, deco);
            Scatter(ctx, deco);
            Lights(ctx, deco, dais);
        }

        private static void Pilasters(Ctx c, Transform deco)
        {
            float cell = RoomCatalog.CellSize;
            // Parede norte e leste (altas): pilastra em cada emenda de 4 m quebra a linha reta.
            for (int x = 1; x < c.T.Width; x++)
                Put("SM_DK_Pillar", deco, new Vector3(x * cell, 0f, c.H), 0f, new Vector3(0.75f, 1.05f, 0.75f));
            for (int y = 1; y < c.T.Height; y++)
                Put("SM_DK_Pillar", deco, new Vector3(c.W, 0f, y * cell), 0f, new Vector3(0.75f, 1.05f, 0.75f));
            // Sul e oeste (baixas): toco de pilar ruído nas emendas.
            for (int x = 1; x < c.T.Width; x++)
                Put("SM_DK_Pillar", deco, new Vector3(x * cell, 0f, 0f), 45f * (x % 2), new Vector3(0.7f, 0.28f + 0.06f * (x % 3), 0.7f));
            for (int y = 1; y < c.T.Height; y++)
                Put("SM_DK_Pillar", deco, new Vector3(0f, 0f, y * cell), 45f * (y % 2), new Vector3(0.7f, 0.3f + 0.05f * (y % 2), 0.7f));
        }

        private static void FloorBorders(Ctx c, Transform deco)
        {
            float cell = RoomCatalog.CellSize;
            for (int x = 0; x < c.T.Width; x++)
            {
                if (!IsDoor(c.T, x, Dir.North)) Put("SM_DK_FloorBorder", deco, new Vector3((x + 0.5f) * cell, 0.005f, c.H - 0.75f), 0f, Vector3.one);
                if (!IsDoor(c.T, x, Dir.South)) Put("SM_DK_FloorBorder", deco, new Vector3((x + 0.5f) * cell, 0.005f, 0.75f), 180f, Vector3.one);
            }
            for (int y = 0; y < c.T.Height; y++)
            {
                if (!IsDoor(c.T, y, Dir.East)) Put("SM_DK_FloorBorder", deco, new Vector3(c.W - 0.75f, 0.005f, (y + 0.5f) * cell), 90f, Vector3.one);
                if (!IsDoor(c.T, y, Dir.West)) Put("SM_DK_FloorBorder", deco, new Vector3(0.75f, 0.005f, (y + 0.5f) * cell), 270f, Vector3.one);
            }
        }

        /// <summary>Plataforma baixa (0,2 m) com degrau, encostada na parede norte, numa célula sem porta. Devolve o centro.</summary>
        private static Vector3 Dais(Ctx c, Transform deco)
        {
            float cell = RoomCatalog.CellSize;
            int best = -1; float bestD = float.MaxValue;
            for (int x = 0; x < c.T.Width; x++)
            {
                if (IsDoor(c.T, x, Dir.North)) continue;
                float d = Mathf.Abs((x + 0.5f) - c.T.Width / 2f) + (x == 0 || x == c.T.Width - 1 ? 0.75f : 0f);
                if (d < bestD) { bestD = d; best = x; }
            }
            if (best < 0) return new Vector3(c.W / 2f, 0f, c.H - 2f);
            var pos = new Vector3((best + 0.5f) * cell, 0f, c.H - 1.3f);
            // Degrau virado para o meio da sala (para o sul).
            Put("SM_DK_Steps", deco, pos, FrontYaw + 180f, new Vector3(0.95f, 1f, 1f));
            c.Blocked.Add(new Bounds(pos, new Vector3(4f, 1f, 2.4f)));
            // Ossos e velas em cima do desnível.
            Put("SM_DK_Bones", deco, pos + new Vector3(-1.1f, 0.2f, 0.15f), 20f, Vector3.one * 0.8f);
            Put("SM_DK_Candles", deco, pos + new Vector3(0.9f, 0.2f, 0.25f), 0f, Vector3.one * 1.2f);
            return pos;
        }

        private static void Scatter(Ctx c, Transform deco)
        {
            string[] kinds = { "SM_DK_Bones", "SM_DK_Bones", "SM_DK_Rubble", "SM_DK_Rubble", "SM_DK_Planks", "SM_DK_Barrel", "SM_DK_Crate", "SM_DK_Candles", null };
            float cell = RoomCatalog.CellSize;
            var placed = new List<Vector3>();
            foreach (Dir side in new[] { Dir.North, Dir.East, Dir.South, Dir.West })
            {
                bool alongX = side == Dir.North || side == Dir.South;
                float len = alongX ? c.W : c.H;
                for (float s = 1.2f; s < len - 1.0f; s += 1.5f + (float)c.Rng.NextDouble())
                {
                    int cellIndex = Mathf.FloorToInt(s / cell);
                    if (IsDoor(c.T, cellIndex, side) && Mathf.Abs(s - (cellIndex + 0.5f) * cell) < 1.9f) continue;
                    float depth = 1.0f + (float)c.Rng.NextDouble() * 0.8f;
                    Vector3 p = side switch
                    {
                        Dir.North => new Vector3(s, 0f, c.H - depth),
                        Dir.South => new Vector3(s, 0f, depth),
                        Dir.East => new Vector3(c.W - depth, 0f, s),
                        _ => new Vector3(depth, 0f, s),
                    };
                    if (!Free(c, p, placed, 1.0f)) continue;
                    string kind = kinds[c.Rng.Next(kinds.Length)];
                    if (kind == null) continue;
                    float yaw = (float)c.Rng.NextDouble() * 360f;
                    if (kind == "SM_DK_Barrel")
                    {
                        Put(kind, deco, p, yaw, Vector3.one);
                        if (c.Rng.NextDouble() < 0.6) Put(kind, deco, p + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.7f, 0f, 0.1f), yaw, Vector3.one);
                    }
                    else if (kind == "SM_DK_Crate")
                    {
                        Put(kind, deco, p, yaw, Vector3.one);
                        if (c.Rng.NextDouble() < 0.5) Put(kind, deco, p + Vector3.up * 0.8f, yaw + 20f, Vector3.one * 0.9f);
                    }
                    else Put(kind, deco, p, yaw, Vector3.one);
                    placed.Add(p);
                }
            }
            // Correntes nas paredes altas (face de dentro) e teias nos cantos do fundo.
            for (int i = 0; i < 3; i++)
            {
                bool north = i != 1;
                float s = (float)(1.5 + c.Rng.NextDouble() * ((north ? c.W : c.H) - 3.0));
                int ci = Mathf.FloorToInt(s / cell);
                if (IsDoor(c.T, ci, north ? Dir.North : Dir.East)) continue;
                if (north) Put("SM_DK_Chains", deco, new Vector3(s, 1.1f, c.H - 0.5f), FrontYaw + 180f, Vector3.one);
                else Put("SM_DK_Chains", deco, new Vector3(c.W - 0.5f, 1.1f, s), FrontYaw + 270f, Vector3.one);
            }
            Put("SM_DK_Web", deco, new Vector3(c.W - 0.75f, 2.9f, c.H - 0.5f), FrontYaw + 180f, Vector3.one);
            Put("SM_DK_Web", deco, new Vector3(0.75f, 1.2f, c.H - 0.5f), FrontYaw + 180f, new Vector3(-0.7f, 0.7f, 0.7f));
            // Cantos: entulho e pedra caída grudados nos pilares de canto.
            Put("SM_DK_Rubble", deco, new Vector3(c.W - 1.0f, 0f, c.H - 1.0f), 30f, Vector3.one);
            Put("SM_DK_Rubble", deco, new Vector3(1.0f, 0f, 1.0f), 200f, Vector3.one * 0.9f);
        }

        /// <summary>Poças de luz quente: braseiro no desnível e um braseiro do outro lado. As tochas de parede já existem.</summary>
        private static void Lights(Ctx c, Transform deco, Vector3 dais)
        {
            Vector3 b1 = dais + new Vector3(1.6f, 0.2f, 0.1f);
            Brazier(deco, b1);
            // Segundo braseiro: na metade oeste, longe da tocha leste, numa célula sem porta.
            float cell = RoomCatalog.CellSize;
            for (int y = 0; y < c.T.Height; y++)
            {
                if (IsDoor(c.T, y, Dir.West)) continue;
                var p = new Vector3(1.4f, 0f, (y + 0.5f) * cell + 0.6f);
                if (!Free(c, p, new List<Vector3>(), 1.4f) || Mathf.Abs(p.z - c.H / 2f) > c.H * 0.35f) continue;
                Brazier(deco, p);
                break;
            }
        }

        private static void Brazier(Transform deco, Vector3 p)
        {
            Put("SM_DK_Brazier", deco, p, 0f, Vector3.one);
            Transform lt = Child(deco, "Luz braseiro");
            lt.localPosition = p + Vector3.up * 1.4f;
            var l = lt.gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.55f, 0.25f);
            l.intensity = 3f;
            l.range = 7.5f;
            l.shadows = LightShadows.None;
            var f = lt.gameObject.AddComponent<TorchFlicker>();
            f.Amount = 0.18f;
        }

        private static bool Free(Ctx c, Vector3 p, List<Vector3> placed, float r)
        {
            foreach (Vector3 s in c.Spawns) if ((Flat(s) - Flat(p)).magnitude < r + 0.4f) return false;
            foreach (Bounds b in c.Blocked) if (b.Contains(new Vector3(p.x, b.center.y, p.z))) return false;
            foreach (Vector3 q in placed) if ((q - p).magnitude < r * 1.2f) return false;
            return true;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static bool IsDoor(RoomTemplate t, int i, Dir side)
        {
            foreach (SocketDef s in t.Sockets)
                if (s.Dir == side && ((side == Dir.North || side == Dir.South) ? s.X : s.Y) == i) return true;
            return false;
        }

        public static GameObject Put(string name, Transform parent, Vector3 pos, float yaw, Vector3 scale)
        {
            GameObject go = Instantiate(name, parent);
            if (go == null) { Debug.LogWarning($"[Kit] peça {name} não encontrada"); return null; }
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            return go;
        }

        private static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char ch in s) h = h * 31 + ch;
                return h;
            }
        }
    }
}

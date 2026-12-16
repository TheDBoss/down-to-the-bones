using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Editor
{
    /// <summary>
    /// Teste do estilo H (aprovado em concept em 2026-12-15) no cenário: pedra e chão com textura própria projetada
    /// pelo mundo (as peças KayKit têm UV de paleta, então a textura não usa o UV), hachura em nanquim nas sombras,
    /// contorno nos objetos e cor dessaturada. Shader: Assets/_Project/Art/Shaders/InkLit.shader.
    /// </summary>
    public static class StyleHBuilder
    {
        private const string Tex = "Assets/_Project/Art/Textures/Dungeon/";
        private const string Mats = "Assets/_Project/Art/Materials/StyleH/";
        public const string ProfilePath = "Assets/_Project/Art/Materials/StyleH/PostH.asset";

        public static Material Stone => LoadOrCreate("M_H_Stone", true, "T_StoneWall_H.png", "T_StoneFloor_H.png", 1f / 3f, 0f, new Color(1.1f, 1.1f, 1.15f));
        public static Material Wood => LoadOrCreate("M_H_Wood", true, "T_Wood_H.png", "T_Wood_H.png", 0.6f, 0.025f, new Color(0.8f, 0.72f, 0.65f));

        /// <summary>Troca os materiais do andar montado: madeira nos móveis, pedra no resto.</summary>
        public static void ApplyToDungeon(GameObject root)
        {
            Material stone = Stone, wood = Wood;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                string path = PathOf(r.transform).ToLowerInvariant();
                if (path.Contains("torch") || path.Contains("tocha")) continue;
                if (r.sharedMaterial != null && r.sharedMaterial.name == "M_DK_Props") continue; // kit próprio: paleta mestre
                bool isWood = path.Contains("barrel") || path.Contains("box") || path.Contains("crate") || path.Contains("chest")
                              || path.Contains("table") || path.Contains("trunk") || path.Contains("shelf");
                Material m = isWood ? wood : stone;
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = m;
                r.sharedMaterials = arr;
            }
        }

        /// <summary>Personagens e chefes: mesma textura (UV próprio), com hachura e contorno.</summary>
        public static void ApplyToCharacter(GameObject go, float outline = 0.02f)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                    if (arr[i] != null) arr[i] = CharacterMaterial(arr[i], outline);
                r.sharedMaterials = arr;
            }
        }

        /// <summary>Versão H de um material de personagem (salva como asset, para valer dentro dos prefabs).</summary>
        private static Material CharacterMaterial(Material src, float outline)
        {
            if (src.shader != null && src.shader.name == "DTB/InkLit") return src;
            if (src.shader == null || !src.shader.name.Contains("Lit")) return src;
            if (src.IsKeywordEnabled("_EMISSION")) return src; // olhos e brilhos continuam acesos // telegrafo, efeitos: ficam como estão
            string folder = Mats + "Characters/";
            Directory.CreateDirectory(folder);
            string path = folder + src.name.Replace(" (Instance)", "") + "_H.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("DTB/InkLit"));
                AssetDatabase.CreateAsset(m, path);
            }
            Texture t = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.mainTexture;
            m.SetTexture("_BaseMap", t);
            if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null)
            {
                m.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetColor("_BaseColor", src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white);
            m.SetFloat("_Smoothness", 0.25f);
            m.SetFloat("_OutlineWidth", outline);
            m.SetFloat("_HatchStrength", 0.5f);
            m.SetFloat("_HatchStart", 0.12f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Leva o estilo H para o jogo: salas, jogador, monstros e chefes. Chamado no fim do Phase0SceneBuilder.BuildAll.
        /// </summary>
        public static void ApplyToGame()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { RoomPrefabBuilder.RoomsFolder }))
                EditPrefab(AssetDatabase.GUIDToAssetPath(guid), ApplyToDungeon);
            EditPrefab("Assets/_Project/Prefabs/Player/Player.prefab", g => ApplyToCharacter(g));
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { MonsterPrefabBuilder.Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                EditPrefab(path, g => ApplyToCharacter(g, path.Contains("Boss") ? 0.03f : 0.02f));
            }
            var cam = MoodBuilder.LoadOrCreateCameraSettings();
            cam.Ambient = 0.42f; // sala final de arte: ambiente frio que nunca chega no preto
            cam.TorchIntensity = 4f; // o jogador é o que mais se lê na tela
            EditorUtility.SetDirty(cam);
            VolumeProfile profile = Profile();
            if (profile.TryGet(out Vignette vignette)) vignette.intensity.Override(0.32f); // 0,5 fechava a sala no preto
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        private static void EditPrefab(string path, System.Action<GameObject> edit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>Neblina do estilo H (o MoodBuilder chama ao montar a cena).</summary>
        public static void ApplyFog()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.035f, 0.035f, 0.045f);
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 55f;
        }

        /// <summary>Neblina escura e o pós-processamento H (dessaturado, frio, contraste alto, vinheta forte).</summary>
        public static void ApplyMood()
        {
            RenderSettings.ambientLight = MoodBuilder.AmbientColor * MoodBuilder.LoadOrCreateCameraSettings().Ambient; // o mesmo do jogo
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.035f, 0.035f, 0.045f);
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 55f;
            foreach (Volume v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None)) Object.DestroyImmediate(v.gameObject);
            var go = new GameObject("PosProcessamento H");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();
        }

        public static VolumeProfile Profile()
        {
            Directory.CreateDirectory(Mats);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null) return profile; // mantém o GUID (a cena aponta para ele)
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.5f);
            vignette.smoothness.Override(0.5f);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.5f);
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.36f, 0.4f, 0.5f));
            split.highlights.Override(new Color(0.62f, 0.5f, 0.36f));
            var color = profile.Add<ColorAdjustments>(true);
            color.contrast.Override(20f);
            color.saturation.Override(-42f);
            color.postExposure.Override(1.25f);
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.25f);
            foreach (VolumeComponent c in profile.components)
            {
                c.name = c.GetType().Name;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static Material LoadOrCreate(string name, bool triplanar, string wall, string floor, float scale, float outline, Color tint)
        {
            Directory.CreateDirectory(Mats);
            string path = Mats + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("DTB/InkLit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find("DTB/InkLit");
            m.SetFloat("_Triplanar", triplanar ? 1f : 0f);
            m.SetTexture("_WallTex", Texture(wall));
            m.SetTexture("_FloorTex", Texture(floor));
            m.SetFloat("_TriScale", scale);
            m.SetFloat("_OutlineWidth", outline);
            m.SetFloat("_Smoothness", 0.15f);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_HatchStart", 0.14f);
            m.SetFloat("_HatchStrength", 0.55f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Texture2D Texture(string file)
        {
            string path = Tex + file;
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp != null && (imp.wrapMode != TextureWrapMode.Repeat || imp.maxTextureSize != 1024))
            {
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static string PathOf(Transform t)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
            return p;
        }
    }
}

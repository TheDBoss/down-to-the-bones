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
            Shader ink = Shader.Find("DTB/InkLit");
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] == null) continue;
                    var m = new Material(ink);
                    Texture t = arr[i].HasProperty("_BaseMap") ? arr[i].GetTexture("_BaseMap") : arr[i].mainTexture;
                    m.SetTexture("_BaseMap", t);
                    if (arr[i].HasProperty("_BumpMap") && arr[i].GetTexture("_BumpMap") != null)
                    {
                        m.SetTexture("_BumpMap", arr[i].GetTexture("_BumpMap"));
                        m.EnableKeyword("_NORMALMAP");
                    }
                    m.SetColor("_BaseColor", arr[i].HasProperty("_BaseColor") ? arr[i].GetColor("_BaseColor") : Color.white);
                    m.SetFloat("_Smoothness", 0.25f);
                    m.SetFloat("_OutlineWidth", outline);
                    m.SetFloat("_HatchStrength", 0.5f);
                    m.SetFloat("_HatchStart", 0.12f);
                    arr[i] = m;
                }
                r.sharedMaterials = arr;
            }
        }

        /// <summary>Neblina escura e o pós-processamento H (dessaturado, frio, contraste alto, vinheta forte).</summary>
        public static void ApplyMood()
        {
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.75f) * 0.22f; // escuro, mas a sala inteira se lê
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

        private static VolumeProfile Profile()
        {
            Directory.CreateDirectory(Mats);
            AssetDatabase.DeleteAsset(ProfilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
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
            color.postExposure.Override(1.1f);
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

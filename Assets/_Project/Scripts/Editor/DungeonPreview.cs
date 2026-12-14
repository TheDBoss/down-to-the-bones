using System;
using System.IO;
using Game.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Tira capturas do andar gerado (de cima e isométrica) e salva em Docs/img.
    /// Linha de comando: -executeMethod Game.Editor.DungeonPreview.Capture [-seed N]
    /// </summary>
    public static class DungeonPreview
    {
        private const int Width = 1600;
        private const int Height = 1200;

        [MenuItem("Down to the Bones/Fase 0/Capturar andar (Docs/img)")]
        public static void Capture()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-seed");
            int seed = i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int s) ? s : 42;

            var library = AssetDatabase.LoadAssetAtPath<RoomLibrary>(RoomPrefabBuilder.LibraryPath);
            if (library == null) library = RoomPrefabBuilder.BuildAll();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1f;
            sun.transform.rotation = Quaternion.Euler(55f, 30f, 0f);
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);

            DungeonLayout layout = DungeonGenerator.Generate(seed);
            GameObject root = DungeonAssembler.Build(layout, library);
            ShowMarkers(root);

            Bounds bounds = new Bounds(root.transform.position, Vector3.zero);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "img"));
            Directory.CreateDirectory(dir);

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            float aspect = (float)Width / Height;

            // De cima.
            camGo.transform.position = bounds.center + Vector3.up * 100f;
            camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.orthographicSize = Mathf.Max(bounds.extents.z, bounds.extents.x / aspect) + 2f;
            Render(cam, Path.Combine(dir, $"andar-seed{seed}-cima.png"));

            // Isométrica, como a câmera do jogo (30° de inclinação, 45° de giro).
            camGo.transform.rotation = Quaternion.Euler(30f, IsoMath.CameraYaw, 0f);
            // Enquadra pelos cantos do andar vistos da câmera.
            Quaternion rot = camGo.transform.rotation;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                Vector3 local = Quaternion.Inverse(rot) * corner;
                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }
            Vector2 mid = (min + max) / 2f;
            camGo.transform.position = rot * new Vector3(mid.x, mid.y, 0f) - camGo.transform.forward * 150f
                + camGo.transform.forward * Vector3.Dot(bounds.center, camGo.transform.forward);
            cam.orthographicSize = Mathf.Max((max.y - min.y) / 2f, (max.x - min.x) / 2f / aspect) + 1f;
            Render(cam, Path.Combine(dir, $"andar-seed{seed}-iso.png"));

            Debug.Log($"[Captura] seed={seed} hash={layout.Hash():X8} salas={DungeonRuntime.Describe(layout)} -> {dir}");
        }

        /// <summary>Esferas coloridas só na captura, para os marcadores (vazios no jogo) aparecerem.</summary>
        private static void ShowMarkers(GameObject root)
        {
            foreach (RoomMarker m in root.GetComponentsInChildren<RoomMarker>(false))
            {
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.transform.position = m.transform.position + Vector3.up * 0.6f;
                ball.transform.localScale = Vector3.one * 0.9f;
                var mat = new Material(Shader.Find("Sprites/Default"))
                {
                    color = m.Kind switch
                    {
                        MarkerKind.PlayerSpawn => Color.green,
                        MarkerKind.MonsterSpawn => Color.red,
                        MarkerKind.SpikeTrap => new Color(1f, 0.5f, 0f),
                        MarkerKind.Chest => Color.yellow,
                        MarkerKind.LockedDoor => Color.magenta,
                        _ => Color.cyan,
                    },
                };
                ball.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        private static void Render(Camera cam, string path)
        {
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}

using System;
using System.IO;
using System.Linq;
using Game.Client;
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

        /// <summary>
        /// Captura de um baú no escuro, na câmera do jogo, com o jogador ao lado e a tocha dele.
        /// Linha de comando: -executeMethod Game.Editor.DungeonPreview.CaptureChest [-seed N]
        /// </summary>
        [MenuItem("Down to the Bones/Fase 0/Capturar baú (Docs/img)")]
        public static void CaptureChest()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-seed");
            int seed = i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int s) ? s : 42;

            var library = AssetDatabase.LoadAssetAtPath<RoomLibrary>(RoomPrefabBuilder.LibraryPath);
            CameraSettings settings = MoodBuilder.LoadOrCreateCameraSettings();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            MoodBuilder.ApplyLighting(sun);
            MoodBuilder.CreateVolume();

            DungeonLayout layout = DungeonGenerator.Generate(seed);
            GameObject root = DungeonAssembler.Build(layout, library);
            var chests = DungeonAssembler.Markers(root, MarkerKind.Chest);
            Vector3 chest = chests[0].transform.position;
            chest.y = 0f;
            Vector3 player = chest + new Vector3(-1.8f, 0f, -2.2f);
            var heroModel = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Art/KayKit/KayKit_Skeletons_1.1_FREE/KayKit_Skeletons_1.1_FREE/characters/fbx/Skeleton_Warrior.fbx");
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(heroModel);
            hero.transform.SetPositionAndRotation(player, Quaternion.LookRotation(chest - player));
            var torch = new GameObject("Tocha").AddComponent<Light>();
            torch.transform.SetParent(hero.transform, false);
            torch.transform.localPosition = PlayerTorch.LocalOffset;
            PlayerTorch.Configure(torch, settings, true);

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            MoodBuilder.SetupCamera(cam);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            Quaternion rot = Quaternion.Euler(settings.Pitch, settings.Yaw, 0f);
            Vector3 focus = (chest + player) / 2f;
            camGo.transform.SetPositionAndRotation(focus + Vector3.up - rot * Vector3.forward * settings.Distance * 0.6f, rot);

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "img"));
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "bau.png");
            Render(cam, path);
            Debug.Log($"[Captura] baú seed={seed} -> {path}");
        }

        /// <summary>
        /// Captura da vista do jogo no escuro (câmera em perspectiva, tocha, tochas de parede, pós-processamento).
        /// Linha de comando: -executeMethod Game.Editor.DungeonPreview.CaptureMood [-seed N]
        /// </summary>
        [MenuItem("Down to the Bones/Fase 0/Capturar vista no escuro (Docs/img)")]
        public static void CaptureMood()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-seed");
            int seed = i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int s) ? s : 42;

            var library = AssetDatabase.LoadAssetAtPath<RoomLibrary>(RoomPrefabBuilder.LibraryPath);
            if (library == null || Array.IndexOf(args, "-rebuild") >= 0) library = RoomPrefabBuilder.BuildAll();
            CameraSettings settings = MoodBuilder.LoadOrCreateCameraSettings();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            MoodBuilder.ApplyLighting(sun);
            MoodBuilder.CreateVolume();

            DungeonLayout layout = DungeonGenerator.Generate(seed);
            GameObject root = DungeonAssembler.Build(layout, library);
            var spawns = DungeonAssembler.Markers(root, MarkerKind.PlayerSpawn);
            Vector3 player = spawns[0].transform.position;
            if (Array.IndexOf(args, "-combat") >= 0)
            {
                // Sala de Combate: jogador no meio, para ver o tamanho da sala e a altura das paredes.
                PlacedRoom r = layout.Rooms[layout.IndexOf(RoomType.Combat)];
                player = new Vector3((r.X + r.Template.Width / 2f) * RoomCatalog.CellSize, 0f, (r.Y + r.Template.Height * 0.35f) * RoomCatalog.CellSize);
            }
            player.y = 0f;

            bool styleH = Array.IndexOf(args, "-styleH") >= 0;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Art/KayKit/KayKit_Skeletons_1.1_FREE/KayKit_Skeletons_1.1_FREE/characters/fbx/Skeleton_Warrior.fbx");
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(model);
            hero.transform.SetPositionAndRotation(player, Quaternion.Euler(0f, 60f, 0f));
            var torch = new GameObject("Tocha").AddComponent<Light>();
            torch.transform.SetParent(hero.transform, false);
            torch.transform.localPosition = PlayerTorch.LocalOffset;
            PlayerTorch.Configure(torch, settings, true);

            // Um segundo esqueleto na beira da luz.
            var other = (GameObject)PrefabUtility.InstantiatePrefab(model);
            other.transform.SetPositionAndRotation(player + new Vector3(5.5f, 0f, 3.5f), Quaternion.Euler(0f, 230f, 0f));

            if (styleH)
            {
                // Estilo H: personagens próprios (mercenário e esqueleto), pedra própria, hachura e cor.
                ReplaceModel(hero, "Assets/_Project/Art/Models/Characters/SK_Mercenary.fbx", "Assets/_Project/Art/Models/Characters/M_SK_Mercenary.mat");
                ReplaceModel(other, "Assets/_Project/Art/Models/Characters/SK_SkeletonSoldier.fbx", "Assets/_Project/Art/Models/Characters/M_SK_SkeletonSoldier.mat");
                torch.transform.localPosition = PlayerTorch.LocalOffset + new Vector3(0.3f, 0.7f, 0f); // acima da cabeça do mercenário (mais alto)
                StyleHBuilder.ApplyToDungeon(root);
                StyleHBuilder.ApplyMood();
                StyleHBuilder.ApplyToCharacter(hero.transform.GetChild(hero.transform.childCount - 1).gameObject);
                StyleHBuilder.ApplyToCharacter(other.transform.GetChild(other.transform.childCount - 1).gameObject);
                var brute = AssetDatabase.LoadAssetAtPath<GameObject>(BossAssetBuilder.BrutePrefab);
                if (brute != null)
                {
                    var b = (GameObject)PrefabUtility.InstantiatePrefab(brute);
                    b.transform.SetPositionAndRotation(player + new Vector3(-4.5f, 0f, 5f), Quaternion.Euler(0f, 150f, 0f));
                    StyleHBuilder.ApplyToCharacter(b, 0.025f);
                }
            }

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            MoodBuilder.SetupCamera(cam);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            Quaternion rot = Quaternion.Euler(settings.Pitch, settings.Yaw, 0f);
            camGo.transform.SetPositionAndRotation(player + Vector3.up - rot * Vector3.forward * settings.Distance, rot);

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "img"));
            Directory.CreateDirectory(dir);
            int o = Array.IndexOf(args, "-out");
            string path = Path.Combine(dir, o >= 0 && o + 1 < args.Length ? args[o + 1] : "clima-camera.png");
            Render(cam, path);
            Debug.Log($"[Captura] clima seed={seed} distancia={settings.Distance} fov={settings.FieldOfView} inclinacao={settings.Pitch} -> {path}");
        }

        /// <summary>
        /// Captura de esqueletos na sala de Combate, no escuro, com um guerreiro preparando o golpe (aviso vermelho).
        /// Linha de comando: -executeMethod Game.Editor.DungeonPreview.CaptureSkeletons [-seed N]
        /// </summary>
        [MenuItem("Down to the Bones/Fase 0/Capturar esqueletos (Docs/img)")]
        public static void CaptureSkeletons()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-seed");
            int seed = i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int s) ? s : 42;

            var library = AssetDatabase.LoadAssetAtPath<RoomLibrary>(RoomPrefabBuilder.LibraryPath);
            CameraSettings settings = MoodBuilder.LoadOrCreateCameraSettings();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            MoodBuilder.ApplyLighting(sun);
            MoodBuilder.CreateVolume();

            DungeonLayout layout = DungeonGenerator.Generate(seed);
            DungeonAssembler.Build(layout, library);
            PlacedRoom combat = layout.Rooms[layout.IndexOf(RoomType.Combat)];
            Vector3 origin = new Vector3(combat.X * RoomCatalog.CellSize, 0f, combat.Y * RoomCatalog.CellSize);
            Vector3 player = origin + new Vector3(6f, 0f, 4f);

            var heroModel = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Art/KayKit/KayKit_Skeletons_1.1_FREE/KayKit_Skeletons_1.1_FREE/characters/fbx/Skeleton_Warrior.fbx");
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(heroModel);
            hero.transform.SetPositionAndRotation(player, Quaternion.Euler(0f, 40f, 0f));
            var torch = new GameObject("Tocha").AddComponent<Light>();
            torch.transform.SetParent(hero.transform, false);
            torch.transform.localPosition = PlayerTorch.LocalOffset;
            PlayerTorch.Configure(torch, settings, true);

            var warrior = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabBuilder.Folder + "/Skeleton_Warrior_Enemy.prefab");
            var archer = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabBuilder.Folder + "/Skeleton_Archer.prefab");
            GameObject attacker = Place(warrior, player + new Vector3(1.6f, 0f, 1.6f), player);
            Place(warrior, player + new Vector3(-3.5f, 0f, 2.5f), player);
            Place(archer, player + new Vector3(4.5f, 0f, 6f), player);

            // Aviso de golpe do guerreiro mais perto (no jogo aparece durante a preparação).
            var telegraph = new GameObject("Aviso de golpe");
            telegraph.transform.SetParent(attacker.transform, false);
            telegraph.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            MonsterSettings.Stats stats = MonsterPrefabBuilder.LoadOrCreateSettings().Warrior;
            telegraph.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Sector(stats.AttackRange + 0.3f, stats.AttackArcDegrees, 24);
            telegraph.AddComponent<MeshRenderer>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Telegraph.mat");

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            MoodBuilder.SetupCamera(cam);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            Quaternion rot = Quaternion.Euler(settings.Pitch, settings.Yaw, 0f);
            Vector3 focus = player + new Vector3(0.5f, 0f, 2f);
            camGo.transform.SetPositionAndRotation(focus + Vector3.up - rot * Vector3.forward * settings.Distance, rot);

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "img"));
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "esqueletos.png");
            Render(cam, path);
            Debug.Log($"[Captura] esqueletos seed={seed} -> {path}");
        }

        /// <summary>
        /// Captura da sala de Saída: jogador no portal, itens no chão e a mochila de um jogador morto.
        /// Linha de comando: -executeMethod Game.Editor.DungeonPreview.CaptureExtraction [-seed N]
        /// </summary>
        [MenuItem("Down to the Bones/Fase 0/Capturar extração (Docs/img)")]
        public static void CaptureExtraction()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-seed");
            int seed = i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int s) ? s : 42;

            var library = AssetDatabase.LoadAssetAtPath<RoomLibrary>(RoomPrefabBuilder.LibraryPath);
            CameraSettings settings = MoodBuilder.LoadOrCreateCameraSettings();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            MoodBuilder.ApplyLighting(sun);
            MoodBuilder.CreateVolume();

            DungeonLayout layout = DungeonGenerator.Generate(seed);
            GameObject root = DungeonAssembler.Build(layout, library);
            Vector3 portal = DungeonAssembler.Markers(root, MarkerKind.ExtractionPortal)[0].transform.position;
            portal.y = 0f;

            var heroModel = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Art/KayKit/KayKit_Skeletons_1.1_FREE/KayKit_Skeletons_1.1_FREE/characters/fbx/Skeleton_Warrior.fbx");
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(heroModel);
            hero.transform.SetPositionAndRotation(portal, Quaternion.Euler(0f, 200f, 0f));
            var torch = new GameObject("Tocha").AddComponent<Light>();
            torch.transform.SetParent(hero.transform, false);
            torch.transform.localPosition = PlayerTorch.LocalOffset;
            PlayerTorch.Configure(torch, settings, true);

            var drop = AssetDatabase.LoadAssetAtPath<GameObject>(RunPrefabBuilder.Folder + "/LootDrop.prefab");
            string[] shown = { "Ouro", "Cristal", "Ferro", "Osso", "Chave", "Mochila" };
            Vector3[] offsets =
            {
                new(-2.2f, 0f, -1.2f), new(-1.4f, 0f, -2.2f), new(2.3f, 0f, -1.6f), new(1.6f, 0f, -2.6f), new(-2.8f, 0f, 0.6f), new(3.2f, 0f, 1.2f),
            };
            for (int k = 0; k < shown.Length; k++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(drop);
                go.transform.position = portal + offsets[k];
                foreach (Transform child in go.transform) child.gameObject.SetActive(child.name == shown[k]);
            }

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            MoodBuilder.SetupCamera(cam);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            Quaternion rot = Quaternion.Euler(settings.Pitch, settings.Yaw, 0f);
            camGo.transform.SetPositionAndRotation(portal + Vector3.up - rot * Vector3.forward * (settings.Distance * 0.8f), rot);

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "img"));
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "extracao.png");
            Render(cam, path);
            Debug.Log($"[Captura] extracao seed={seed} -> {path}");
        }

        /// <summary>
        /// Captura das animações: 6 esqueletos, cada um parado num quadro de um clipe (parado, andar, golpe, magia,
        /// dano, morte). -executeMethod Game.Editor.DungeonPreview.CaptureAnimations
        /// </summary>
        [MenuItem("Down to the Bones/Fase 0/Capturar animações (Docs/img)")]
        public static void CaptureAnimations()
        {
            var library = AssetDatabase.LoadAssetAtPath<RoomLibrary>(RoomPrefabBuilder.LibraryPath);
            CameraSettings settings = MoodBuilder.LoadOrCreateCameraSettings();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            MoodBuilder.ApplyLighting(sun);
            MoodBuilder.CreateVolume();
            DungeonLayout layout = DungeonGenerator.Generate(42);
            DungeonAssembler.Build(layout, library);
            PlacedRoom combat = layout.Rooms[layout.IndexOf(RoomType.Combat)];
            Vector3 origin = new Vector3(combat.X * RoomCatalog.CellSize, 0f, combat.Y * RoomCatalog.CellSize) + new Vector3(3f, 0f, 2.5f);

            const string rig = "Assets/_Project/Art/KayKit/KayKit_Skeletons_1.1_FREE/KayKit_Skeletons_1.1_FREE/Animations/fbx/Rig_Medium/";
            (string fbx, string clip, float t)[] poses =
            {
                ("Rig_Medium_General", "Idle_A", 0.3f), ("Rig_Medium_MovementBasic", "Walking_A", 0.3f),
                ("Rig_Medium_General", "Use_Item", 0.55f), ("Rig_Medium_General", "Throw", 0.6f),
                ("Rig_Medium_General", "Hit_A", 0.2f), ("Rig_Medium_General", "Death_A", 0.79f),
            };
            // Duas fileiras: esqueleto inimigo (frente) e o jogador (atrás). Clipes humanoides: amostra pelo Animator.
            var warrior = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabBuilder.Folder + "/Skeleton_Warrior_Enemy.prefab");
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            // todas as amostras num bloco só: cada BeginSampling desfaz o que o anterior posou
            var todo = new System.Collections.Generic.List<(GameObject go, AnimationClip clip, float t)>();
            for (int row = 0; row < 2; row++)
            for (int k = 0; k < poses.Length; k++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(row == 0 ? warrior : player);
                go.transform.SetPositionAndRotation(origin + new Vector3(k * 1.9f, 0f, 4f + row * 2.2f), Quaternion.Euler(0f, 200f, 0f));
                AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(rig + poses[k].fbx + ".fbx").OfType<AnimationClip>()
                    .FirstOrDefault(c => c.name == poses[k].clip);
                Transform visual = go.transform.Find("Visual");
                Animator animator = visual != null ? visual.GetComponent<Animator>() : null;
                if (clip == null || animator == null) continue;
                todo.Add((animator.gameObject, clip, poses[k].t));
            }
            if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            foreach (var smp in todo) AnimationMode.SampleAnimationClip(smp.go, smp.clip, smp.t);
            AnimationMode.EndSampling();
            var lightGo = new GameObject("Luz");
            lightGo.transform.position = origin + new Vector3(4.75f, 4f, 2f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 14f;
            light.intensity = 6f;
            light.color = PlayerTorch.TorchColor;

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            MoodBuilder.SetupCamera(cam);
            Quaternion rot = Quaternion.Euler(30f, 0f, 0f);
            camGo.transform.SetPositionAndRotation(origin + new Vector3(4.75f, 1f, 4f) - rot * Vector3.forward * 10f, rot);
            cam.fieldOfView = 40f;
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "img", "animacoes.png"));
            Render(cam, path);
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            Debug.Log($"[Captura] animacoes -> {path}");
        }

        private static GameObject Place(GameObject prefab, Vector3 position, Vector3 lookAt)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Vector3 to = lookAt - position;
            to.y = 0f;
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(to));
            return go;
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

        internal static void Render(Camera cam, string path)
        {
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render(); // primeira passada: envia à GPU as texturas recém-importadas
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

        /// <summary>Põe outro modelo como filho no lugar dos visuais (mantém luz e posição do objeto).</summary>
        private static void ReplaceModel(GameObject go, string fbx, string mat)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var m = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (m == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(m, go.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            var material = AssetDatabase.LoadAssetAtPath<Material>(mat);
            if (material != null)
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
        }
    }
}

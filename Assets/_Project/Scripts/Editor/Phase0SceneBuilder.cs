using System.IO;
using FishNet.Component.Spawning;
using FishNet.Component.Transforming.Beta;
using FishNet.Object;
using Game.Client;
using Game.Net;
using Game.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Monta a cena de teste da Fase 0 sem trabalho manual no editor.
    /// Menu: Down to the Bones > Fase 0 > Montar cena de teste.
    /// Também pode rodar pela linha de comando: -executeMethod Game.Editor.Phase0SceneBuilder.BuildAll
    /// </summary>
    public static class Phase0SceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Dungeon.unity";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string NetworkManagerPrefabPath = "Assets/FishNet/Demos/Prefabs/NetworkManager.prefab";
        private const string HudPrefabPath = "Assets/FishNet/Demos/Prefabs/NetworkHudCanvas.prefab";
        private const string PlayerModelPath = "Assets/_Project/Art/Models/Characters/SK_Mercenary.fbx";
        private const string PlayerAlbedoPath = "Assets/_Project/Art/Models/Characters/SK_Mercenary_albedo.png";

        private const string CombatSettingsPath = "Assets/_Project/Data/CombatSettings.asset";
        private const string SwingMaterialPath = "Assets/_Project/Art/Materials/SwingArc.mat";
        private const string ShieldMaterialPath = "Assets/_Project/Art/Materials/ShieldIndicator.mat";

        private const string MagicSettingsPath = "Assets/_Project/Data/MagicSettings.asset";

        private static MagicSettings LoadOrCreateMagicSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<MagicSettings>(MagicSettingsPath);
            if (settings != null) return settings; // mantém números ajustados à mão
            EnsureFolder(Path.GetDirectoryName(MagicSettingsPath));
            settings = ScriptableObject.CreateInstance<MagicSettings>();
            AssetDatabase.CreateAsset(settings, MagicSettingsPath);
            return settings;
        }

        /// <summary>Efeitos das magias e HUD do jogador local (tarefa 7).</summary>
        private static void AddMagicFeedback()
        {
            var go = new GameObject("MagicFeedback");
            var fx = go.AddComponent<MagicFeedback>();
            const string dir = "Assets/_Project/Art/Materials/";
            SetProperty(fx, "_staffMaterial", p => p.objectReferenceValue = LoadOrCreateMaterial(dir + "StaffBolt.mat", new Color(0.75f, 0.45f, 1f, 1f)));
            SetProperty(fx, "_fireballMaterial", p => p.objectReferenceValue = LoadOrCreateMaterial(dir + "Fireball.mat", new Color(1f, 0.45f, 0.1f, 1f)));
            SetProperty(fx, "_explosionMaterial", p => p.objectReferenceValue = LoadOrCreateMaterial(dir + "Explosion.mat", new Color(1f, 0.4f, 0.1f, 0.45f)));
            SetProperty(fx, "_frostMaterial", p => p.objectReferenceValue = LoadOrCreateMaterial(dir + "FrostCone.mat", new Color(0.4f, 0.8f, 1f, 0.45f)));
            SetProperty(fx, "_arrowMaterial", p => p.objectReferenceValue = LoadOrCreateMaterial(dir + "Arrow.mat", new Color(0.9f, 0.85f, 0.7f, 1f)));
            go.AddComponent<CombatHud>();
            go.AddComponent<InventoryScreen>(); // Tab/I, janela de saque e barra de habilidades (Etapa A)
            var runHud = go.AddComponent<RunHud>();
            SetProperty(runHud, "_loot", p => p.objectReferenceValue = RunPrefabBuilder.LoadOrCreateLoot());
            SetProperty(runHud, "_match", p => p.objectReferenceValue = RunPrefabBuilder.LoadOrCreateMatch());
            go.AddComponent<TuningPanel>();
            go.AddComponent<MainMenu>();
            go.AddComponent<FloorEventView>();
            var feel = go.AddComponent<CombatFeel>();
            SetProperty(feel, "_particleMaterial", p => p.objectReferenceValue = RunPrefabBuilder.SparkMaterial());
        }

        private static CombatSettings LoadOrCreateCombatSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CombatSettings>(CombatSettingsPath);
            if (settings != null) return settings; // mantém números ajustados à mão
            EnsureFolder(Path.GetDirectoryName(CombatSettingsPath));
            settings = ScriptableObject.CreateInstance<CombatSettings>();
            AssetDatabase.CreateAsset(settings, CombatSettingsPath);
            return settings;
        }

        /// <summary>Material translúcido simples (Sprites/Default funciona no URP e entra no build por ser asset).</summary>
        private static Material LoadOrCreateMaterial(string path, Color color)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                EnsureFolder(Path.GetDirectoryName(path));
                material = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        [MenuItem("Down to the Bones/Fase 0/Montar cena de teste")]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Montar cena de teste",
                    "A cena Dungeon e o prefab Player já existem e serão recriados. Continuar?", "Recriar", "Cancelar"))
                return;

            RoomLibrary rooms = RoomPrefabBuilder.BuildAll();
            NetworkObject player = BuildPlayerPrefab();
            BuildScene(player, rooms);
            StyleHBuilder.ApplyToGame();
            Debug.Log("[Fase 0] Cena Dungeon e prefab Player prontos.");
        }

        private static NetworkObject BuildPlayerPrefab()
        {
            EnsureFolder(Path.GetDirectoryName(PlayerPrefabPath));

            var root = new GameObject("Player");
            var controller = root.AddComponent<CharacterController>();
            controller.center = new Vector3(0f, 1f, 0f);
            controller.height = 2f;
            controller.radius = 0.4f;

            // Predição (tarefa 4): sem NetworkTransform. O estado vem do Replicate/Reconcile do PlayerMotor.
            var netObject = root.AddComponent<NetworkObject>();
            root.AddComponent<PlayerMotor>();

            GameObject visual;
            AnimationBuilder.EnsureHumanoid(PlayerModelPath);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPath);
            if (model != null)
            {
                visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                AnimationBuilder.ApplyAlbedo(visual, PlayerAlbedoPath);
            }
            else
            {
                Debug.LogWarning($"[Fase 0] Modelo não encontrado em {PlayerModelPath}. Usando cápsula.");
                visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.DestroyImmediate(visual.GetComponent<Collider>());
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = new Vector3(0f, 1f, 0f);
            }
            visual.name = "Visual";

            // Suaviza só o visual entre ticks e nas correções do servidor; a raiz (física) salta para o valor certo.
            var smoother = visual.AddComponent<NetworkTickSmoother>();
            SetProperty(smoother, "_initializationSettings.TargetTransform", p => p.objectReferenceValue = root.transform);

            SetProperty(netObject, "_enablePrediction", p => p.boolValue = true);
            SetProperty(netObject, "_predictionType", p => p.enumValueIndex = 0); // Other (CharacterController)
            SetProperty(netObject, "_enableStateForwarding", p => p.boolValue = true);

            // Combate (tarefa 6): números no asset de dados, vida no servidor e feedback visual provisório.
            var motor = root.GetComponent<PlayerMotor>();
            SetProperty(motor, "_combat", p => p.objectReferenceValue = LoadOrCreateCombatSettings());
            var health = root.AddComponent<PlayerHealth>();
            if (model != null) AnimationBuilder.Attach(visual, root.AddComponent<CharacterAnimation>(), motor, health, null); // animações KayKit

            // Magia (tarefa 7): mana e magias, números no asset de dados.
            var magic = root.AddComponent<PlayerMagic>();
            root.AddComponent<PlayerRun>(); // mochila, F e extração (tarefa 10)
            var equipment = root.AddComponent<PlayerEquipment>(); // equipamento e raridades (Etapa A)
            SetProperty(equipment, "_catalog", p => p.objectReferenceValue = ItemAssetBuilder.LoadOrCreateCatalog());
            root.AddComponent<PlayerTorch>(); // luz do personagem (só visual)
            SetProperty(magic, "_settings", p => p.objectReferenceValue = LoadOrCreateMagicSettings());

            GameObject shield = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(shield.GetComponent<Collider>());
            shield.name = "ShieldIndicator";
            shield.transform.SetParent(visual.transform, false);
            shield.transform.localPosition = new Vector3(0f, 1.1f, 0.55f);
            shield.transform.localScale = new Vector3(0.9f, 1.1f, 0.08f);
            shield.GetComponent<MeshRenderer>().sharedMaterial =
                LoadOrCreateMaterial(ShieldMaterialPath, new Color(0.3f, 0.6f, 1f, 0.55f));

            var feedback = root.AddComponent<PlayerFeedback>();
            SetProperty(feedback, "_motor", p => p.objectReferenceValue = motor);
            SetProperty(feedback, "_health", p => p.objectReferenceValue = health);
            SetProperty(feedback, "_magic", p => p.objectReferenceValue = magic);
            SetProperty(feedback, "_visual", p => p.objectReferenceValue = visual.transform);
            SetProperty(feedback, "_shieldIndicator", p => p.objectReferenceValue = shield);
            SetProperty(feedback, "_swingMaterial", p => p.objectReferenceValue =
                LoadOrCreateMaterial(SwingMaterialPath, new Color(1f, 0.85f, 0.3f, 0.45f)));

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<NetworkObject>();
        }

        private static void BuildScene(NetworkObject playerPrefab, RoomLibrary rooms)
        {
            EnsureFolder(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Câmera em perspectiva e clima escuro (etapa clima e câmera).
            Camera cam = Camera.main;
            if (cam != null)
            {
                MoodBuilder.SetupCamera(cam);
                var follow = cam.gameObject.AddComponent<DungeonCamera>();
                SetProperty(follow, "_settings", p => p.objectReferenceValue = MoodBuilder.LoadOrCreateCameraSettings());
            }

            // Sem chão fixo (tarefa 8): o andar é montado em tempo de execução pelo DungeonNetwork, a partir da seed.
            MoodBuilder.ApplyLighting(Object.FindAnyObjectByType<Light>());
            MoodBuilder.CreateVolume();

            var nmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkManagerPrefabPath);
            var nm = (GameObject)PrefabUtility.InstantiatePrefab(nmPrefab);
            nm.AddComponent<NetworkBootstrap>();
            var dungeon = nm.AddComponent<DungeonNetwork>();
            // Recarrega pelo caminho: a referência de antes da cena nova pode ter sido descarregada.
            rooms = AssetDatabase.LoadAssetAtPath<RoomLibrary>(RoomPrefabBuilder.LibraryPath);
            if (rooms == null) Debug.LogError("[Fase 0] RoomLibrary não encontrada.");
            SetProperty(dungeon, "_library", p => p.objectReferenceValue = rooms);

            // Esqueletos (tarefa 9): prefabs gerados aqui; o servidor faz nascer pelo MonsterDirector.
            Material telegraph = LoadOrCreateMaterial("Assets/_Project/Art/Materials/Telegraph.mat", new Color(1f, 0.15f, 0.1f, 0.45f));
            Monster warrior = MonsterPrefabBuilder.Build(MonsterKind.Warrior, LoadOrCreateCombatSettings(), LoadOrCreateMagicSettings(), telegraph);
            Monster archer = MonsterPrefabBuilder.Build(MonsterKind.Archer, LoadOrCreateCombatSettings(), LoadOrCreateMagicSettings(), telegraph);
            SetProperty(dungeon, "_warriorPrefab", p => p.objectReferenceValue = warrior);
            SetProperty(dungeon, "_archerPrefab", p => p.objectReferenceValue = archer);
            SetProperty(dungeon, "_monsterSettings", p => p.objectReferenceValue = MonsterPrefabBuilder.LoadOrCreateSettings());

            // Partida (tarefa 10): loot, porta trancada, espinhos, mochila e extração.
            LootDrop lootDrop = RunPrefabBuilder.BuildLootDrop();
            RunState runState = RunPrefabBuilder.BuildRunState();
            GameObject door = RunPrefabBuilder.BuildDoor();
            SetProperty(dungeon, "_lootSettings", p => p.objectReferenceValue = RunPrefabBuilder.LoadOrCreateLoot());
            SetProperty(dungeon, "_matchSettings", p => p.objectReferenceValue = RunPrefabBuilder.LoadOrCreateMatch());
            SetProperty(dungeon, "_lootDropPrefab", p => p.objectReferenceValue = lootDrop);
            SetProperty(dungeon, "_runStatePrefab", p => p.objectReferenceValue = runState);
            SetProperty(dungeon, "_itemCatalog", p => p.objectReferenceValue = ItemAssetBuilder.LoadOrCreateCatalog());
            SetProperty(dungeon, "_doorPrefab", p => p.objectReferenceValue = door);

            // Chefe duplo As Falsas Hidras: altar na sala de Combate, invocado com o Olho da Hidra.
            var bosses = BossAssetBuilder.BuildNetworkPrefabs(LoadOrCreateCombatSettings(), telegraph);
            SetProperty(dungeon, "_brutePrefab", p => p.objectReferenceValue = bosses.brute);
            SetProperty(dungeon, "_seerPrefab", p => p.objectReferenceValue = bosses.seer);
            SetProperty(dungeon, "_altarPrefab", p => p.objectReferenceValue = bosses.altar);

            var spawner = nm.GetComponent<PlayerSpawner>();
            spawner.SetPlayerPrefab(playerPrefab);
            spawner.Spawns = new[] { CreateSpawn("Spawn A", -2f), CreateSpawn("Spawn B", 2f) };
            PrefabUtility.RecordPrefabInstancePropertyModifications(spawner);

            var hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            if (hudPrefab != null) PrefabUtility.InstantiatePrefab(hudPrefab);

            AddMagicFeedback();


            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        private static Transform CreateSpawn(string name, float x)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, 0.1f, 0f);
            return go.transform;
        }

        private static void SetProperty(Object target, string path, System.Action<SerializedProperty> set)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(path);
            if (prop == null)
            {
                Debug.LogError($"[Fase 0] Campo '{path}' não encontrado em {target.GetType().Name}.");
                return;
            }
            set(prop);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

using System.IO;
using FishNet.Component.Spawning;
using FishNet.Component.Transforming;
using FishNet.Object;
using Game.Client;
using Game.Net;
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
        private const string PlayerModelPath =
            "Assets/_Project/Art/KayKit/KayKit_Skeletons_1.1_FREE/KayKit_Skeletons_1.1_FREE/characters/fbx/Skeleton_Warrior.fbx";

        [MenuItem("Down to the Bones/Fase 0/Montar cena de teste")]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Montar cena de teste",
                    "A cena Dungeon e o prefab Player já existem e serão recriados. Continuar?", "Recriar", "Cancelar"))
                return;

            NetworkObject player = BuildPlayerPrefab();
            BuildScene(player);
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

            root.AddComponent<NetworkObject>();

            var netTransform = root.AddComponent<NetworkTransform>();
            var so = new SerializedObject(netTransform);
            SerializedProperty clientAuth = so.FindProperty("_clientAuthoritative");
            if (clientAuth != null) clientAuth.boolValue = false; // quem move é o servidor
            else Debug.LogWarning("[Fase 0] Desmarque 'Client Authoritative' no NetworkTransform do Player.");
            so.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<PlayerMotor>();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPath);
            if (model != null)
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                visual.name = "Visual";
            }
            else
            {
                Debug.LogWarning($"[Fase 0] Modelo não encontrado em {PlayerModelPath}. Usando cápsula.");
                var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.DestroyImmediate(capsule.GetComponent<Collider>());
                capsule.transform.SetParent(root.transform, false);
                capsule.transform.localPosition = new Vector3(0f, 1f, 0f);
                capsule.name = "Visual";
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<NetworkObject>();
        }

        private static void BuildScene(NetworkObject playerPrefab)
        {
            EnsureFolder(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera cam = Camera.main;
            if (cam != null) cam.gameObject.AddComponent<IsometricCameraFollow>();

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(5f, 1f, 5f);

            var nmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkManagerPrefabPath);
            var nm = (GameObject)PrefabUtility.InstantiatePrefab(nmPrefab);
            nm.AddComponent<NetworkBootstrap>();

            var spawner = nm.GetComponent<PlayerSpawner>();
            spawner.SetPlayerPrefab(playerPrefab);
            spawner.Spawns = new[] { CreateSpawn("Spawn A", -2f), CreateSpawn("Spawn B", 2f) };
            PrefabUtility.RecordPrefabInstancePropertyModifications(spawner);

            var hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            if (hudPrefab != null) PrefabUtility.InstantiatePrefab(hudPrefab);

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

using System.IO;
using FishNet.Object;
using Game.Net;
using Game.Shared;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Tarefa 10: assets de dados da partida (LootSettings, MatchSettings) e prefabs de item no chão, estado da
    /// partida e porta trancada. Chamado pelo Phase0SceneBuilder.BuildAll.
    /// </summary>
    public static class RunPrefabBuilder
    {
        public const string Folder = "Assets/_Project/Prefabs/Run";
        public const string LootSettingsPath = "Assets/_Project/Data/LootSettings.asset";
        public const string MatchSettingsPath = "Assets/_Project/Data/MatchSettings.asset";
        private const string Materials = "Assets/_Project/Art/Materials/";

        public static LootSettings LoadOrCreateLoot() => LoadOrCreate<LootSettings>(LootSettingsPath);
        public static MatchSettings LoadOrCreateMatch() => LoadOrCreate<MatchSettings>(MatchSettingsPath);

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset; // mantém números ajustados à mão
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        public static LootDrop BuildLootDrop()
        {
            EnsureFolder(Folder);
            var root = new GameObject("LootDrop");
            root.AddComponent<NetworkObject>();
            var drop = root.AddComponent<LootDrop>();

            var visuals = new GameObject[LootSettings.ItemCount];
            visuals[(int)ItemId.Gold] = Model("coin_stack_small", root.transform, "Ouro", 0.8f);
            visuals[(int)ItemId.Bone] = Shape(PrimitiveType.Capsule, root.transform, "Osso", new Vector3(0.14f, 0.28f, 0.14f),
                Quaternion.Euler(0f, 0f, 90f), Flat("ItemBone.mat", new Color(0.92f, 0.88f, 0.78f)));
            visuals[(int)ItemId.Iron] = Shape(PrimitiveType.Cube, root.transform, "Ferro", new Vector3(0.36f, 0.14f, 0.22f),
                Quaternion.identity, Flat("ItemIron.mat", new Color(0.55f, 0.58f, 0.62f)));
            // Cristal: sem luz (material que não depende de iluminação), brilha um pouco no escuro.
            visuals[(int)ItemId.Crystal] = Shape(PrimitiveType.Cube, root.transform, "Cristal", new Vector3(0.22f, 0.3f, 0.22f),
                Quaternion.Euler(45f, 0f, 45f), Flat("ItemCrystal.mat", new Color(0.4f, 0.95f, 1f, 1f)));
            visuals[(int)ItemId.Key] = Model("key", root.transform, "Chave", 0.9f);
            visuals[(int)ItemId.Sigil] = Shape(PrimitiveType.Sphere, root.transform, "Olho da Hidra", new Vector3(0.3f, 0.3f, 0.3f),
                Quaternion.identity, Flat("ItemSigil.mat", new Color(0.95f, 0.12f, 0.08f, 1f)));
            foreach (GameObject v in visuals) v.transform.localPosition = new Vector3(0f, 0.35f, 0f);

            GameObject backpack = Model("trunk_small_A", root.transform, "Mochila", 1.4f);
            backpack.transform.localPosition = Vector3.zero;

            var so = new SerializedObject(drop);
            SerializedProperty list = so.FindProperty("_visuals");
            list.arraySize = visuals.Length;
            for (int i = 0; i < visuals.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = visuals[i];
            so.FindProperty("_backpackVisual").objectReferenceValue = backpack;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/LootDrop.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<LootDrop>();
        }

        public static RunState BuildRunState()
        {
            EnsureFolder(Folder);
            var root = new GameObject("RunState");
            root.AddComponent<NetworkObject>();
            root.AddComponent<RunState>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/RunState.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<RunState>();
        }

        /// <summary>Porta de madeira escura com fechadura dourada, 2 m de largura (o vão da porta), colisor da altura da parede.</summary>
        public static GameObject BuildDoor()
        {
            EnsureFolder(Folder);
            var root = new GameObject("LockedDoor");
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 2f, 0f);
            box.size = new Vector3(2.1f, 4f, 0.6f);

            GameObject visual = Shape(PrimitiveType.Cube, root.transform, "Visual", new Vector3(2f, 4f, 0.4f), Quaternion.identity,
                Lit("DoorWood.mat", new Color(0.32f, 0.2f, 0.12f)));
            visual.transform.localPosition = new Vector3(0f, 2f, 0f);
            GameObject lockPiece = Shape(PrimitiveType.Cube, root.transform, "Fechadura", new Vector3(0.3f, 0.35f, 0.55f), Quaternion.identity,
                Lit("DoorLock.mat", new Color(0.95f, 0.75f, 0.25f)));
            lockPiece.transform.localPosition = new Vector3(0f, 0.9f, 0f);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/LockedDoor.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject Model(string piece, Transform parent, string name, float scale)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(KayKitProbe.DungeonFbx + piece + ".fbx");
            GameObject go = model != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(model, parent)
                : Shape(PrimitiveType.Cube, parent, name, Vector3.one * 0.3f, Quaternion.identity, null);
            go.name = name;
            go.transform.localScale = Vector3.one * scale;
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            return go;
        }

        private static GameObject Shape(PrimitiveType type, Transform parent, string name, Vector3 scale, Quaternion rotation, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            go.transform.localRotation = rotation;
            if (material != null) go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>Material com luz (URP Lit): só aparece onde a tocha ilumina.</summary>
        private static Material Lit(string file, Color color)
        {
            string path = Materials + file;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                EnsureFolder(Path.GetDirectoryName(path));
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Material das faíscas de acerto (partículas, cor vem da partícula).</summary>
        public static Material SparkMaterial() => Flat("Spark.mat", Color.white);

        private static Material Flat(string file, Color color)
        {
            string path = Materials + file;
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

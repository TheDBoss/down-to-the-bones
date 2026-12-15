using System.IO;
using FishNet.Component.Transforming;
using FishNet.Object;
using Game.Client;
using Game.Net;
using Game.Shared;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Gera os prefabs dos esqueletos (Assets/_Project/Prefabs/Monsters): NetworkObject, NetworkTransform do servidor,
    /// colisor (gatilho, não empurra jogadores), Monster, modelo KayKit com arma e MonsterFeedback.
    /// Chamado pelo Phase0SceneBuilder.BuildAll.
    /// </summary>
    public static class MonsterPrefabBuilder
    {
        public const string Folder = "Assets/_Project/Prefabs/Monsters";
        public const string SettingsPath = "Assets/_Project/Data/MonsterSettings.asset";
        private const string Characters = "Assets/_Project/Art/KayKit/KayKit_Skeletons_1.1_FREE/KayKit_Skeletons_1.1_FREE/characters/fbx/";
        // Esqueleto soldado próprio (concept FLUX -> TripoSG + Hunyuan Paint -> bake_lowpoly -> rig_humanoid).
        private const string OwnSkeleton = "Assets/_Project/Art/Models/Characters/SK_SkeletonSoldier.fbx";
        private const string OwnSkeletonAlbedo = "Assets/_Project/Art/Models/Characters/SK_SkeletonSoldier_albedo.png";
        private const string Weapons = "Assets/_Project/Art/KayKit/KayKit_Skeletons_1.1_FREE/KayKit_Skeletons_1.1_FREE/assets/fbx(unity)/";

        public static MonsterSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<MonsterSettings>(SettingsPath);
            if (settings != null) return settings;
            settings = ScriptableObject.CreateInstance<MonsterSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            return settings;
        }

        public static Monster Build(MonsterKind kind, CombatSettings combat, MagicSettings magic, Material telegraph)
        {
            EnsureFolder(Folder);
            bool archer = kind == MonsterKind.Archer;
            var root = new GameObject(archer ? "Skeleton_Archer" : "Skeleton_Warrior_Enemy");

            var netObject = root.AddComponent<NetworkObject>();
            var netTransform = root.AddComponent<NetworkTransform>();
            Set(netTransform, "_clientAuthoritative", p => p.boolValue = false);

            var collider = root.AddComponent<CapsuleCollider>();
            collider.isTrigger = true; // projéteis e golpes usam a posição; jogadores atravessam (sem briga com a predição)
            collider.center = new Vector3(0f, 1f, 0f);
            collider.height = 2f;
            collider.radius = 0.4f;

            var monster = root.AddComponent<Monster>();
            Set(monster, "_kind", p => p.enumValueIndex = (int)kind);
            Set(monster, "_settings", p => p.objectReferenceValue = LoadOrCreateSettings());
            Set(monster, "_combat", p => p.objectReferenceValue = combat);
            Set(monster, "_magic", p => p.objectReferenceValue = magic);

            // Modelo: Minion (guerreiro inimigo, diferente do Warrior dos jogadores) e Rogue com besta (arqueiro).
            string modelPath = archer ? Characters + "Skeleton_Rogue.fbx" : OwnSkeleton;
            AnimationBuilder.EnsureHumanoid(modelPath);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            GameObject visual = model != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform)
                : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            if (model == null)
            {
                Object.DestroyImmediate(visual.GetComponent<Collider>());
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.up;
            }
            visual.name = "Visual";
            if (model != null && !archer) AnimationBuilder.ApplyAlbedo(visual, OwnSkeletonAlbedo);
            if (model != null) AnimationBuilder.Attach(visual, root.AddComponent<CharacterAnimation>(), null, null, monster);
            AttachWeapon(visual.transform, archer ? "Skeleton_Crossbow" : "Skeleton_Blade");

            var feedback = root.AddComponent<MonsterFeedback>();
            Set(feedback, "_monster", p => p.objectReferenceValue = monster);
            Set(feedback, "_visual", p => p.objectReferenceValue = visual.transform);
            Set(feedback, "_telegraphMaterial", p => p.objectReferenceValue = telegraph);

            string path = $"{Folder}/{root.name}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<Monster>();
        }

        /// <summary>Põe a arma no "handslot" direito do esqueleto, se o rig tiver; senão, perto da mão.</summary>
        private static void AttachWeapon(Transform visual, string weaponName)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<GameObject>(Weapons + weaponName + ".fbx");
            if (weapon == null) return;
            Transform slot = FindDeep(visual, "handslot.r") ?? FindDeep(visual, "hand.r");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(weapon, slot != null ? slot : visual);
            go.name = "Arma";
            if (slot == null)
            {
                go.transform.localPosition = new Vector3(0.45f, 1f, 0.2f);
                Debug.LogWarning($"[Monstros] Sem handslot no modelo; {weaponName} posicionada à mão.");
            }
            else
            {
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
            }
        }

        private static Transform FindDeep(Transform t, string nameContains)
        {
            if (t.name.ToLowerInvariant().Contains(nameContains)) return t;
            foreach (Transform child in t)
            {
                Transform found = FindDeep(child, nameContains);
                if (found != null) return found;
            }
            return null;
        }

        private static void Set(Object target, string path, System.Action<SerializedProperty> set)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(path);
            if (prop == null)
            {
                Debug.LogError($"[Monstros] Campo '{path}' não encontrado em {target.GetType().Name}.");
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

using System.IO;
using System.Linq;
using Game.Client;
using Game.Shared;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Arte do chefe duplo As Falsas Hidras: importação (rig genérico com clipes), material com cor e normal,
    /// AnimatorController com um gatilho por clipe e prefab só visual (a lógica do chefe ainda não existe).
    /// Rig e clipes vêm de Tools/Blender/rig_creature.py e Tools/Blender/anim_brute.py.
    /// </summary>
    public static class BossAssetBuilder
    {
        private const string Folder = "Assets/_Project/Art/Models/Bosses/";
        public const string BruteFbx = Folder + "SK_FalseHydra_Brute.fbx";
        public const string BrutePrefab = "Assets/_Project/Prefabs/Monsters/Boss_FalseHydra_Brute_Visual.prefab";
        private const string BruteController = "Assets/_Project/Art/Animation/FalseHydra_Brute.controller";

        public const string SeerFbx = Folder + "SK_FalseHydra_Seer.fbx";
        public const string SeerPrefab = "Assets/_Project/Prefabs/Monsters/Boss_FalseHydra_Seer_Visual.prefab";
        private const string SeerController = "Assets/_Project/Art/Animation/FalseHydra_Seer.controller";

        [MenuItem("Down to the Bones/Chefes/Montar Falsas Hidras")]
        public static void BuildAll()
        {
            BuildBrute();
            BuildSeer();
        }

        public static GameObject BuildBrute() =>
            BuildBoss(BruteFbx, BrutePrefab, BruteController, "Boss_FalseHydra_Brute_Visual", 0.3f);

        /// <summary>Vidente: Chant e Channel ficam em laço até outro gatilho (ou o gatilho Idle).</summary>
        public static GameObject BuildSeer() =>
            BuildBoss(SeerFbx, SeerPrefab, SeerController, "Boss_FalseHydra_Seer_Visual", 0.3f, "Chant", "Channel");

        private static GameObject BuildBoss(string fbx, string prefabPath, string controllerPath, string name, float smoothness, params string[] loops)
        {
            SetupImporter(fbx, new[] { "Idle" }.Concat(loops).ToArray());
            Material mat = BuildMaterial(fbx.Substring(0, fbx.Length - 4), smoothness);
            RuntimeAnimatorController ctrl = BuildController(fbx, controllerPath, "Idle", "Death", loops);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var root = new GameObject(name);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            visual.name = "Visual";
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>()) r.sharedMaterials = new[] { mat };
            Animator animator = visual.GetComponent<Animator>() ?? visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = ctrl;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            Directory.CreateDirectory(Path.GetDirectoryName(prefabPath));
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[Chefes] {name}: {AnimationClips(fbx).Length} clipes -> {prefabPath}");
            return prefab;
        }

        /// <summary>Rig genérico (não humanoide), avatar do próprio modelo, sem materiais do FBX, Idle em laço.</summary>
        private static void SetupImporter(string fbx, params string[] loops)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
            bool changed = imp.animationType != ModelImporterAnimationType.Generic
                           || imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                           || imp.materialImportMode != ModelImporterMaterialImportMode.None;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importAnimation = true;
            if (changed) imp.SaveAndReimport();

            ModelImporterClipAnimation[] clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
            foreach (ModelImporterClipAnimation c in clips)
            {
                c.name = ShortName(c.name);
                c.loopTime = loops.Contains(c.name);
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
        }

        /// <summary>"Rig_brute|Idle" (nome do Blender) vira "Idle".</summary>
        private static string ShortName(string n) => n.Contains("|") ? n.Substring(n.LastIndexOf('|') + 1) : n;

        private static AnimationClip[] AnimationClips(string fbx) =>
            AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();

        private static Material BuildMaterial(string basePath, float smoothness)
        {
            string normalPath = basePath + "_normal.png";
            var nimp = (TextureImporter)AssetImporter.GetAtPath(normalPath);
            if (nimp != null && nimp.textureType != TextureImporterType.NormalMap)
            {
                nimp.textureType = TextureImporterType.NormalMap;
                nimp.SaveAndReimport();
            }
            string dir = Path.GetDirectoryName(basePath).Replace('\\', '/');
            string matPath = $"{dir}/M_{Path.GetFileName(basePath)}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath + "_albedo.png"));
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Estado padrão em laço; cada outro clipe é um gatilho com o mesmo nome e volta ao padrão (menos o final).</summary>
        private static RuntimeAnimatorController BuildController(string fbx, string path, string idle, string final, params string[] loops)
        {
            AssetDatabase.DeleteAsset(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimationClip[] clips = AnimationClips(fbx);
            AnimatorState idleState = sm.AddState(idle);
            idleState.motion = clips.FirstOrDefault(c => c.name == idle);
            sm.defaultState = idleState;
            if (loops.Length > 0)
            {
                // laços (canto, canalizar) só saem por outro gatilho; o gatilho Idle volta ao repouso
                ctrl.AddParameter(idle, AnimatorControllerParameterType.Trigger);
                AnimatorStateTransition toIdle = sm.AddAnyStateTransition(idleState);
                toIdle.AddCondition(AnimatorConditionMode.If, 0f, idle);
                toIdle.duration = 0.15f;
                toIdle.canTransitionToSelf = false;
            }
            foreach (AnimationClip clip in clips.Where(c => c.name != idle))
            {
                ctrl.AddParameter(clip.name, AnimatorControllerParameterType.Trigger);
                AnimatorState s = sm.AddState(clip.name);
                s.motion = clip;
                AnimatorStateTransition enter = sm.AddAnyStateTransition(s);
                enter.AddCondition(AnimatorConditionMode.If, 0f, clip.name);
                enter.duration = 0.08f;
                enter.canTransitionToSelf = false;
                if (clip.name == final || loops.Contains(clip.name)) continue;
                AnimatorStateTransition back = s.AddTransition(idleState);
                back.hasExitTime = true;
                back.exitTime = 0.95f;
                back.duration = 0.12f;
            }
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        // ------------------------------------------------------------------ captura

        [MenuItem("Down to the Bones/Chefes/Capturar Bruta (Docs/img)")]
        public static void CaptureBrute() =>
            Capture(BuildBrute(), BruteFbx, "hidra_bruta_poses.png", 1f,
                ("Idle", 1), ("Bite", 13), ("Jump_Slam", 22), ("Jump_Slam", 31), ("Strike_neck_R3", 11), ("Death", 40));

        [MenuItem("Down to the Bones/Chefes/Capturar Vidente (Docs/img)")]
        public static void CaptureSeer() =>
            Capture(BuildSeer(), SeerFbx, "hidra_vidente_poses.png", 1.25f,
                ("Idle", 1), ("Cast", 12), ("Cast", 18), ("Chant", 15), ("Channel", 20), ("Death", 32));

        /// <summary>Seis instâncias em grade 3x2, cada uma numa pose (quadro do Blender, 30 fps, a partir de 1).</summary>
        private static void Capture(GameObject prefab, string fbx, string file, float spread, params (string clip, int frame)[] poses)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            MoodBuilder.ApplyLighting(sun);
            MoodBuilder.CreateVolume();
            // palco limpo (chão escuro), para ver só a criatura
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = new Vector3(6f, 1f, 6f);
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.22f, 0.21f, 0.2f) };
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;
            Vector3 origin = Vector3.zero;

            AnimationClip[] clips = AnimationClips(fbx);
            Debug.Log("[Chefes] clipes: " + string.Join(", ", clips.Select(c => $"{c.name} {c.length * 30f + 1f:0}q")));
            if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
            var todo = new System.Collections.Generic.List<(GameObject go, AnimationClip clip, float t)>();
            for (int k = 0; k < poses.Length; k++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.SetPositionAndRotation(origin + new Vector3((k % 3) * 4.2f * spread, 0f, ((k / 3) * -4.5f + 4.5f) * spread), Quaternion.Euler(0f, 180f, 0f));
                Animator animator = go.GetComponentInChildren<Animator>();
                AnimationClip clip = clips.FirstOrDefault(c => c.name == poses[k].clip);
                if (clip == null)
                {
                    Debug.LogError($"[Chefes] Clipe {poses[k].clip} não achado. Clipes: {string.Join(", ", clips.Select(c => c.name))}");
                    continue;
                }
                // todas as amostras num bloco só: cada BeginSampling desfaz o que o anterior posou
                todo.Add((animator.gameObject, clip, (poses[k].frame - 1) / 30f));
            }
            AnimationMode.BeginSampling();
            foreach (var s in todo) AnimationMode.SampleAnimationClip(s.go, s.clip, s.t);
            AnimationMode.EndSampling();
            foreach (Vector3 off in new[] { new Vector3(0f, 4f, 2f * spread), new Vector3(8.4f * spread, 4f, 2f * spread), new Vector3(4.2f * spread, 4f, -3f * spread) })
            {
                var lg = new GameObject("Luz").AddComponent<Light>();
                lg.type = LightType.Point; lg.range = 12f; lg.intensity = 5f; lg.color = PlayerTorch.TorchColor;
                lg.transform.position = origin + off;
            }

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            MoodBuilder.SetupCamera(cam);
            Quaternion rot = Quaternion.Euler(40f, 0f, 0f);
            camGo.transform.SetPositionAndRotation(origin + new Vector3(4.2f * spread, 1.2f, 2.2f * spread) - rot * Vector3.forward * 17f * spread, rot);
            cam.fieldOfView = 40f;
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "img", file));
            DungeonPreview.Render(cam, path);
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            Debug.Log($"[Captura] {file} -> {path}");
        }
    }
}

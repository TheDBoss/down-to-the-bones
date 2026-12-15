using System.Linq;
using Game.Client;
using Game.Net;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// AnimatorController dos personagens KayKit (Rig_Medium): parado, andar e correr por velocidade, e golpe, magia,
    /// esquiva, dano e morte. Mesmo controller para jogador e esqueletos (o rig é o mesmo).
    /// O pacote gratuito não tem clipe de ataque com arma: o golpe usa "Use_Item" e a magia/tiro usa "Throw".
    /// </summary>
    public static class AnimationBuilder
    {
        public const string ControllerPath = "Assets/_Project/Art/Animation/Personagem.controller";
        private const string Rig = "Assets/_Project/Art/KayKit/KayKit_Skeletons_1.1_FREE/KayKit_Skeletons_1.1_FREE/Animations/fbx/Rig_Medium/";
        private const string General = Rig + "Rig_Medium_General.fbx";
        private const string Movement = Rig + "Rig_Medium_MovementBasic.fbx";

        private static RuntimeAnimatorController _cached;

        public static RuntimeAnimatorController Controller()
        {
            if (_cached != null) return _cached;
            EnsureHumanoid(General);
            EnsureHumanoid(Movement);
            SetLooping(General, "Idle_A");
            SetLooping(Movement, "Walking_A", "Running_A");

            AssetDatabase.DeleteAsset(ControllerPath);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ControllerPath));
            AssetDatabase.Refresh();
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            foreach (string t in new[] { "Attack", "Cast", "Hit", "Dodge" }) ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

            BlendTree tree;
            AnimatorState locomotion = ctrl.CreateBlendTreeInController("Locomocao", out tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip(General, "Idle_A"), 0f);
            tree.AddChild(Clip(Movement, "Walking_A"), 1.8f);
            tree.AddChild(Clip(Movement, "Running_A"), 5f);
            sm.defaultState = locomotion;

            AddAction(sm, locomotion, "Golpe", Clip(General, "Use_Item"), "Attack", 1.6f);
            AddAction(sm, locomotion, "Magia", Clip(General, "Throw"), "Cast", 1.4f);
            AddAction(sm, locomotion, "Dano", Clip(General, "Hit_A"), "Hit", 1.2f);
            AddAction(sm, locomotion, "Esquiva", Clip(Movement, "Jump_Start"), "Dodge", 1.6f);

            AnimatorState death = sm.AddState("Morte");
            death.motion = Clip(General, "Death_A");
            AnimatorStateTransition toDeath = sm.AddAnyStateTransition(death);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            toDeath.canTransitionToSelf = false;
            toDeath.duration = 0.1f;
            AnimatorStateTransition revive = death.AddTransition(locomotion);
            revive.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            revive.duration = 0.1f;

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            _cached = ctrl;
            return ctrl;
        }

        /// <summary>Põe Animator e CharacterAnimation no modelo (Visual) de um prefab em montagem.</summary>
        public static void Attach(GameObject visual, CharacterAnimation driverHost, PlayerMotor motor, PlayerHealth health, Monster monster)
        {
            Animator animator = visual.GetComponent<Animator>();
            if (animator == null) animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = Controller();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var so = new SerializedObject(driverHost);
            so.FindProperty("_animator").objectReferenceValue = animator;
            so.FindProperty("_motor").objectReferenceValue = motor;
            so.FindProperty("_health").objectReferenceValue = health;
            so.FindProperty("_monster").objectReferenceValue = monster;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddAction(AnimatorStateMachine sm, AnimatorState back, string name, AnimationClip clip, string trigger, float speed)
        {
            AnimatorState state = sm.AddState(name);
            state.motion = clip;
            state.speed = speed;
            AnimatorStateTransition enter = sm.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            enter.duration = 0.05f;
            enter.canTransitionToSelf = true;
            AnimatorStateTransition exit = state.AddTransition(back);
            exit.hasExitTime = true;
            exit.exitTime = 0.85f;
            exit.duration = 0.15f;
        }

        /// <summary>
        /// Importa o FBX como Humanoid (avatar do próprio modelo). Assim as animações do KayKit tocam em qualquer
        /// corpo com os mesmos nomes de ossos, inclusive os personagens próprios (Tools/Blender/rig_humanoid.py).
        /// </summary>
        public static void EnsureHumanoid(string fbx)
        {
            var importer = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[Anim] FBX não encontrado: {fbx}");
                return;
            }
            if (importer.animationType == ModelImporterAnimationType.Human
                && importer.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel) return;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
        }

        /// <summary>Material URP/Lit com a textura assada do personagem próprio (cor única, sem paleta do KayKit).</summary>
        public static void ApplyAlbedo(GameObject visual, string albedoPath)
        {
            string matPath = System.IO.Path.ChangeExtension(albedoPath, null).Replace("_albedo", "") + ".mat";
            matPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(matPath), "M_" + System.IO.Path.GetFileName(matPath)).Replace('\\', '/');
            var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, matPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath));
            material.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(material);
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>()) r.sharedMaterials = new[] { material };
        }

        private static AnimationClip Clip(string fbx, string name)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
            if (clip == null) Debug.LogError($"[Anim] Clipe {name} não encontrado em {fbx}");
            return clip;
        }

        private static void SetLooping(string fbx, params string[] names)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
            ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            bool changed = false;
            foreach (ModelImporterClipAnimation c in clips)
            {
                // Humanoide: a raiz fica presa (o movimento vem do PlayerMotor, não da animação).
                if (!c.lockRootRotation || !c.lockRootHeightY || !c.lockRootPositionXZ || !c.keepOriginalOrientation
                    || !c.keepOriginalPositionY || !c.keepOriginalPositionXZ)
                {
                    c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = c.keepOriginalPositionY = c.keepOriginalPositionXZ = true;
                    changed = true;
                }
                if (!names.Contains(c.name) || c.loopTime) continue;
                c.loopTime = true;
                changed = true;
            }
            if (!changed && importer.clipAnimations.Length > 0) return;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }
}

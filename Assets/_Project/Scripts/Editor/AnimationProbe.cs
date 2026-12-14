using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>Lista clipes de animação e rigs dos modelos KayKit (diagnóstico). -executeMethod Game.Editor.AnimationProbe.Run</summary>
    public static class AnimationProbe
    {
        public static void Run()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Project/Art/KayKit/KayKit_Skeletons_1.1_FREE" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
                Debug.Log($"[Anim] {path} rig={importer?.animationType} avatar={importer?.avatarSetup} clips={clips.Length}");
                foreach (AnimationClip c in clips)
                    Debug.Log($"[Anim]    {c.name} {c.length:F2}s loop={c.isLooping}");
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go != null && path.Contains("characters"))
                    Debug.Log($"[Anim]    root bones: {string.Join(",", go.GetComponentsInChildren<Transform>().Take(6).Select(t => t.name))} animator={go.GetComponent<Animator>() != null}");
            }
        }
    }
}

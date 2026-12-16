using System.IO;
using Game.Client;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Editor
{
    /// <summary>
    /// Clima escuro da masmorra: câmera em perspectiva, luz geral quase zero e pós-processamento leve.
    /// Usado pelo Phase0SceneBuilder (cena do jogo) e pelo DungeonPreview (capturas).
    /// </summary>
    public static class MoodBuilder
    {
        public const string CameraSettingsPath = "Assets/_Project/Data/CameraSettings.asset";
        public const string VolumeProfilePath = "Assets/_Project/Data/DungeonVolume.asset";

        public static CameraSettings LoadOrCreateCameraSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CameraSettings>(CameraSettingsPath);
            if (settings != null) return settings; // mantém valores salvos pelo painel F1 no editor
            settings = ScriptableObject.CreateInstance<CameraSettings>();
            AssetDatabase.CreateAsset(settings, CameraSettingsPath);
            return settings;
        }

        /// <summary>Câmera em perspectiva com fundo preto e pós-processamento ligado.</summary>
        public static void SetupCamera(Camera cam)
        {
            cam.orthographic = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            CameraSettings s = LoadOrCreateCameraSettings();
            cam.fieldOfView = s.FieldOfView;
            cam.transform.rotation = Quaternion.Euler(s.Pitch, s.Yaw, 0f);
            var data = cam.GetComponent<UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        }

        /// <summary>Ambiente azul-arroxeado (igual ao DungeonCamera.AmbientColor do jogo).</summary>
        public static Color AmbientColor => Game.Client.DungeonCamera.AmbientColor;

        /// <summary>Luz direcional quase apagada (azulada, de "lua") e ambiente plano bem escuro.</summary>
        public static void ApplyLighting(Light sun)
        {
            CameraSettings s = LoadOrCreateCameraSettings();
            if (sun != null)
            {
                sun.intensity = 0.06f;
                sun.color = new Color(0.55f, 0.65f, 1f);
                sun.shadows = LightShadows.None;
                sun.transform.rotation = Quaternion.Euler(60f, -30f, 0f);
            }
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = AmbientColor * s.Ambient;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0.2f;
            StyleHBuilder.ApplyFog();
        }

        /// <summary>Volume global: vinheta, bloom suave e sombras puxando para o azul.</summary>
        public static void CreateVolume()
        {
            var go = new GameObject("PosProcessamento");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = StyleHBuilder.Profile(); // estilo H (antes: LoadOrCreateProfile)
        }

        private static VolumeProfile LoadOrCreateProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null) return profile;

            Directory.CreateDirectory(Path.GetDirectoryName(VolumeProfilePath));
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.38f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(Color.black);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.65f);

            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.32f, 0.42f, 0.62f));
            split.highlights.Override(new Color(0.62f, 0.52f, 0.42f));
            split.balance.Override(-15f);

            var color = profile.Add<ColorAdjustments>(true);
            color.contrast.Override(12f);
            color.saturation.Override(-8f);

            foreach (VolumeComponent c in profile.components)
            {
                c.name = c.GetType().Name;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }
    }
}

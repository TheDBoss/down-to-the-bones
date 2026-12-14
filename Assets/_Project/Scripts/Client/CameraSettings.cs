using System.IO;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// Câmera e clima (luz) do cliente. Os valores padrão ficam em Assets/_Project/Data/CameraSettings.asset.
    /// O painel F1 mexe numa cópia em tempo de execução e pode salvar em JSON (ver <see cref="SavePath"/>);
    /// esse JSON, se existir, é carregado por cima do asset na próxima vez que o jogo abre.
    /// </summary>
    [CreateAssetMenu(menuName = "Down to the Bones/Camera Settings")]
    public class CameraSettings : ScriptableObject
    {
        [Header("Câmera (perspectiva)")]
        [Range(20f, 89f)] public float Pitch = 48.75f;
        [Range(0f, 360f)] public float Yaw = 0f;
        [Tooltip("Distância inicial da câmera até o personagem, em metros.")]
        public float Distance = 24f;
        public float DistanceMin = 16.75f;
        public float DistanceMax = 24f;
        [Range(15f, 75f)] public float FieldOfView = 33.5f;
        [Tooltip("Tempo de suavização do seguimento, em segundos.")]
        public float SmoothTime = 0.12f;
        [Tooltip("Metros por clique da rodinha.")]
        public float ZoomStep = 1.5f;

        [Header("Tocha do jogador")]
        public float TorchIntensity = 3.2f;
        public float TorchRange = 10f;
        [Range(0f, 0.5f)] public float TorchFlicker = 0.12f;

        [Header("Ambiente")]
        [Tooltip("Luz ambiente (0 = preto total).")]
        [Range(0f, 0.5f)] public float Ambient = 0.05f;

        public const string FileName = "clima-camera.json";
        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

        private static CameraSettings _active;

        /// <summary>Cópia em uso neste processo (asset + JSON salvo, se houver).</summary>
        public static CameraSettings Active => _active;

        public static CameraSettings Load(CameraSettings asset)
        {
            if (_active != null) return _active;
            _active = asset != null ? Instantiate(asset) : CreateInstance<CameraSettings>();
            _active.name = "CameraSettings (em uso)";
            if (File.Exists(SavePath))
            {
                try
                {
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(SavePath), _active);
                    Debug.Log($"[Câmera] Valores carregados de {SavePath}");
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[Câmera] Não deu para ler {SavePath}: {e.Message}");
                }
            }
            _active.Validate();
            return _active;
        }

        public void Validate()
        {
            DistanceMin = Mathf.Max(2f, DistanceMin);
            DistanceMax = Mathf.Max(DistanceMin, DistanceMax);
            Distance = Mathf.Clamp(Distance, DistanceMin, DistanceMax);
            SmoothTime = Mathf.Max(0f, SmoothTime);
            TorchRange = Mathf.Max(0.5f, TorchRange);
            TorchIntensity = Mathf.Max(0f, TorchIntensity);
        }

        /// <summary>Grava os valores atuais em JSON. No editor, grava também no asset de origem.</summary>
        public static string SaveActive(CameraSettings asset)
        {
            if (_active == null) return null;
            File.WriteAllText(SavePath, JsonUtility.ToJson(_active, true));
#if UNITY_EDITOR
            if (asset != null)
            {
                string assetName = asset.name;
                UnityEditor.EditorUtility.CopySerialized(_active, asset);
                asset.name = assetName;
                UnityEditor.EditorUtility.SetDirty(asset);
                UnityEditor.AssetDatabase.SaveAssets();
            }
#endif
            Debug.Log($"[Câmera] Valores salvos em {SavePath}");
            return SavePath;
        }
    }
}

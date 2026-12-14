using UnityEngine;

namespace Game.Shared
{
    /// <summary>Interação, espinhos, extração e partida. Asset em Assets/_Project/Data/MatchSettings.asset.</summary>
    [CreateAssetMenu(menuName = "Down to the Bones/Match Settings")]
    public class MatchSettings : ScriptableObject
    {
        [Header("Interação (tecla F)")]
        public float InteractRange = 2.2f;
        [Tooltip("Folga que o servidor aceita além do alcance, por causa do lag.")]
        public float InteractTolerance = 0.5f;
        [Tooltip("Itens soltos no chão são pegos sozinhos a esta distância.")]
        public float PickupRadius = 1.5f;

        [Header("Espinhos")]
        public float SpikeDownSeconds = 1.5f;
        public float SpikeWarningSeconds = 0.4f;
        public float SpikeUpSeconds = 0.8f;
        public int SpikeDamage = 20;

        [Header("Extração")]
        public float ExtractSeconds = 5f;
        public float PortalRadius = 1.6f;

        [Header("Partida")]
        [Tooltip("Limite da partida, em segundos (15 min).")]
        public float MatchLimitSeconds = 900f;
        [Tooltip("Tempo mostrando o resumo antes de gerar o andar novo.")]
        public float RestartDelaySeconds = 10f;

        private static MatchSettings _defaults;
        public static MatchSettings Defaults => _defaults != null ? _defaults : _defaults = CreateInstance<MatchSettings>();
    }
}

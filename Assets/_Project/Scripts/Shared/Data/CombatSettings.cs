using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Números de combate da Fase 0 (GDD). O asset fica em Assets/_Project/Data/CombatSettings.asset.
    /// Os valores padrão abaixo são os do GDD e também valem se o asset não estiver ligado.
    /// </summary>
    [CreateAssetMenu(menuName = "Down to the Bones/Combat Settings", fileName = "CombatSettings")]
    public class CombatSettings : ScriptableObject
    {
        [Header("Vida")]
        public int MaxHealth = 100;
        [Tooltip("Segundos morto antes de renascer.")]
        public float RespawnSeconds = 3f;

        [Header("Espada")]
        public int SwordDamage = 18;
        [Tooltip("Alcance em metros, do centro do atacante até a borda do alvo.")]
        public float SwordRange = 2f;
        [Tooltip("Abertura total do golpe na frente do atacante, em graus.")]
        public float SwordArcDegrees = 100f;
        [Tooltip("Segundos entre golpes.")]
        public float SwingIntervalSeconds = 0.45f;
        [Tooltip("Sem atacar por este tempo, o combo volta ao primeiro golpe.")]
        public float ComboResetSeconds = 0.8f;
        public int ComboLength = 3;

        [Header("Escudo")]
        [Range(0f, 1f)] public float BlockReduction = 0.7f;
        [Tooltip("Ângulo máximo entre a mira do defensor e a direção do atacante para o bloqueio valer.")]
        public float BlockFrontalAngle = 60f;
        [Range(0f, 1f)] public float BlockSpeedMultiplier = 0.5f;

        private static CombatSettings _defaults;

        /// <summary>Valores do GDD, para quando nenhum asset foi ligado.</summary>
        public static CombatSettings Defaults
        {
            get
            {
                if (_defaults == null) _defaults = CreateInstance<CombatSettings>();
                return _defaults;
            }
        }
    }
}

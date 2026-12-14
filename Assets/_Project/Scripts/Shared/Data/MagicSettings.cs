using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Números do cajado, das magias e da mana na Fase 0 (GDD).
    /// O asset fica em Assets/_Project/Data/MagicSettings.asset; os padrões abaixo valem sem o asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Down to the Bones/Magic Settings", fileName = "MagicSettings")]
    public class MagicSettings : ScriptableObject
    {
        [Header("Mana")]
        public float MaxMana = 100f;
        public float ManaRegenPerSecond = 5f;

        [Header("Troca de arma")]
        public float WeaponSwitchSeconds = 0.3f;

        [Header("Cajado (botão esquerdo)")]
        public int StaffDamage = 12;
        public float StaffIntervalSeconds = 0.6f;
        public float StaffRange = 12f;
        public float ProjectileSpeed = 18f;
        [Tooltip("Raio do projétil para colisão, em metros.")]
        public float ProjectileRadius = 0.25f;

        [Header("Bola de fogo (Q)")]
        public int FireballDamage = 40;
        public float FireballRadius = 3f;
        public float FireballMaxRange = 12f;
        public float FireballMana = 25f;
        public float FireballCooldownSeconds = 6f;

        [Header("Rajada de gelo (E)")]
        public int FrostDamage = 15;
        public float FrostRange = 6f;
        public float FrostAngleDegrees = 60f;
        [Range(0f, 1f)] public float FrostSlow = 0.4f;
        public float FrostSlowSeconds = 2f;
        public float FrostMana = 20f;
        public float FrostCooldownSeconds = 8f;

        [Header("Cura (R)")]
        public int HealAmount = 35;
        public float HealSeconds = 3f;
        public float HealMana = 30f;
        public float HealCooldownSeconds = 12f;

        private static MagicSettings _defaults;

        /// <summary>Valores do GDD, para quando nenhum asset foi ligado.</summary>
        public static MagicSettings Defaults
        {
            get
            {
                if (_defaults == null) _defaults = CreateInstance<MagicSettings>();
                return _defaults;
            }
        }

        public float ManaCost(Spell spell) => spell switch
        {
            Spell.Fireball => FireballMana,
            Spell.Frost => FrostMana,
            Spell.Heal => HealMana,
            _ => 0f,
        };

        public float CooldownSeconds(Spell spell) => spell switch
        {
            Spell.Fireball => FireballCooldownSeconds,
            Spell.Frost => FrostCooldownSeconds,
            Spell.Heal => HealCooldownSeconds,
            _ => 0f,
        };
    }
}

using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Números das habilidades de Q (armadura), E (Relíquia), Espaço (botas) e 1–5 (bolsa). Provisórios (Etapa A).
    /// A raridade alonga a duração (multiplicador de poder); a recarga não muda com a raridade, exceto a das botas.
    /// </summary>
    public static class AbilityRules
    {
        public const float ShadowStepsSeconds = 3f;
        public const float ShadowStepsCooldown = 18f;
        public const float ShadowStepsSpeed = 1.2f;

        public const float StoneSkinSeconds = 4f;
        public const float StoneSkinCooldown = 20f;
        public const float StoneSkinDamageTaken = 0.5f;

        public const float ShoutCooldown = 20f;
        public const float ShoutRadius = 6f;
        public const float ShoutSlowSeconds = 3f;

        public const float LanternSeconds = 8f;
        public const float LanternCooldown = 25f;
        public const float LanternRangeMultiplier = 2.2f;

        public const float BellSeconds = 5f;
        public const float BellCooldown = 25f;
        public const float BellRadius = 18f;

        /// <summary>Recarga comum entre consumíveis (evita usar 5 de uma vez).</summary>
        public const float ItemCooldown = 1f;

        public static float ArmorDuration(ArmorAbility a, float mult) => a switch
        {
            ArmorAbility.PassosDeSombra => ShadowStepsSeconds * mult,
            ArmorAbility.PeleDePedra => StoneSkinSeconds * mult,
            _ => 0f, // Grito é instantâneo
        };

        public static float ArmorCooldown(ArmorAbility a) => a switch
        {
            ArmorAbility.PassosDeSombra => ShadowStepsCooldown,
            ArmorAbility.PeleDePedra => StoneSkinCooldown,
            ArmorAbility.Grito => ShoutCooldown,
            _ => 0f,
        };

        public static float RelicDuration(RelicAbility r, float mult) => r switch
        {
            RelicAbility.Lanterna => LanternSeconds * mult,
            RelicAbility.Sino => BellSeconds * mult,
            _ => 0f,
        };

        public static float RelicCooldown(RelicAbility r) => r switch
        {
            RelicAbility.Lanterna => LanternCooldown,
            RelicAbility.Sino => BellCooldown,
            _ => 0f,
        };

        /// <summary>Recarga da esquiva com botas de raridade maior (dividida pelo multiplicador).</summary>
        public static int DodgeCooldownTicks(int baseTicks, float bootsMultiplier) =>
            Mathf.Max(1, Mathf.RoundToInt(baseTicks / Mathf.Max(1f, bootsMultiplier)));

        public static string ArmorName(ArmorAbility a) => a switch
        {
            ArmorAbility.PassosDeSombra => "Passos de Sombra",
            ArmorAbility.PeleDePedra => "Pele de Pedra",
            ArmorAbility.Grito => "Grito",
            _ => "-",
        };

        public static string RelicName(RelicAbility r) => r switch
        {
            RelicAbility.Lanterna => "Lanterna",
            RelicAbility.Sino => "Sino dos Ossos",
            _ => "-",
        };
    }
}

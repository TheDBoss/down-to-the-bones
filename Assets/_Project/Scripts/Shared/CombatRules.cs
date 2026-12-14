using UnityEngine;

namespace Game.Shared
{
    /// <summary>Regras puras de combate: área do golpe, bloqueio, combo e cadência. Sem rede.</summary>
    public static class CombatRules
    {
        /// <summary>Raio do alvo usado no teste de alcance (o mesmo do CharacterController do Player).</summary>
        public const float TargetRadius = 0.4f;

        /// <summary>
        /// O alvo está dentro do golpe? Alcance medido no chão até a borda do alvo,
        /// e o centro do alvo dentro do arco frontal do atacante.
        /// </summary>
        public static bool IsInSwingArea(Vector3 attackerPos, Vector3 attackerForward, Vector3 targetPos,
            float range, float arcDegrees, float targetRadius = TargetRadius)
        {
            Vector3 toTarget = Flat(targetPos - attackerPos);
            float distance = toTarget.magnitude;
            if (distance - targetRadius > range) return false;
            if (distance < 1e-4f) return true; // um dentro do outro: acerta

            Vector3 forward = Flat(attackerForward);
            if (forward.sqrMagnitude < 1e-6f) return false;
            return Vector3.Angle(forward, toTarget) <= arcDegrees * 0.5f;
        }

        /// <summary>O bloqueio vale se o atacante está dentro do ângulo frontal da mira do defensor.</summary>
        public static bool IsBlockedFromFront(Vector3 defenderPos, Vector3 defenderForward, Vector3 attackerPos, float frontalAngle)
        {
            Vector3 toAttacker = Flat(attackerPos - defenderPos);
            Vector3 forward = Flat(defenderForward);
            if (toAttacker.sqrMagnitude < 1e-6f || forward.sqrMagnitude < 1e-6f) return false;
            return Vector3.Angle(forward, toAttacker) <= frontalAngle;
        }

        /// <summary>Dano final depois do escudo, arredondado para o inteiro mais próximo.</summary>
        public static int DamageAfterBlock(int damage, bool blocking, Vector3 defenderPos, Vector3 defenderForward,
            Vector3 attackerPos, float frontalAngle, float reduction)
        {
            if (damage <= 0) return 0;
            if (!blocking || !IsBlockedFromFront(defenderPos, defenderForward, attackerPos, frontalAngle)) return damage;
            return Mathf.Max(0, Mathf.RoundToInt(damage * (1f - Mathf.Clamp01(reduction))));
        }

        /// <summary>Pode atacar neste tick? Não morto, não bloqueando, não esquivando e fora da cadência.</summary>
        public static bool CanAttack(int attackCooldownTicks, bool blocking, bool dodging, bool dead) =>
            attackCooldownTicks <= 0 && !blocking && !dodging && !dead;

        /// <summary>
        /// Índice do próximo golpe do combo (0, 1, 2...). Volta a 0 se passou o tempo de reset
        /// ou se o combo acabou.
        /// </summary>
        public static int NextComboIndex(int lastComboIndex, int ticksSinceLastAttack, int resetTicks, int comboLength)
        {
            if (lastComboIndex < 0 || ticksSinceLastAttack > resetTicks || comboLength <= 1) return 0;
            return (lastComboIndex + 1) % comboLength;
        }

        /// <summary>Vida depois do dano, nunca abaixo de zero.</summary>
        public static int ApplyDamage(int health, int damage) => Mathf.Max(0, health - Mathf.Max(0, damage));

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}

using UnityEngine;

namespace Game.Shared
{
    /// <summary>Armas que o jogador pode empunhar na Fase 0.</summary>
    public enum Weapon : byte
    {
        SwordAndShield = 0,
        Staff = 1,
    }

    /// <summary>Magias do cajado. None = nenhuma neste tick.</summary>
    public enum Spell : byte
    {
        None = 0,
        Fireball = 1,
        Frost = 2,
        Heal = 3,
    }

    /// <summary>Por que o servidor recusou uma magia (para log e testes).</summary>
    public enum CastResult : byte
    {
        Ok = 0,
        Dead,
        WrongWeapon,
        Busy,
        Cooldown,
        NoMana,
    }

    /// <summary>Regras puras de mana, magias e projéteis. Sem rede.</summary>
    public static class MagicRules
    {
        /// <summary>Checa, na ordem, tudo o que impede uma magia.</summary>
        public static CastResult CanCast(Spell spell, Weapon weapon, bool dead, bool busy, int cooldownTicks,
            float mana, float cost)
        {
            if (dead) return CastResult.Dead;
            if (spell != Spell.None && weapon != Weapon.Staff) return CastResult.WrongWeapon;
            if (busy) return CastResult.Busy;
            if (cooldownTicks > 0) return CastResult.Cooldown;
            if (mana + 1e-4f < cost) return CastResult.NoMana;
            return CastResult.Ok;
        }

        /// <summary>Mana depois de um tick de regeneração, sem passar do máximo.</summary>
        public static float Regenerate(float mana, float perSecond, float delta, float max) =>
            Mathf.Min(max, Mathf.Max(0f, mana) + Mathf.Max(0f, perSecond) * delta);

        /// <summary>Mana depois de gastar; nunca negativa.</summary>
        public static float Spend(float mana, float cost) => Mathf.Max(0f, mana - Mathf.Max(0f, cost));

        /// <summary>
        /// Quanto curar no tick de índice <paramref name="tickIndex"/> (0..durationTicks-1) para que
        /// a soma de todos os ticks dê exatamente <paramref name="total"/>.
        /// </summary>
        public static int HealForTick(int total, int durationTicks, int tickIndex)
        {
            if (total <= 0 || durationTicks <= 0 || tickIndex < 0 || tickIndex >= durationTicks) return 0;
            int before = total * tickIndex / durationTicks;
            int after = total * (tickIndex + 1) / durationTicks;
            return after - before;
        }

        /// <summary>Multiplicador de velocidade com lentidão ativa (ex.: 0,4 de lentidão = 0,6).</summary>
        public static float SlowMultiplier(int slowTicksLeft, float slow) =>
            slowTicksLeft > 0 ? 1f - Mathf.Clamp01(slow) : 1f;

        /// <summary>Distância até o ponto mirado, limitada ao alcance (mínimo 1 m).</summary>
        public static float ClampTargetDistance(float aimDistance, float maxRange)
        {
            if (float.IsNaN(aimDistance) || float.IsInfinity(aimDistance)) return maxRange;
            return Mathf.Clamp(aimDistance, 1f, maxRange);
        }

        /// <summary>O alvo está dentro do raio da explosão (medido no chão, até a borda do alvo)?</summary>
        public static bool IsInExplosion(Vector3 center, Vector3 targetPos, float radius,
            float targetRadius = CombatRules.TargetRadius)
        {
            Vector3 d = targetPos - center;
            d.y = 0f;
            return d.magnitude - targetRadius <= radius;
        }

        /// <summary>
        /// O projétil, andando de <paramref name="from"/> até <paramref name="to"/> neste tick, encosta no alvo?
        /// Teste no chão: distância do centro do alvo ao segmento.
        /// </summary>
        public static bool SegmentHitsTarget(Vector3 from, Vector3 to, Vector3 targetPos, float projectileRadius,
            float targetRadius = CombatRules.TargetRadius)
        {
            Vector2 a = new Vector2(from.x, from.z), b = new Vector2(to.x, to.z), p = new Vector2(targetPos.x, targetPos.z);
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(a + ab * t, p) <= projectileRadius + targetRadius;
        }
    }
}

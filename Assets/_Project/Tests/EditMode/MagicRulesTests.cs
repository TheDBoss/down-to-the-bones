using Game.Shared;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class MagicRulesTests
    {
        [Test]
        public void CanCast_ChecksInOrder()
        {
            Assert.That(MagicRules.CanCast(Spell.Fireball, Weapon.Staff, false, false, 0, 100f, 25f), Is.EqualTo(CastResult.Ok));
            Assert.That(MagicRules.CanCast(Spell.Fireball, Weapon.Staff, true, false, 0, 100f, 25f), Is.EqualTo(CastResult.Dead));
            Assert.That(MagicRules.CanCast(Spell.Fireball, Weapon.SwordAndShield, false, false, 0, 100f, 25f), Is.EqualTo(CastResult.WrongWeapon));
            Assert.That(MagicRules.CanCast(Spell.Fireball, Weapon.Staff, false, true, 0, 100f, 25f), Is.EqualTo(CastResult.Busy));
            Assert.That(MagicRules.CanCast(Spell.Fireball, Weapon.Staff, false, false, 5, 100f, 25f), Is.EqualTo(CastResult.Cooldown));
            Assert.That(MagicRules.CanCast(Spell.Fireball, Weapon.Staff, false, false, 0, 24.9f, 25f), Is.EqualTo(CastResult.NoMana));
        }

        [Test]
        public void Mana_RegeneratesAndCaps()
        {
            float mana = 0f;
            for (int i = 0; i < 30; i++) mana = MagicRules.Regenerate(mana, 5f, 1f / 30f, 100f);
            Assert.That(mana, Is.EqualTo(5f).Within(1e-3f));
            Assert.That(MagicRules.Regenerate(99.9f, 5f, 1f, 100f), Is.EqualTo(100f));
            Assert.That(MagicRules.Spend(10f, 25f), Is.EqualTo(0f));
        }

        [Test]
        public void HealForTick_SumsToExactTotal()
        {
            const int total = 35, ticks = 90; // 3 s a 30 Hz
            int sum = 0;
            for (int i = 0; i < ticks; i++) sum += MagicRules.HealForTick(total, ticks, i);
            Assert.That(sum, Is.EqualTo(total));
            Assert.That(MagicRules.HealForTick(total, ticks, ticks), Is.EqualTo(0));
        }

        [Test]
        public void Slow_ReducesSpeedOnlyWhileActive()
        {
            Assert.That(MagicRules.SlowMultiplier(10, 0.4f), Is.EqualTo(0.6f).Within(1e-5f));
            Assert.That(MagicRules.SlowMultiplier(0, 0.4f), Is.EqualTo(1f));
        }

        [Test]
        public void TargetDistance_IsClampedToRange()
        {
            Assert.That(MagicRules.ClampTargetDistance(30f, 12f), Is.EqualTo(12f));
            Assert.That(MagicRules.ClampTargetDistance(0.2f, 12f), Is.EqualTo(1f));
            Assert.That(MagicRules.ClampTargetDistance(float.NaN, 12f), Is.EqualTo(12f));
        }

        [Test]
        public void Explosion_ReachesEdgeOfTarget()
        {
            Assert.That(MagicRules.IsInExplosion(Vector3.zero, new Vector3(3.3f, 0f, 0f), 3f), Is.True);
            Assert.That(MagicRules.IsInExplosion(Vector3.zero, new Vector3(3.5f, 0f, 0f), 3f), Is.False);
        }

        [Test]
        public void Segment_HitsTargetBetweenEndpoints()
        {
            // Projétil passa de x=0 a x=1 (z=0); alvo em x=0,5, z=0,5: dentro de 0,25 + 0,4.
            Assert.That(MagicRules.SegmentHitsTarget(Vector3.zero, Vector3.right, new Vector3(0.5f, 0f, 0.5f), 0.25f), Is.True);
            Assert.That(MagicRules.SegmentHitsTarget(Vector3.zero, Vector3.right, new Vector3(0.5f, 0f, 1f), 0.25f), Is.False);
        }

        [Test]
        public void DefaultSettings_MatchGdd()
        {
            MagicSettings s = MagicSettings.Defaults;
            Assert.That(s.MaxMana, Is.EqualTo(100f));
            Assert.That(s.ManaCost(Spell.Fireball), Is.EqualTo(25f));
            Assert.That(s.ManaCost(Spell.Frost), Is.EqualTo(20f));
            Assert.That(s.ManaCost(Spell.Heal), Is.EqualTo(30f));
            Assert.That(s.CooldownSeconds(Spell.Heal), Is.EqualTo(12f));
        }
    }
}

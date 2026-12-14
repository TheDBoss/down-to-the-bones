using Game.Shared;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class CombatRulesTests
    {
        private const float Range = 2f;
        private const float Arc = 100f;

        [Test]
        public void SwingArea_HitsTargetInFrontWithinRange()
        {
            Assert.That(CombatRules.IsInSwingArea(Vector3.zero, Vector3.forward, new Vector3(0f, 0f, 2.3f), Range, Arc), Is.True);
        }

        [Test]
        public void SwingArea_MissesOutOfRange()
        {
            Assert.That(CombatRules.IsInSwingArea(Vector3.zero, Vector3.forward, new Vector3(0f, 0f, 2.5f), Range, Arc), Is.False);
        }

        [Test]
        public void SwingArea_MissesOutsideArc()
        {
            // 60° para o lado: fora do arco de 100° (50° para cada lado).
            Vector3 side = Quaternion.Euler(0f, 60f, 0f) * Vector3.forward * 1.5f;
            Assert.That(CombatRules.IsInSwingArea(Vector3.zero, Vector3.forward, side, Range, Arc), Is.False);
            Vector3 inside = Quaternion.Euler(0f, 45f, 0f) * Vector3.forward * 1.5f;
            Assert.That(CombatRules.IsInSwingArea(Vector3.zero, Vector3.forward, inside, Range, Arc), Is.True);
        }

        [Test]
        public void SwingArea_IgnoresHeight()
        {
            Assert.That(CombatRules.IsInSwingArea(Vector3.zero, Vector3.forward, new Vector3(0f, 5f, 1f), Range, Arc), Is.True);
        }

        [Test]
        public void Block_ReducesFrontalDamageBy70Percent()
        {
            // Defensor olha para +Z; atacante na frente.
            int damage = CombatRules.DamageAfterBlock(18, true, Vector3.zero, Vector3.forward, new Vector3(0f, 0f, 1.5f), 60f, 0.7f);
            Assert.That(damage, Is.EqualTo(5)); // 18 * 0,3 = 5,4
        }

        [Test]
        public void Block_DoesNotProtectBackOrSides()
        {
            int back = CombatRules.DamageAfterBlock(18, true, Vector3.zero, Vector3.forward, new Vector3(0f, 0f, -1.5f), 60f, 0.7f);
            int side = CombatRules.DamageAfterBlock(18, true, Vector3.zero, Vector3.forward, new Vector3(1.5f, 0f, 0f), 60f, 0.7f);
            Assert.That(back, Is.EqualTo(18));
            Assert.That(side, Is.EqualTo(18));
        }

        [Test]
        public void NoBlock_FullDamage()
        {
            Assert.That(CombatRules.DamageAfterBlock(18, false, Vector3.zero, Vector3.forward, Vector3.forward, 60f, 0.7f), Is.EqualTo(18));
        }

        [Test]
        public void CanAttack_RespectsCadenceBlockDodgeAndDeath()
        {
            Assert.That(CombatRules.CanAttack(0, false, false, false), Is.True);
            Assert.That(CombatRules.CanAttack(3, false, false, false), Is.False);
            Assert.That(CombatRules.CanAttack(0, true, false, false), Is.False);
            Assert.That(CombatRules.CanAttack(0, false, true, false), Is.False);
            Assert.That(CombatRules.CanAttack(0, false, false, true), Is.False);
        }

        [Test]
        public void Combo_CyclesAndResetsAfterPause()
        {
            const int reset = 24; // 0,8 s a 30 Hz
            Assert.That(CombatRules.NextComboIndex(-1, 0, reset, 3), Is.EqualTo(0));
            Assert.That(CombatRules.NextComboIndex(0, 14, reset, 3), Is.EqualTo(1));
            Assert.That(CombatRules.NextComboIndex(1, 14, reset, 3), Is.EqualTo(2));
            Assert.That(CombatRules.NextComboIndex(2, 14, reset, 3), Is.EqualTo(0));
            Assert.That(CombatRules.NextComboIndex(1, 30, reset, 3), Is.EqualTo(0));
        }

        [Test]
        public void ApplyDamage_NeverBelowZero()
        {
            Assert.That(CombatRules.ApplyDamage(10, 18), Is.EqualTo(0));
            Assert.That(CombatRules.ApplyDamage(100, 18), Is.EqualTo(82));
            Assert.That(CombatRules.ApplyDamage(100, -5), Is.EqualTo(100));
        }

        [Test]
        public void DefaultSettings_MatchGdd()
        {
            CombatSettings s = CombatSettings.Defaults;
            Assert.That(s.MaxHealth, Is.EqualTo(100));
            Assert.That(s.SwordDamage, Is.EqualTo(18));
            Assert.That(s.SwordRange, Is.EqualTo(2f));
            Assert.That(s.BlockReduction, Is.EqualTo(0.7f));
        }
    }
}

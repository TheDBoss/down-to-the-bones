using Game.Shared;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class DodgeRulesTests
    {
        private const float Delta30Hz = 1f / 30f;

        [Test]
        public void SecondsToTicks_At30Hz()
        {
            Assert.That(DodgeRules.DurationTicks(Delta30Hz), Is.EqualTo(6));
            Assert.That(DodgeRules.CooldownTicks(Delta30Hz), Is.EqualTo(36));
        }

        [Test]
        public void SecondsToTicks_RoundsUpAndNeverZero()
        {
            Assert.That(DodgeRules.SecondsToTicks(0.21f, 0.1f), Is.EqualTo(3));
            Assert.That(DodgeRules.SecondsToTicks(0f, Delta30Hz), Is.EqualTo(1));
            Assert.That(DodgeRules.SecondsToTicks(1f, 0f), Is.EqualTo(1));
        }

        [Test]
        public void Velocity_CoversExactDistanceOverDuration()
        {
            Vector3 v = DodgeRules.Velocity(new Vector3(3f, 5f, 4f), Delta30Hz);
            float travelled = v.magnitude * Delta30Hz * DodgeRules.DurationTicks(Delta30Hz);
            Assert.That(travelled, Is.EqualTo(DodgeRules.Distance).Within(1e-3f));
            Assert.That(v.y, Is.EqualTo(0f));
        }

        [Test]
        public void Velocity_ZeroDirection_IsZero()
        {
            Assert.That(DodgeRules.Velocity(Vector3.zero, Delta30Hz), Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void CanStart_BlockedDuringDodgeOrCooldown()
        {
            Assert.That(DodgeRules.CanStart(0, 0), Is.True);
            Assert.That(DodgeRules.CanStart(2, 0), Is.False);
            Assert.That(DodgeRules.CanStart(0, 5), Is.False);
        }

        [Test]
        public void Direction_UsesMoveWhenMoving_ElseFacing()
        {
            Vector3 moving = DodgeRules.Direction(Vector2.up, Vector3.right);
            Assert.That(Vector3.Distance(moving, Vector3.forward), Is.LessThan(1e-4f)); // input já em direção do mundo

            Vector3 still = DodgeRules.Direction(Vector2.zero, new Vector3(2f, 1f, 0f));
            Assert.That(Vector3.Distance(still, Vector3.right), Is.LessThan(1e-4f));
        }

        [Test]
        public void SanitizeAim_KeepsCurrentOnInvalidInput()
        {
            Vector2 current = Vector2.right;
            Assert.That(DodgeRules.SanitizeAim(Vector2.zero, current), Is.EqualTo(current));
            Assert.That(DodgeRules.SanitizeAim(new Vector2(float.NaN, 1f), current), Is.EqualTo(current));
            Assert.That(DodgeRules.SanitizeAim(new Vector2(0f, 10f), current), Is.EqualTo(Vector2.up));
        }
    }
}

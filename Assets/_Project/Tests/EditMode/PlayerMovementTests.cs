using Game.Shared;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class PlayerMovementTests
    {
        [Test]
        public void SanitizeInput_ClampsOversizedInput()
        {
            Vector2 cheated = PlayerMovement.SanitizeInput(new Vector2(50f, 0f));
            Assert.That(cheated.magnitude, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void SanitizeInput_DiscardsNaNAndInfinity()
        {
            Assert.That(PlayerMovement.SanitizeInput(new Vector2(float.NaN, 1f)), Is.EqualTo(Vector2.zero));
            Assert.That(PlayerMovement.SanitizeInput(new Vector2(0f, float.PositiveInfinity)), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void HorizontalVelocity_NeverExceedsMoveSpeed()
        {
            Vector3 v = PlayerMovement.HorizontalVelocity(new Vector2(1000f, 1000f));
            Assert.That(v.magnitude, Is.EqualTo(PlayerMovement.MoveSpeed).Within(1e-3f));
            Assert.That(v.y, Is.EqualTo(0f));
        }

        [Test]
        public void NextVerticalVelocity_StaysGluedWhenGrounded()
        {
            float v = PlayerMovement.NextVerticalVelocity(-5f, grounded: true, gravity: -9.81f, delta: 1f / 30f);
            Assert.That(v, Is.EqualTo(PlayerMovement.GroundedVerticalSpeed));
        }

        [Test]
        public void NextVerticalVelocity_FallsAndIsCapped()
        {
            float v = 0f;
            for (int i = 0; i < 1000; i++)
                v = PlayerMovement.NextVerticalVelocity(v, grounded: false, gravity: -9.81f, delta: 1f / 30f);
            Assert.That(v, Is.EqualTo(PlayerMovement.MaxFallSpeed).Within(1e-4f));
        }
    }
}

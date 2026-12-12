using Game.Shared;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class IsoMathTests
    {
        [Test]
        public void DiagonalInput_IsClampedToOne()
        {
            Assert.That(IsoMath.ScreenToWorld(new Vector2(1f, 1f)).magnitude, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void ForwardInput_PointsAlongCameraYaw()
        {
            Vector3 dir = IsoMath.ScreenToWorld(Vector2.up);
            Vector3 expected = Quaternion.Euler(0f, IsoMath.CameraYaw, 0f) * Vector3.forward;
            Assert.That(Vector3.Distance(dir, expected), Is.LessThan(1e-4f));
        }
    }
}

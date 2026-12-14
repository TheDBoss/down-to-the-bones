using System.Collections.Generic;
using Game.Shared;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class BodyRulesTests
    {
        private static readonly List<Vector3> One = new() { new Vector3(0f, 0f, 1f) };

        [Test]
        public void WalkingIntoBody_StopsAtContact()
        {
            Vector3 pos = Vector3.zero;
            for (int i = 0; i < 20; i++) pos += BodyRules.Clip(pos, new Vector3(0f, 0f, 0.1f), One, 0.8f);
            Assert.That(pos.z, Is.EqualTo(0.2f).Within(1e-4f));
        }

        [Test]
        public void WalkingAway_OrSideways_IsFree()
        {
            Vector3 pos = new(0f, 0f, 0.3f);
            Assert.That(BodyRules.Clip(pos, new Vector3(0f, 0f, -0.1f), One, 0.8f), Is.EqualTo(new Vector3(0f, 0f, -0.1f)));
            Vector3 side = BodyRules.Clip(pos, new Vector3(0.1f, 0f, 0.1f), One, 0.8f);
            Assert.That(side.x, Is.EqualTo(0.1f).Within(1e-4f));
            Assert.That(side.z, Is.LessThanOrEqualTo(0.0001f));
        }

        [Test]
        public void VerticalPart_IsKept_AndFarBodiesIgnored()
        {
            var far = new List<Vector3> { new(10f, 0f, 0f) };
            Assert.That(BodyRules.Clip(Vector3.zero, new Vector3(0.1f, -0.2f, 0f), far, 0.8f), Is.EqualTo(new Vector3(0.1f, -0.2f, 0f)));
        }

        [Test]
        public void Separation_PushesMonsterOut()
        {
            Vector3 push = BodyRules.Separation(new Vector3(0.5f, 0f, 0f), Vector3.zero, 0.8f);
            Assert.That(push.x, Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(BodyRules.Separation(new Vector3(1f, 0f, 0f), Vector3.zero, 0.8f), Is.EqualTo(Vector3.zero));
        }
    }
}

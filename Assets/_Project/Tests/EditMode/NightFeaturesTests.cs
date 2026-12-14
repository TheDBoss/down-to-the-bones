using System.Collections.Generic;
using Game.Shared;
using NUnit.Framework;

namespace Game.Tests
{
    public class NightFeaturesTests
    {
        [Test]
        public void FloorEvent_IsDeterministic_AndAllAppear()
        {
            var seen = new HashSet<FloorEvent>();
            int none = 0;
            for (int seed = 0; seed < 600; seed++)
            {
                FloorEvent e = FloorEvents.For(seed);
                Assert.That(FloorEvents.For(seed), Is.EqualTo(e));
                seen.Add(e);
                if (e == FloorEvent.Nenhum) none++;
            }
            Assert.That(seen.Count, Is.EqualTo(4));
            Assert.That(none, Is.InRange(200, 400), "cerca de metade dos andares sem evento");
        }

        [Test]
        public void FloorEvent_Effects()
        {
            Assert.That(FloorEvents.LootRolls(FloorEvent.Abencoado), Is.EqualTo(2));
            Assert.That(FloorEvents.LootRolls(FloorEvent.Nenhum), Is.EqualTo(1));
            Assert.That(FloorEvents.ExtraWarriors(FloorEvent.Horda, 2), Is.EqualTo(2));
            Assert.That(FloorEvents.ExtraWarriors(FloorEvent.Horda, 1), Is.EqualTo(0));
            Assert.That(FloorEvents.For(-1), Is.EqualTo(FloorEvent.Nenhum));
        }

        [Test]
        public void NameRules_CleansInput()
        {
            Assert.That(NameRules.Clean("  Luiz  "), Is.EqualTo("Luiz"));
            Assert.That(NameRules.Clean("<b>x</b>\n"), Is.EqualTo("bx/b"));
            Assert.That(NameRules.Clean(new string('a', 40)).Length, Is.EqualTo(NameRules.MaxLength));
            Assert.That(NameRules.Clean(null), Is.EqualTo(""));
        }
    }
}

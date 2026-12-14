using Game.Shared;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class RunRulesTests
    {
        private static LootSettings L => LootSettings.Defaults;

        [Test]
        public void Roll_SameSeedSameLoot_AndRespectsRanges()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                var a = LootRules.Roll(L.CommonChest, new System.Random(seed));
                var b = LootRules.Roll(L.CommonChest, new System.Random(seed));
                Assert.That(b, Is.EqualTo(a));
                foreach (var (item, count) in a)
                {
                    LootSettings.Entry e = System.Array.Find(L.CommonChest.Entries, x => x.Item == item);
                    Assert.That(count, Is.InRange(e.Min, e.Max));
                }
                // Ouro do baú comum tem chance 1: sempre vem.
                Assert.That(a.Exists(x => x.Item == ItemId.Gold), Is.True);
            }
        }

        [Test]
        public void TreasureChest_IsWorthMoreThanCommonOnAverage()
        {
            long common = 0, treasure = 0;
            var rng = new System.Random(1);
            for (int i = 0; i < 500; i++)
            {
                foreach (var (item, count) in LootRules.Roll(L.CommonChest, rng)) common += count * L.Value(item);
                foreach (var (item, count) in LootRules.Roll(L.TreasureChest, rng)) treasure += count * L.Value(item);
            }
            Assert.That(treasure, Is.GreaterThan(common * 2));
        }

        [Test]
        public void Inventory_AddTakeAllAndValue()
        {
            var inv = new Inventory();
            inv.Add(ItemId.Gold, 10);
            inv.Add(ItemId.Crystal, 1);
            inv.Add(ItemId.Key, 1);
            Assert.That(inv.Value(L), Is.EqualTo(10 + 25));
            Assert.That(inv.Has(ItemId.Key), Is.True);
            Assert.That(inv.Remove(ItemId.Key), Is.True);
            Assert.That(inv.Remove(ItemId.Key), Is.False);

            int[] taken = inv.TakeAll();
            Assert.That(inv.IsEmpty, Is.True);
            var other = new Inventory();
            other.AddAll(taken);
            Assert.That(other.Value(L), Is.EqualTo(35));
            Assert.That(LootRules.Describe(other.Counts), Is.EqualTo("Ouro x10, Cristal x1"));
        }

        [Test]
        public void Spikes_CycleAndRiseOncePerCycle()
        {
            const int down = 45, warn = 12, up = 24, cycle = down + warn + up;
            Assert.That(SpikeRules.Phase(0, 0, down, warn, up), Is.EqualTo(SpikePhase.Down));
            Assert.That(SpikeRules.Phase(45, 0, down, warn, up), Is.EqualTo(SpikePhase.Warning));
            Assert.That(SpikeRules.Phase(57, 0, down, warn, up), Is.EqualTo(SpikePhase.Up));

            int rises = 0;
            for (long t = 1; t <= cycle * 3; t++)
                if (SpikeRules.RisesAt(t, 7, down, warn, up)) rises++;
            Assert.That(rises, Is.EqualTo(3));

            Assert.That(SpikeRules.IsOnPlate(Vector3.zero, new Vector3(1.9f, 0f, -1.9f), 4f), Is.True);
            Assert.That(SpikeRules.IsOnPlate(Vector3.zero, new Vector3(2.1f, 0f, 0f), 4f), Is.False);
        }

        [Test]
        public void Extraction_FillsInFiveSeconds_AndResetsOnDamageOrLeaving()
        {
            float p = 0f;
            ExtractEvent ev;
            p = ExtractionRules.Step(p, true, false, 0.1f, 5f, out ev);
            Assert.That(ev, Is.EqualTo(ExtractEvent.Started));
            for (int i = 0; i < 48; i++) p = ExtractionRules.Step(p, true, false, 0.1f, 5f, out ev);
            Assert.That(ev, Is.EqualTo(ExtractEvent.None));
            p = ExtractionRules.Step(p, true, false, 0.1f, 5f, out ev);
            Assert.That(ev, Is.EqualTo(ExtractEvent.Completed));

            p = ExtractionRules.Step(0.5f, true, true, 0.1f, 5f, out ev);
            Assert.That(p, Is.EqualTo(0f));
            Assert.That(ev, Is.EqualTo(ExtractEvent.InterruptedDamage));

            p = ExtractionRules.Step(0.5f, false, false, 0.1f, 5f, out ev);
            Assert.That(ev, Is.EqualTo(ExtractEvent.InterruptedLeft));
            p = ExtractionRules.Step(0f, false, false, 0.1f, 5f, out ev);
            Assert.That(ev, Is.EqualTo(ExtractEvent.None));
        }

        [Test]
        public void Match_EndsWhenAllExtractedOrTimeUp()
        {
            Assert.That(MatchRules.ShouldEnd(2, 2, 100f, 900f), Is.True);
            Assert.That(MatchRules.ShouldEnd(2, 1, 100f, 900f), Is.False);
            Assert.That(MatchRules.ShouldEnd(2, 0, 900f, 900f), Is.True);
            Assert.That(MatchRules.ShouldEnd(0, 0, 1000f, 900f), Is.False);
        }
    }
}

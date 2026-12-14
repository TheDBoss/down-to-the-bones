using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>Quantidade de cada item (índice = ItemId). Sem rede.</summary>
    public sealed class Inventory
    {
        public readonly int[] Counts = new int[LootSettings.ItemCount];

        public void Add(ItemId item, int count)
        {
            if (count > 0) Counts[(int)item] += count;
        }

        public void AddAll(int[] counts)
        {
            for (int i = 0; i < Counts.Length && i < counts.Length; i++) Counts[i] += Mathf.Max(0, counts[i]);
        }

        public bool Has(ItemId item) => Counts[(int)item] > 0;

        public bool Remove(ItemId item, int count = 1)
        {
            if (Counts[(int)item] < count) return false;
            Counts[(int)item] -= count;
            return true;
        }

        public bool IsEmpty
        {
            get
            {
                foreach (int c in Counts)
                    if (c > 0) return false;
                return true;
            }
        }

        public int[] TakeAll()
        {
            var copy = (int[])Counts.Clone();
            System.Array.Clear(Counts, 0, Counts.Length);
            return copy;
        }

        public int Value(LootSettings s) => LootRules.Value(Counts, s);
    }

    public static class LootRules
    {
        /// <summary>Sorteia uma tabela. Mesmo Random (seed), mesmo resultado.</summary>
        public static List<(ItemId Item, int Count)> Roll(LootSettings.Table table, System.Random rng)
        {
            var result = new List<(ItemId, int)>();
            foreach (LootSettings.Entry e in table.Entries)
            {
                if (rng.NextDouble() >= e.Chance) continue;
                int min = Mathf.Max(0, e.Min), max = Mathf.Max(min, e.Max);
                int count = rng.Next(min, max + 1);
                if (count > 0) result.Add((e.Item, count));
            }
            return result;
        }

        public static int Value(int[] counts, LootSettings s)
        {
            int total = 0;
            for (int i = 0; i < counts.Length; i++) total += counts[i] * s.Value((ItemId)i);
            return total;
        }

        /// <summary>"Ouro x20, Osso x2" (só o que tem).</summary>
        public static string Describe(int[] counts)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] <= 0) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(LootSettings.Name((ItemId)i)).Append(" x").Append(counts[i]);
            }
            return sb.Length > 0 ? sb.ToString() : "nada";
        }
    }

    public enum SpikePhase : byte
    {
        Down = 0,
        Warning = 1,
        Up = 2,
    }

    /// <summary>Ciclo das placas de espinho em ticks: abaixada, aviso, levantada. Servidor e clientes calculam igual.</summary>
    public static class SpikeRules
    {
        public static SpikePhase Phase(long tick, int offset, int downTicks, int warnTicks, int upTicks)
        {
            int cycle = Mathf.Max(1, downTicks + warnTicks + upTicks);
            long t = ((tick + offset) % cycle + cycle) % cycle;
            if (t < downTicks) return SpikePhase.Down;
            if (t < downTicks + warnTicks) return SpikePhase.Warning;
            return SpikePhase.Up;
        }

        /// <summary>Primeiro tick com os espinhos levantados: é quando ferem.</summary>
        public static bool RisesAt(long tick, int offset, int downTicks, int warnTicks, int upTicks) =>
            Phase(tick, offset, downTicks, warnTicks, upTicks) == SpikePhase.Up &&
            Phase(tick - 1, offset, downTicks, warnTicks, upTicks) != SpikePhase.Up;

        /// <summary>Está em cima da placa (célula quadrada de lado <paramref name="size"/> centrada em <paramref name="center"/>)?</summary>
        public static bool IsOnPlate(Vector3 center, Vector3 position, float size)
        {
            float half = size / 2f;
            return Mathf.Abs(position.x - center.x) <= half && Mathf.Abs(position.z - center.z) <= half;
        }
    }

    public enum ExtractEvent : byte
    {
        None = 0,
        Started = 1,
        InterruptedDamage = 2,
        InterruptedLeft = 3,
        Completed = 4,
    }

    /// <summary>Canalização no portal: ficar dentro enche a barra; sair ou levar dano zera.</summary>
    public static class ExtractionRules
    {
        public static float Step(float progress, bool inside, bool damaged, float delta, float duration, out ExtractEvent ev)
        {
            ev = ExtractEvent.None;
            if (!inside)
            {
                if (progress > 0f) ev = ExtractEvent.InterruptedLeft;
                return 0f;
            }
            if (damaged)
            {
                if (progress > 0f) ev = ExtractEvent.InterruptedDamage;
                return 0f;
            }
            if (progress <= 0f) ev = ExtractEvent.Started;
            float next = progress + delta / Mathf.Max(0.01f, duration);
            if (next >= 1f - 1e-4f) // soma de passos em float: 50 x 0,02 dá 0,99999...
            {
                ev = ExtractEvent.Completed;
                return 1f;
            }
            return next;
        }
    }

    public static class MatchRules
    {
        /// <summary>A partida acaba quando todos os jogadores extraíram ou o tempo acabou.</summary>
        public static bool ShouldEnd(int players, int extracted, float elapsed, float limit) =>
            players > 0 && (extracted >= players || elapsed >= limit);
    }
}

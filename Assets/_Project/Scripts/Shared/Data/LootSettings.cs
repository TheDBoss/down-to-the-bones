using System;
using UnityEngine;

namespace Game.Shared
{
    public enum ItemId : byte
    {
        Gold = 0,
        Bone = 1,
        Iron = 2,
        Crystal = 3,
        Key = 4,
        /// <summary>Olho da Hidra: posto no altar da sala de Combate, invoca o chefe duplo As Falsas Hidras.</summary>
        Sigil = 5,
    }

    public enum LootSource : byte
    {
        CommonChest = 0,
        TreasureChest = 1,
        Warrior = 2,
        Archer = 3,
    }

    /// <summary>Itens, valores e tabelas de loot. Asset em Assets/_Project/Data/LootSettings.asset.</summary>
    [CreateAssetMenu(menuName = "Down to the Bones/Loot Settings")]
    public class LootSettings : ScriptableObject
    {
        public const int ItemCount = 6;

        [Serializable]
        public struct Entry
        {
            public ItemId Item;
            public int Min;
            public int Max;
            [Range(0f, 1f)] public float Chance;

            public Entry(ItemId item, int min, int max, float chance)
            {
                Item = item;
                Min = min;
                Max = max;
                Chance = chance;
            }
        }

        [Serializable]
        public class Table
        {
            public Entry[] Entries = Array.Empty<Entry>();
        }

        [Tooltip("Valor em ouro de cada unidade: Ouro, Osso, Ferro, Cristal, Chave.")]
        public int[] ValueInGold = { 1, 3, 8, 25, 0 };

        public Table CommonChest = new()
        {
            Entries = new[]
            {
                new Entry(ItemId.Gold, 15, 30, 1f), new Entry(ItemId.Bone, 1, 3, 1f),
                new Entry(ItemId.Iron, 1, 2, 0.6f), new Entry(ItemId.Crystal, 1, 1, 0.15f),
            },
        };

        public Table TreasureChest = new()
        {
            Entries = new[]
            {
                new Entry(ItemId.Gold, 60, 100, 1f), new Entry(ItemId.Iron, 2, 4, 1f),
                new Entry(ItemId.Crystal, 1, 2, 1f), new Entry(ItemId.Bone, 1, 2, 0.5f),
            },
        };

        public Table Warrior = new()
        {
            Entries = new[] { new Entry(ItemId.Gold, 2, 6, 0.8f), new Entry(ItemId.Bone, 1, 1, 0.5f) },
        };

        public Table Archer = new()
        {
            Entries = new[]
            {
                new Entry(ItemId.Gold, 3, 8, 0.8f), new Entry(ItemId.Bone, 1, 1, 0.4f), new Entry(ItemId.Iron, 1, 1, 0.2f),
            },
        };

        public Table For(LootSource source) => source switch
        {
            LootSource.CommonChest => CommonChest,
            LootSource.TreasureChest => TreasureChest,
            LootSource.Warrior => Warrior,
            _ => Archer,
        };

        public int Value(ItemId item) => (int)item < ValueInGold.Length ? ValueInGold[(int)item] : 0;

        public static string Name(ItemId item) => item switch
        {
            ItemId.Gold => "Ouro",
            ItemId.Bone => "Osso",
            ItemId.Iron => "Ferro",
            ItemId.Crystal => "Cristal",
            ItemId.Key => "Chave",
            _ => "Olho da Hidra",
        };

        private static LootSettings _defaults;
        public static LootSettings Defaults => _defaults != null ? _defaults : _defaults = CreateInstance<LootSettings>();
    }
}

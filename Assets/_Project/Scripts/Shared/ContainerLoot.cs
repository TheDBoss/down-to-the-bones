using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>Que tipo de contêiner de loot está no chão (decidido em 14/12: loot nunca fica solto).</summary>
    public enum ContainerKind : byte
    {
        Bau = 0,
        Restos = 1,
        Mochila = 2,
    }

    /// <summary>
    /// Uma linha de um contêiner: recurso (ouro, osso, ferro, cristal, chave) ou item com raridade.
    /// Resource = 255 quer dizer "é item". Amount 0 = já pego.
    /// </summary>
    [Serializable]
    public struct LootEntry : IEquatable<LootEntry>
    {
        public const byte NoResource = 255;

        public byte Resource;
        public ItemStack Item;
        public int Amount;

        public bool IsResource => Resource != NoResource;
        public bool Taken => Amount <= 0;

        public static LootEntry OfResource(ItemId id, int count) =>
            new() { Resource = (byte)id, Item = ItemStack.Empty, Amount = count };

        public static LootEntry OfItem(ItemStack item) =>
            new() { Resource = NoResource, Item = item, Amount = Mathf.Max(1, (int)item.Count) };

        /// <summary>Raridade para cor, som e tempo de revelação (recursos têm uma raridade fixa).</summary>
        public Rarity Rarity => IsResource ? ContainerRules.ResourceRarity((ItemId)Resource) : Item.Rarity;

        public LootEntry AsTaken()
        {
            LootEntry e = this;
            e.Amount = 0;
            return e;
        }

        public bool Equals(LootEntry o) => Resource == o.Resource && Item.Equals(o.Item) && Amount == o.Amount;
        public override bool Equals(object obj) => obj is LootEntry e && Equals(e);
        public override int GetHashCode() => (Resource << 24) ^ Item.GetHashCode() ^ Amount;
    }

    /// <summary>Regras puras do saque em contêiner com revelação um a um (estilo jackpot).</summary>
    public static class ContainerRules
    {
        /// <summary>Revelação: 0,6 s no Comum até ~1,2 s no Sazonal. Raro demora mais, para criar expectativa.</summary>
        public static float RevealSeconds(Rarity r) => 0.6f + 0.12f * (int)r;

        public static int RevealTicks(Rarity r, float tickDelta) => Mathf.Max(1, Mathf.CeilToInt(RevealSeconds(r) / tickDelta));

        /// <summary>Mover-se mais que isto do ponto onde começou o saque cancela a revelação.</summary>
        public const float CancelMoveDistance = 0.5f;

        public static Rarity ResourceRarity(ItemId id) => id switch
        {
            ItemId.Gold => Rarity.Comum,
            ItemId.Bone => Rarity.Comum,
            ItemId.Iron => Rarity.Incomum,
            ItemId.Crystal => Rarity.Raro,
            ItemId.Key => Rarity.Epico,
            ItemId.Sigil => Rarity.Lendario,
            _ => Rarity.Comum,
        };

        /// <summary>Embaralha a ordem (o servidor decide; mesma seed, mesma ordem).</summary>
        public static void Shuffle(List<LootEntry> entries, System.Random rng)
        {
            for (int i = entries.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (entries[i], entries[j]) = (entries[j], entries[i]);
            }
        }

        /// <summary>Quantos itens com raridade um contêiner ganha, além dos recursos.</summary>
        public static int ItemRolls(LootSource source, System.Random rng) => source switch
        {
            LootSource.TreasureChest => 2 + rng.Next(2),
            LootSource.CommonChest => 1 + (rng.NextDouble() < 0.5 ? 1 : 0),
            _ => rng.NextDouble() < 0.3 ? 1 : 0,
        };

        /// <summary>Sorte do baú do tesouro (raridades maiores).</summary>
        public static float Luck(LootSource source) => source == LootSource.TreasureChest ? 1f : source == LootSource.CommonChest ? 0.3f : 0f;

        /// <summary>
        /// Sorteia os itens: consumíveis são os mais comuns; o resto é equipamento de qualquer espaço.
        /// </summary>
        public static List<ItemStack> RollItems(ItemCatalog catalog, LootSource source, System.Random rng)
        {
            var list = new List<ItemStack>();
            int rolls = ItemRolls(source, rng);
            List<int> consumables = catalog.OfKind(ItemKind.Consumivel);
            var gear = new List<int>();
            for (int i = 0; i < catalog.Items.Length; i++)
                if (catalog.Items[i] != null && catalog.Items[i].Kind != ItemKind.Consumivel && catalog.Items[i].Kind != ItemKind.Recurso) gear.Add(i);
            for (int k = 0; k < rolls; k++)
            {
                bool consumable = consumables.Count > 0 && (gear.Count == 0 || rng.NextDouble() < 0.45);
                List<int> pool = consumable ? consumables : gear;
                if (pool.Count == 0) continue;
                int def = pool[rng.Next(pool.Count)];
                Rarity rarity = RarityRules.Roll(rng, Luck(source));
                int count = consumable ? 1 + (rng.NextDouble() < 0.3 ? 1 : 0) : 1;
                list.Add(new ItemStack(def, rarity, count));
            }
            return list;
        }
    }
}

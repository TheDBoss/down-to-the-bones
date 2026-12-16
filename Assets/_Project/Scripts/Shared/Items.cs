using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>Raridades decididas em 14/12. Cada cor ~+9% de poder; Sazonal = mesmo poder do Lendário.</summary>
    public enum Rarity : byte
    {
        Comum = 0,
        Incomum = 1,
        Raro = 2,
        Epico = 3,
        Lendario = 4,
        Sazonal = 5,
    }

    /// <summary>O que um item é (e em que espaço entra).</summary>
    public enum ItemKind : byte
    {
        Arma = 0,
        Armadura = 1,
        Botas = 2,
        Reliquia = 3,
        Bolsa = 4,
        Mochila = 5,
        BolsoMagico = 6,
        Consumivel = 7,
        /// <summary>Ouro, osso, ferro, cristal, chave, Olho da Hidra: empilham e ocupam casa na grade.</summary>
        Recurso = 8,
    }

    /// <summary>Espaços de equipamento. Consumíveis não têm espaço próprio: vão para a bolsa (1–5).</summary>
    public enum EquipSlot : byte
    {
        Arma = 0,
        Armadura = 1,
        Botas = 2,
        Reliquia = 3,
        Bolsa = 4,
        Mochila = 5,
        BolsoMagico = 6,
    }

    public enum ArmorWeight : byte { Leve = 0, Media = 1, Pesada = 2 }

    /// <summary>Habilidade de Q, definida pela armadura (só defesa ou furtividade).</summary>
    public enum ArmorAbility : byte { Nenhuma = 0, PassosDeSombra = 1, PeleDePedra = 2, Grito = 3 }

    /// <summary>Utilidade do E, definida pela Relíquia.</summary>
    public enum RelicAbility : byte { Nenhuma = 0, Lanterna = 1, Sino = 2 }

    public enum ConsumableEffect : byte { Nenhum = 0, PocaoDeVida = 1, PergaminhoBolaDeFogo = 2 }

    /// <summary>
    /// Um item: qual definição (índice no <see cref="ItemCatalog"/>), raridade e quantidade (consumíveis empilham).
    /// Def = -1 é "vazio". Só tipos simples: vai pela rede direto.
    /// </summary>
    [Serializable]
    public struct ItemStack : IEquatable<ItemStack>
    {
        public short Def;
        public Rarity Rarity;
        public byte Count;
        /// <summary>Casa do canto superior esquerdo na grade da mochila (só vale para itens na mochila).</summary>
        public byte X, Y;

        public static readonly ItemStack Empty = new() { Def = -1, Rarity = Rarity.Comum, Count = 0 };
        public bool IsEmpty => Def < 0 || Count == 0;

        public ItemStack(int def, Rarity rarity, int count = 1)
        {
            Def = (short)def;
            Rarity = rarity;
            Count = (byte)Mathf.Clamp(count, 0, 255);
            X = 0;
            Y = 0;
        }

        public ItemStack At(int x, int y)
        {
            ItemStack s = this;
            s.X = (byte)x;
            s.Y = (byte)y;
            return s;
        }

        public bool Equals(ItemStack other) => Def == other.Def && Rarity == other.Rarity && Count == other.Count && X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is ItemStack s && Equals(s);
        public override int GetHashCode() => (Def << 16) ^ ((int)Rarity << 8) ^ Count ^ (X << 20) ^ (Y << 26);
        public override string ToString() => IsEmpty ? "vazio" : $"#{Def} {Rarity} x{Count}";
    }

    /// <summary>Regras puras de raridade.</summary>
    public static class RarityRules
    {
        /// <summary>Ganho de poder por cor.</summary>
        public const float StepPerRarity = 0.09f;
        public const int Count = 6;

        /// <summary>Degrau de poder (Sazonal conta como Lendário).</summary>
        public static int PowerTier(Rarity r) => r == Rarity.Sazonal ? (int)Rarity.Lendario : (int)r;

        /// <summary>Multiplicador de poder: Comum 1,00; Incomum 1,09; Raro ~1,19; Épico ~1,30; Lendário/Sazonal ~1,41.</summary>
        public static float Multiplier(Rarity r) => Mathf.Pow(1f + StepPerRarity, PowerTier(r));

        public static Color Color(Rarity r) => r switch
        {
            Rarity.Comum => new Color(0.62f, 0.62f, 0.62f),
            Rarity.Incomum => new Color(0.30f, 0.80f, 0.30f),
            Rarity.Raro => new Color(0.25f, 0.50f, 1.00f),
            Rarity.Epico => new Color(0.65f, 0.30f, 0.90f),
            Rarity.Lendario => new Color(1.00f, 0.78f, 0.20f),
            _ => new Color(0.90f, 0.15f, 0.15f),
        };

        public static string Name(Rarity r) => r switch
        {
            Rarity.Comum => "Comum",
            Rarity.Incomum => "Incomum",
            Rarity.Raro => "Raro",
            Rarity.Epico => "Épico",
            Rarity.Lendario => "Lendário",
            _ => "Sazonal",
        };

        /// <summary>Espaços da bolsa de consumíveis: Comum 1 ... Lendário/Sazonal 5.</summary>
        public static int BagSlots(Rarity r) => Mathf.Clamp(PowerTier(r) + 1, 1, 5);

        /// <summary>Casas da grade da mochila (largura x altura). Ver <see cref="GridRules.Backpack"/>.</summary>
        public static int BackpackCapacity(Rarity r)
        {
            Vector2Int g = GridRules.Backpack(true, r);
            return g.x * g.y;
        }

        /// <summary>Itens seguros do bolso mágico: 1 a 4 (Comum 1 ... Épico ou mais 4).</summary>
        public static int PocketSlots(Rarity r) => 1 + Mathf.Min(PowerTier(r), 3);

        /// <summary>Sorteio de raridade de drop (pesos). Sazonal não cai de baú comum.</summary>
        public static Rarity Roll(System.Random rng, float luck)
        {
            // luck 0 = baú comum/esqueleto; 1 = baú do tesouro.
            float[] w = { 55f - 25f * luck, 27f, 12f + 8f * luck, 5f + 6f * luck, 1f + 3f * luck };
            float total = 0f;
            foreach (float x in w) total += x;
            double roll = rng.NextDouble() * total;
            for (int i = 0; i < w.Length; i++)
            {
                roll -= w[i];
                if (roll < 0) return (Rarity)i;
            }
            return Rarity.Lendario;
        }
    }

    /// <summary>
    /// Equipamento + mochila + bolsa + bolso de um jogador. Lógica pura (testável); o servidor é dono dela e o
    /// <c>PlayerEquipment</c> replica o resultado.
    /// </summary>
    public class Loadout
    {
        public const int SlotCount = 7;
        public const int MaxBagSlots = 5;

        public readonly ItemStack[] Equipped = new ItemStack[SlotCount];
        public readonly List<ItemStack> Backpack = new();
        public readonly ItemStack[] Bag = new ItemStack[MaxBagSlots];
        public readonly List<ItemStack> Pocket = new();

        private readonly ItemCatalog _catalog;

        public Loadout(ItemCatalog catalog)
        {
            _catalog = catalog;
            Clear();
        }

        public ItemCatalog Catalog => _catalog;

        public void Clear()
        {
            for (int i = 0; i < SlotCount; i++) Equipped[i] = ItemStack.Empty;
            for (int i = 0; i < MaxBagSlots; i++) Bag[i] = ItemStack.Empty;
            Backpack.Clear();
            Pocket.Clear();
        }

        public ItemStack Get(EquipSlot slot) => Equipped[(int)slot];
        public ItemDefinition DefOf(ItemStack s) => s.IsEmpty ? null : _catalog.Get(s.Def);
        public ItemDefinition DefOf(EquipSlot slot) => DefOf(Get(slot));

        public Vector2Int BackpackGrid => GridRules.Backpack(!Get(EquipSlot.Mochila).IsEmpty, Get(EquipSlot.Mochila).Rarity);
        public int BackpackCapacity => BackpackGrid.x * BackpackGrid.y;
        public int BagSlots => Get(EquipSlot.Bolsa).IsEmpty ? 0 : RarityRules.BagSlots(Get(EquipSlot.Bolsa).Rarity);
        public int PocketSlots => Get(EquipSlot.BolsoMagico).IsEmpty ? 0 : RarityRules.PocketSlots(Get(EquipSlot.BolsoMagico).Rarity);

        /// <summary>Casas ocupadas da mochila.</summary>
        public int BackpackUsedCells
        {
            get
            {
                int n = 0;
                foreach (ItemStack s in Backpack) { Vector2Int z = SizeOf(s); n += z.x * z.y; }
                return n;
            }
        }

        public Vector2Int SizeOf(ItemStack s)
        {
            ItemDefinition d = DefOf(s);
            return d != null ? d.GridSize : Vector2Int.one;
        }

        /// <summary>O item cabe com o canto em (x, y)? Ignora o item da mochila no índice <paramref name="ignore"/>.</summary>
        public bool Fits(ItemStack item, int x, int y, int ignore = -1) =>
            GridRules.Fits(Backpack, SizeOf, BackpackGrid, SizeOf(item), x, y, ignore);

        /// <summary>Primeira casa livre (linha por linha) onde o item cabe.</summary>
        public bool FindSpot(ItemStack item, out int x, out int y, int ignore = -1) =>
            GridRules.FindSpot(Backpack, SizeOf, BackpackGrid, SizeOf(item), out x, out y, ignore);

        /// <summary>Põe na mochila: na casa pedida se couber, senão na primeira livre. False se não couber.</summary>
        public bool PlaceInBackpack(ItemStack item, int x = -1, int y = -1)
        {
            if (item.IsEmpty) return false;
            if (x < 0 || y < 0 || !Fits(item, x, y))
                if (!FindSpot(item, out x, out y)) return false;
            Backpack.Add(item.At(x, y));
            return true;
        }

        /// <summary>Em que espaço um tipo de item entra (consumível não equipa).</summary>
        public static bool SlotFor(ItemKind kind, out EquipSlot slot)
        {
            slot = kind switch
            {
                ItemKind.Arma => EquipSlot.Arma,
                ItemKind.Armadura => EquipSlot.Armadura,
                ItemKind.Botas => EquipSlot.Botas,
                ItemKind.Reliquia => EquipSlot.Reliquia,
                ItemKind.Bolsa => EquipSlot.Bolsa,
                ItemKind.Mochila => EquipSlot.Mochila,
                ItemKind.BolsoMagico => EquipSlot.BolsoMagico,
                _ => EquipSlot.Arma,
            };
            return kind != ItemKind.Consumivel && kind != ItemKind.Recurso;
        }

        /// <summary>
        /// Põe um item achado: consumível empilha na bolsa se der, senão vai para a mochila (na casa pedida, se
        /// couber; senão na primeira livre). False se não coube.
        /// </summary>
        public bool AddFound(ItemStack item, int x = -1, int y = -1)
        {
            if (item.IsEmpty) return false;
            item = item.At(0, 0);
            ItemDefinition def = DefOf(item);
            if (def != null && def.Kind == ItemKind.Recurso)
            {
                Snapshot before = Save();
                if (AddResource(def.Resource, item.Count, x, y) == item.Count) return true;
                Restore(before);
                return false;
            }
            if (def != null && def.Kind == ItemKind.Consumivel && x < 0)
            {
                for (int i = 0; i < BagSlots; i++)
                {
                    ItemStack s = Bag[i];
                    if (!s.IsEmpty && s.Def == item.Def && s.Rarity == item.Rarity && s.Count + item.Count <= def.MaxStack)
                    {
                        Bag[i] = new ItemStack(s.Def, s.Rarity, s.Count + item.Count);
                        return true;
                    }
                }
                for (int i = 0; i < BagSlots; i++)
                {
                    if (!Bag[i].IsEmpty) continue;
                    Bag[i] = item;
                    return true;
                }
            }
            return PlaceInBackpack(item, x, y);
        }

        /// <summary>Move um item dentro da mochila para a casa (x, y).</summary>
        public bool MoveInBackpack(int index, int x, int y, out string error)
        {
            error = null;
            if (index < 0 || index >= Backpack.Count) { error = "item não existe"; return false; }
            if (!Fits(Backpack[index], x, y, index)) { error = "não cabe aí"; return false; }
            Backpack[index] = Backpack[index].At(x, y);
            return true;
        }

        /// <summary>
        /// Equipa o item da mochila no índice dado. O que estava no espaço volta para a mochila (na mesma casa, se
        /// couber; senão na primeira livre). Consumível vai para o primeiro espaço livre da bolsa.
        /// </summary>
        public bool EquipFromBackpack(int index, out string error)
        {
            error = null;
            if (index < 0 || index >= Backpack.Count) { error = "item não existe"; return false; }
            ItemStack item = Backpack[index];
            ItemDefinition def = DefOf(item);
            if (def == null) { error = "item desconhecido"; return false; }

            if (def.Kind == ItemKind.Consumivel)
            {
                for (int i = 0; i < BagSlots; i++)
                {
                    if (!Bag[i].IsEmpty) continue;
                    Bag[i] = item.At(0, 0);
                    Backpack.RemoveAt(index);
                    return true;
                }
                error = "bolsa cheia";
                return false;
            }

            if (!SlotFor(def.Kind, out EquipSlot slot)) { error = "isso não se equipa"; return false; }
            ItemStack old = Equipped[(int)slot];
            Backpack.RemoveAt(index);
            Equipped[(int)slot] = item.At(0, 0);
            if (!old.IsEmpty && !PlaceInBackpack(old, item.X, item.Y))
            {
                // Sem espaço para o que saiu: desfaz.
                Equipped[(int)slot] = old;
                Backpack.Insert(index, item);
                error = "sem espaço no armazenamento para trocar";
                return false;
            }
            TrimAfterContainerChange();
            return true;
        }

        /// <summary>
        /// Ctrl+clique no saque: equipa direto o item de fora. O que estava no espaço vai para o armazenamento; se não
        /// couber, sai em <paramref name="displaced"/> (o servidor devolve ao contêiner). Consumível vai para a bolsa
        /// de utilidades e recurso para o armazenamento, como um item achado.
        /// </summary>
        public bool EquipDirect(ItemStack item, out ItemStack displaced, out string error)
        {
            displaced = ItemStack.Empty;
            error = null;
            ItemDefinition def = DefOf(item);
            if (def == null) { error = "item desconhecido"; return false; }
            if (!SlotFor(def.Kind, out EquipSlot slot))
            {
                if (AddFound(item)) return true;
                error = "sem espaço";
                return false;
            }
            ItemStack old = Equipped[(int)slot];
            Equipped[(int)slot] = item.At(0, 0);
            TrimAfterContainerChange();
            if (!old.IsEmpty && !PlaceInBackpack(old)) displaced = old.At(0, 0);
            return true;
        }

        /// <summary>Tira um item do armazenamento (para guardar num contêiner).</summary>
        public bool TakeFromBackpack(int index, out ItemStack item)
        {
            item = ItemStack.Empty;
            if (index < 0 || index >= Backpack.Count) return false;
            item = Backpack[index].At(0, 0);
            Backpack.RemoveAt(index);
            return true;
        }

        /// <summary>
        /// Tira um equipamento e põe no armazenamento (na casa pedida ou na primeira livre). Vale para todos os
        /// espaços, inclusive arma (fica de mão vazia) e mochila (a grade encolhe). Se algo não couber depois da
        /// troca, nada muda e devolve "sem espaço".
        /// </summary>
        public bool Unequip(EquipSlot slot, out string error, int x = -1, int y = -1)
        {
            error = null;
            ItemStack item = Equipped[(int)slot];
            if (item.IsEmpty) { error = "espaço vazio"; return false; }
            Snapshot before = Save();
            Equipped[(int)slot] = ItemStack.Empty;
            List<ItemStack> overflow = TrimAfterContainerChange();
            if (overflow.Count > 0 || !PlaceInBackpack(item, x, y))
            {
                Restore(before);
                error = "sem espaço no armazenamento";
                return false;
            }
            return true;
        }

        private struct Snapshot
        {
            public ItemStack[] Equipped, Bag;
            public List<ItemStack> Backpack, Pocket;
        }

        private Snapshot Save() => new()
        {
            Equipped = (ItemStack[])Equipped.Clone(),
            Bag = (ItemStack[])Bag.Clone(),
            Backpack = new List<ItemStack>(Backpack),
            Pocket = new List<ItemStack>(Pocket),
        };

        private void Restore(Snapshot s)
        {
            Array.Copy(s.Equipped, Equipped, SlotCount);
            Array.Copy(s.Bag, Bag, MaxBagSlots);
            Backpack.Clear();
            Backpack.AddRange(s.Backpack);
            Pocket.Clear();
            Pocket.AddRange(s.Pocket);
            LastOverflow = new List<ItemStack>();
        }

        /// <summary>Tira um consumível da bolsa para a mochila.</summary>
        public bool UnequipBag(int bagIndex, out string error, int x = -1, int y = -1)
        {
            error = null;
            if (bagIndex < 0 || bagIndex >= MaxBagSlots || Bag[bagIndex].IsEmpty) { error = "espaço vazio"; return false; }
            if (!PlaceInBackpack(Bag[bagIndex], x, y)) { error = "armazenamento cheio"; return false; }
            Bag[bagIndex] = ItemStack.Empty;
            return true;
        }

        /// <summary>Consumível da mochila para um espaço da bolsa (vazio, ou empilha se for igual).</summary>
        public bool BackpackToBag(int index, int bagIndex, out string error)
        {
            error = null;
            if (index < 0 || index >= Backpack.Count) { error = "item não existe"; return false; }
            if (bagIndex < 0 || bagIndex >= BagSlots) { error = "espaço da bolsa fechado"; return false; }
            ItemStack item = Backpack[index];
            ItemDefinition def = DefOf(item);
            if (def == null || def.Kind != ItemKind.Consumivel) { error = "só consumível vai na bolsa"; return false; }
            ItemStack s = Bag[bagIndex];
            if (s.IsEmpty) Bag[bagIndex] = item.At(0, 0);
            else if (s.Def == item.Def && s.Rarity == item.Rarity && s.Count + item.Count <= def.MaxStack)
                Bag[bagIndex] = new ItemStack(s.Def, s.Rarity, s.Count + item.Count);
            else { error = "espaço da bolsa ocupado"; return false; }
            Backpack.RemoveAt(index);
            return true;
        }

        /// <summary>Item da mochila para o bolso mágico (seguro na morte).</summary>
        public bool BackpackToPocket(int index, out string error)
        {
            error = null;
            if (index < 0 || index >= Backpack.Count) { error = "item não existe"; return false; }
            if (Pocket.Count >= PocketSlots) { error = "bolso cheio"; return false; }
            Pocket.Add(Backpack[index].At(0, 0));
            Backpack.RemoveAt(index);
            return true;
        }

        /// <summary>Item do bolso mágico de volta para a mochila.</summary>
        public bool PocketToBackpack(int pocketIndex, out string error, int x = -1, int y = -1)
        {
            error = null;
            if (pocketIndex < 0 || pocketIndex >= Pocket.Count) { error = "item não existe"; return false; }
            if (!PlaceInBackpack(Pocket[pocketIndex], x, y)) { error = "armazenamento cheio"; return false; }
            Pocket.RemoveAt(pocketIndex);
            return true;
        }

        /// <summary>Gasta 1 do consumível no espaço da bolsa. Devolve a definição usada (null se não deu).</summary>
        public ItemDefinition UseBag(int bagIndex, out Rarity rarity)
        {
            rarity = Rarity.Comum;
            if (bagIndex < 0 || bagIndex >= BagSlots) return null;
            ItemStack s = Bag[bagIndex];
            if (s.IsEmpty) return null;
            ItemDefinition def = DefOf(s);
            if (def == null || def.Kind != ItemKind.Consumivel) return null;
            rarity = s.Rarity;
            Bag[bagIndex] = s.Count > 1 ? new ItemStack(s.Def, s.Rarity, s.Count - 1) : ItemStack.Empty;
            return def;
        }

        /// <summary>
        /// Depois de trocar bolsa ou mochila por uma menor: o que sai da bolsa vai para a mochila; item da mochila
        /// que ficou fora da grade (ou sobreposto) é reposto na primeira casa livre; o que não couber sai da lista
        /// (devolvido para o chamador largar no chão).
        /// </summary>
        public List<ItemStack> TrimAfterContainerChange()
        {
            var overflow = new List<ItemStack>();
            var homeless = new List<ItemStack>();
            for (int i = Backpack.Count - 1; i >= 0; i--)
            {
                if (Fits(Backpack[i], Backpack[i].X, Backpack[i].Y, i)) continue;
                homeless.Add(Backpack[i]);
                Backpack.RemoveAt(i);
            }
            for (int i = BagSlots; i < MaxBagSlots; i++)
            {
                if (Bag[i].IsEmpty) continue;
                homeless.Add(Bag[i]);
                Bag[i] = ItemStack.Empty;
            }
            foreach (ItemStack s in homeless)
                if (!PlaceInBackpack(s)) overflow.Add(s.At(0, 0));
            while (Pocket.Count > PocketSlots)
            {
                if (!PlaceInBackpack(Pocket[^1])) overflow.Add(Pocket[^1]);
                Pocket.RemoveAt(Pocket.Count - 1);
            }
            LastOverflow = overflow;
            return overflow;
        }

        // ---------- Recursos (ouro, osso...) como itens da grade ----------

        /// <summary>Índice no catálogo do item que representa o recurso (-1 se o catálogo não tiver).</summary>
        public int ResourceDef(ItemId id)
        {
            ItemDefinition[] items = _catalog.Items;
            for (int i = 0; i < items.Length; i++)
                if (items[i] != null && items[i].Kind == ItemKind.Recurso && items[i].Resource == id) return i;
            return -1;
        }

        /// <summary>Quanto do recurso o jogador carrega (armazenamento + bolso mágico).</summary>
        public int CountResource(ItemId id)
        {
            int def = ResourceDef(id), n = 0;
            if (def < 0) return 0;
            foreach (ItemStack s in Backpack) if (s.Def == def) n += s.Count;
            foreach (ItemStack s in Pocket) if (s.Def == def) n += s.Count;
            return n;
        }

        /// <summary>Quantidades de todos os recursos (índice = <see cref="ItemId"/>).</summary>
        public int[] ResourceCounts()
        {
            var counts = new int[LootSettings.ItemCount];
            for (int i = 0; i < counts.Length; i++) counts[i] = CountResource((ItemId)i);
            return counts;
        }

        /// <summary>
        /// Guarda o recurso: completa as pilhas que já existem e abre pilhas novas em casas livres. Devolve quanto
        /// coube (o resto fica onde estava).
        /// </summary>
        public int AddResource(ItemId id, int count, int x = -1, int y = -1)
        {
            int def = ResourceDef(id);
            if (def < 0 || count <= 0) return 0;
            int max = Mathf.Clamp(_catalog.Get(def).MaxStack, 1, 255), added = 0;
            for (int i = 0; i < Backpack.Count && count > 0; i++)
            {
                ItemStack s = Backpack[i];
                if (s.Def != def || s.Count >= max) continue;
                int n = Mathf.Min(count, max - s.Count);
                Backpack[i] = new ItemStack(def, s.Rarity, s.Count + n).At(s.X, s.Y);
                count -= n;
                added += n;
            }
            while (count > 0)
            {
                int n = Mathf.Min(count, max);
                if (!PlaceInBackpack(new ItemStack(def, Rarity.Comum, n), x, y)) break;
                x = y = -1;
                count -= n;
                added += n;
            }
            return added;
        }

        /// <summary>Gasta o recurso (primeiro do armazenamento, depois do bolso). False se não tiver o bastante.</summary>
        public bool RemoveResource(ItemId id, int count = 1)
        {
            if (count <= 0) return true;
            if (CountResource(id) < count) return false;
            int def = ResourceDef(id);
            count = TakeFrom(Backpack, def, count);
            TakeFrom(Pocket, def, count);
            return true;
        }

        private static int TakeFrom(List<ItemStack> list, int def, int count)
        {
            for (int i = list.Count - 1; i >= 0 && count > 0; i--)
            {
                ItemStack s = list[i];
                if (s.Def != def) continue;
                int n = Mathf.Min(count, s.Count);
                count -= n;
                if (n >= s.Count) list.RemoveAt(i);
                else list[i] = new ItemStack(def, s.Rarity, s.Count - n).At(s.X, s.Y);
            }
            return count;
        }

        /// <summary>Tira todos os recursos do armazenamento (o bolso mágico protege os dele). Devolve as quantidades.</summary>
        public int[] TakeAllResources()
        {
            var counts = new int[LootSettings.ItemCount];
            for (int i = Backpack.Count - 1; i >= 0; i--)
            {
                ItemDefinition d = DefOf(Backpack[i]);
                if (d == null || d.Kind != ItemKind.Recurso) continue;
                counts[(int)d.Resource] += Backpack[i].Count;
                Backpack.RemoveAt(i);
            }
            return counts;
        }

        /// <summary>O que sobrou na última troca de recipiente (o servidor larga no chão).</summary>
        public List<ItemStack> LastOverflow { get; private set; } = new();

        /// <summary>Atributos efetivos do equipamento atual.</summary>
        public EquipStats Stats() => EquipStats.From(this);
    }

    /// <summary>Números que saem do equipamento (calculados no servidor e mandados pelo estado do motor).</summary>
    public struct EquipStats
    {
        public Weapon Weapon;
        public float WeaponMultiplier;
        public ArmorAbility ArmorAbility;
        public float ArmorMultiplier;
        public int BonusHealth;
        public float MoveMultiplier;
        public float BootsMultiplier;
        public RelicAbility RelicAbility;
        public float RelicMultiplier;
        public bool HasBoots;
        /// <summary>Sem arma equipada: soco fraco.</summary>
        public bool Unarmed;

        public const float UnarmedMultiplier = 0.35f;

        /// <summary>Sem nada aplicado ainda (antes do servidor mandar): espada, sem bônus, com esquiva.</summary>
        public static EquipStats Default => new()
        {
            Weapon = Weapon.SwordAndShield, WeaponMultiplier = 1f, ArmorMultiplier = 1f, MoveMultiplier = 1f,
            BootsMultiplier = 1f, RelicMultiplier = 1f, HasBoots = true,
        };

        public static EquipStats From(Loadout l)
        {
            EquipStats s = Default;
            s.HasBoots = false;
            ItemDefinition weapon = l.DefOf(EquipSlot.Arma);
            if (weapon != null)
            {
                s.Weapon = weapon.Weapon;
                s.WeaponMultiplier = RarityRules.Multiplier(l.Get(EquipSlot.Arma).Rarity);
            }
            else
            {
                // Mão vazia: soco fraco (usa o golpe da espada com dano bem menor, sem bloqueio útil).
                s.Unarmed = true;
                s.WeaponMultiplier = UnarmedMultiplier;
            }
            ItemDefinition armor = l.DefOf(EquipSlot.Armadura);
            if (armor != null)
            {
                s.ArmorMultiplier = RarityRules.Multiplier(l.Get(EquipSlot.Armadura).Rarity);
                s.ArmorAbility = armor.ArmorAbility;
                s.BonusHealth = Mathf.RoundToInt(armor.BonusHealth * s.ArmorMultiplier);
                s.MoveMultiplier = armor.MoveMultiplier;
            }
            if (l.DefOf(EquipSlot.Botas) != null)
            {
                s.HasBoots = true;
                s.BootsMultiplier = RarityRules.Multiplier(l.Get(EquipSlot.Botas).Rarity);
            }
            ItemDefinition relic = l.DefOf(EquipSlot.Reliquia);
            if (relic != null)
            {
                s.RelicAbility = relic.RelicAbility;
                s.RelicMultiplier = RarityRules.Multiplier(l.Get(EquipSlot.Reliquia).Rarity);
            }
            return s;
        }
    }
}

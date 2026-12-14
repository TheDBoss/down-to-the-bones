using System.Collections.Generic;
using Game.Shared;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Etapa A: raridades, espaços, capacidades e loot em contêiner.</summary>
    public class ItemsTests
    {
        private ItemCatalog _c;

        [SetUp]
        public void SetUp() => _c = ItemCatalog.CreateDefaults();

        [Test]
        public void Multiplicador_sobe_9_por_cento_por_cor_e_sazonal_igual_lendario()
        {
            Assert.AreEqual(1f, RarityRules.Multiplier(Rarity.Comum), 1e-4f);
            Assert.AreEqual(1.09f, RarityRules.Multiplier(Rarity.Incomum), 1e-4f);
            Assert.AreEqual(1.09f * 1.09f, RarityRules.Multiplier(Rarity.Raro), 1e-4f);
            Assert.AreEqual(RarityRules.Multiplier(Rarity.Lendario), RarityRules.Multiplier(Rarity.Sazonal), 1e-6f);
            for (int i = 1; i <= (int)Rarity.Lendario; i++)
                Assert.Greater(RarityRules.Multiplier((Rarity)i), RarityRules.Multiplier((Rarity)(i - 1)));
        }

        [Test]
        public void Capacidades_da_bolsa_mochila_e_bolso()
        {
            Assert.AreEqual(1, RarityRules.BagSlots(Rarity.Comum));
            Assert.AreEqual(5, RarityRules.BagSlots(Rarity.Lendario));
            Assert.AreEqual(5, RarityRules.BagSlots(Rarity.Sazonal));
            Assert.AreEqual(1, RarityRules.PocketSlots(Rarity.Comum));
            Assert.AreEqual(4, RarityRules.PocketSlots(Rarity.Lendario));
            Assert.Less(RarityRules.BackpackCapacity(Rarity.Comum), RarityRules.BackpackCapacity(Rarity.Raro));
        }

        [Test]
        public void Equipar_troca_com_o_que_estava_e_atributos_mudam()
        {
            var l = new Loadout(_c);
            l.Equipped[(int)EquipSlot.Mochila] = _c.Stack("mochila", Rarity.Comum);
            l.Equipped[(int)EquipSlot.Arma] = _c.Stack("espada_escudo", Rarity.Comum);
            l.Equipped[(int)EquipSlot.Armadura] = _c.Stack("armadura_media", Rarity.Comum);
            l.Backpack.Add(_c.Stack("armadura_pesada", Rarity.Epico));

            Assert.IsTrue(l.EquipFromBackpack(0, out _));
            Assert.AreEqual(_c.IndexOf("armadura_pesada"), l.Get(EquipSlot.Armadura).Def);
            Assert.AreEqual(1, l.Backpack.Count);
            Assert.AreEqual(_c.IndexOf("armadura_media"), l.Backpack[0].Def);

            EquipStats s = l.Stats();
            Assert.AreEqual(ArmorAbility.Grito, s.ArmorAbility);
            Assert.AreEqual(UnityEngine.Mathf.RoundToInt(40 * RarityRules.Multiplier(Rarity.Epico)), s.BonusHealth);
        }

        [Test]
        public void Uma_arma_so_e_ela_nao_sai_vazia()
        {
            var l = new Loadout(_c);
            l.Equipped[(int)EquipSlot.Arma] = _c.Stack("espada_escudo", Rarity.Comum);
            l.Backpack.Add(_c.Stack("cajado", Rarity.Raro));
            Assert.IsFalse(l.Unequip(EquipSlot.Arma, out _));
            Assert.IsTrue(l.EquipFromBackpack(0, out _));
            EquipStats s = l.Stats();
            Assert.AreEqual(Weapon.Staff, s.Weapon);
            Assert.AreEqual(RarityRules.Multiplier(Rarity.Raro), s.WeaponMultiplier, 1e-4f);
        }

        [Test]
        public void Mochila_cheia_recusa_e_consumivel_vai_para_a_bolsa()
        {
            var l = new Loadout(_c);
            l.Equipped[(int)EquipSlot.Mochila] = _c.Stack("mochila", Rarity.Comum);
            l.Equipped[(int)EquipSlot.Bolsa] = _c.Stack("bolsa", Rarity.Incomum); // 2 espaços
            Assert.IsTrue(l.AddFound(_c.Stack("pocao_vida", Rarity.Comum)));
            Assert.AreEqual(_c.IndexOf("pocao_vida"), l.Bag[0].Def);
            Assert.IsTrue(l.AddFound(_c.Stack("pocao_vida", Rarity.Comum)));
            Assert.AreEqual(2, l.Bag[0].Count, "empilha");

            int cap = l.BackpackCapacity;
            for (int i = 0; i < cap; i++) Assert.IsTrue(l.AddFound(_c.Stack("botas_comuns", Rarity.Comum)));
            Assert.IsFalse(l.AddFound(_c.Stack("botas_comuns", Rarity.Raro)));
        }

        [Test]
        public void Bolsa_menor_devolve_o_que_sobra_para_a_mochila()
        {
            var l = new Loadout(_c);
            l.Equipped[(int)EquipSlot.Mochila] = _c.Stack("mochila", Rarity.Comum);
            l.Equipped[(int)EquipSlot.Bolsa] = _c.Stack("bolsa", Rarity.Raro); // 3 espaços
            l.Bag[0] = _c.Stack("pocao_vida", Rarity.Comum);
            l.Bag[2] = _c.Stack("pergaminho_fogo", Rarity.Comum);
            l.Backpack.Add(_c.Stack("bolsa", Rarity.Comum)); // 1 espaço
            Assert.IsTrue(l.EquipFromBackpack(0, out _));
            Assert.AreEqual(1, l.BagSlots);
            Assert.IsTrue(l.Bag[2].IsEmpty);
            Assert.IsTrue(l.Backpack.Exists(s => s.Def == _c.IndexOf("pergaminho_fogo")));
        }

        [Test]
        public void Usar_consumivel_gasta_um()
        {
            var l = new Loadout(_c);
            l.Equipped[(int)EquipSlot.Bolsa] = _c.Stack("bolsa", Rarity.Comum);
            l.Bag[0] = _c.Stack("pocao_vida", Rarity.Raro, 2);
            ItemDefinition d = l.UseBag(0, out Rarity r);
            Assert.AreEqual(ConsumableEffect.PocaoDeVida, d.Effect);
            Assert.AreEqual(Rarity.Raro, r);
            Assert.AreEqual(1, l.Bag[0].Count);
            l.UseBag(0, out _);
            Assert.IsTrue(l.Bag[0].IsEmpty);
            Assert.IsNull(l.UseBag(0, out _));
            Assert.IsNull(l.UseBag(3, out _), "espaço bloqueado pela raridade da bolsa");
        }

        [Test]
        public void Revelacao_demora_mais_para_raridade_alta()
        {
            Assert.AreEqual(0.6f, ContainerRules.RevealSeconds(Rarity.Comum), 1e-4f);
            Assert.LessOrEqual(ContainerRules.RevealSeconds(Rarity.Sazonal), 1.2f + 1e-4f);
            for (int i = 1; i < RarityRules.Count; i++)
                Assert.Greater(ContainerRules.RevealSeconds((Rarity)i), ContainerRules.RevealSeconds((Rarity)(i - 1)));
            Assert.AreEqual(18, ContainerRules.RevealTicks(Rarity.Comum, 1f / 30f));
        }

        [Test]
        public void Sorteio_do_conteiner_e_deterministico_e_tesouro_e_mais_raro()
        {
            List<ItemStack> a = ContainerRules.RollItems(_c, LootSource.TreasureChest, new System.Random(5));
            List<ItemStack> b = ContainerRules.RollItems(_c, LootSource.TreasureChest, new System.Random(5));
            CollectionAssert.AreEqual(a, b);
            Assert.GreaterOrEqual(a.Count, 2);

            var rng = new System.Random(1);
            int rareTreasure = 0, rareCommon = 0;
            for (int i = 0; i < 4000; i++)
            {
                if (RarityRules.Roll(rng, 1f) >= Rarity.Raro) rareTreasure++;
                if (RarityRules.Roll(rng, 0f) >= Rarity.Raro) rareCommon++;
            }
            Assert.Greater(rareTreasure, rareCommon);
        }

        [Test]
        public void Linha_de_conteiner_pega_some()
        {
            LootEntry e = LootEntry.OfItem(_c.Stack("lanterna", Rarity.Epico));
            Assert.IsFalse(e.IsResource);
            Assert.AreEqual(Rarity.Epico, e.Rarity);
            Assert.IsTrue(e.AsTaken().Taken);
            LootEntry gold = LootEntry.OfResource(ItemId.Gold, 12);
            Assert.IsTrue(gold.IsResource);
            Assert.AreEqual(12, gold.Amount);
        }

        [Test]
        public void Botas_melhores_recarregam_mais_rapido()
        {
            Assert.AreEqual(30, AbilityRules.DodgeCooldownTicks(30, 1f));
            Assert.Less(AbilityRules.DodgeCooldownTicks(30, RarityRules.Multiplier(Rarity.Lendario)), 30);
        }
    }
}

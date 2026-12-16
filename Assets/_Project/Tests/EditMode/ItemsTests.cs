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
        public void Arma_sai_e_fica_de_mao_vazia_com_soco_fraco()
        {
            var l = new Loadout(_c);
            l.Equipped[(int)EquipSlot.Arma] = _c.Stack("espada_escudo", Rarity.Comum);
            l.Backpack.Add(_c.Stack("cajado", Rarity.Raro));
            Assert.IsTrue(l.EquipFromBackpack(0, out _));
            EquipStats s = l.Stats();
            Assert.AreEqual(Weapon.Staff, s.Weapon);
            Assert.AreEqual(RarityRules.Multiplier(Rarity.Raro), s.WeaponMultiplier, 1e-4f);

            Assert.IsTrue(l.Unequip(EquipSlot.Arma, out _), "a arma pode sair");
            Assert.IsTrue(l.Get(EquipSlot.Arma).IsEmpty);
            s = l.Stats();
            Assert.IsTrue(s.Unarmed);
            Assert.AreEqual(EquipStats.UnarmedMultiplier, s.WeaponMultiplier, 1e-4f);
        }

        [Test]
        public void Mochila_sai_quando_tudo_cabe_e_recusa_quando_nao_cabe()
        {
            var l = new Loadout(_c);
            l.Equipped[(int)EquipSlot.Mochila] = _c.Stack("mochila", Rarity.Comum); // 5x3
            Assert.IsTrue(l.Unequip(EquipSlot.Mochila, out _), "vazia: sai e vira item 2x2 na grade 4x2");
            Assert.AreEqual(new UnityEngine.Vector2Int(4, 2), l.BackpackGrid);
            Assert.AreEqual(1, l.Backpack.Count);

            Assert.IsTrue(l.EquipFromBackpack(0, out _));
            for (int i = 0; i < 8; i++) Assert.IsTrue(l.AddFound(_c.Stack("lanterna", Rarity.Comum)));
            int before = l.Backpack.Count;
            Assert.IsFalse(l.Unequip(EquipSlot.Mochila, out string err), "8 lanternas + a mochila 2x2 não cabem em 4x2");
            Assert.IsNotNull(err);
            Assert.IsFalse(l.Get(EquipSlot.Mochila).IsEmpty, "nada mudou");
            Assert.AreEqual(before, l.Backpack.Count);
        }

        [Test]
        public void Recursos_empilham_e_ocupam_casa()
        {
            var l = new Loadout(_c); // sem mochila: 4x2 = 8 casas
            Assert.GreaterOrEqual(l.ResourceDef(ItemId.Gold), 0);
            Assert.AreEqual(350, l.AddResource(ItemId.Gold, 350));
            Assert.AreEqual(2, l.Backpack.Count, "200 por casa: 2 pilhas");
            Assert.IsFalse(l.EquipFromBackpack(0, out _), "recurso não se equipa");
            Assert.AreEqual(350, l.CountResource(ItemId.Gold));
            Assert.AreEqual(50, l.AddResource(ItemId.Gold, 50), "completa a pilha que já existe");
            Assert.AreEqual(2, l.Backpack.Count);

            for (int i = 0; i < 6; i++) Assert.IsTrue(l.AddFound(_c.Stack("lanterna", Rarity.Comum)));
            Assert.AreEqual(0, l.AddResource(ItemId.Bone, 3), "sem casa livre não cabe");

            Assert.IsTrue(l.RemoveResource(ItemId.Gold, 1));
            Assert.AreEqual(399, l.CountResource(ItemId.Gold));
            int[] all = l.TakeAllResources();
            Assert.AreEqual(399, all[(int)ItemId.Gold]);
            Assert.AreEqual(0, l.CountResource(ItemId.Gold));
        }

        [Test]
        public void Ctrl_no_saque_equipa_e_devolve_o_que_saiu()
        {
            var l = new Loadout(_c); // 4x2
            l.Equipped[(int)EquipSlot.Armadura] = _c.Stack("armadura_media", Rarity.Comum);
            for (int i = 0; i < 8; i++) Assert.IsTrue(l.AddFound(_c.Stack("lanterna", Rarity.Comum)));
            Assert.IsTrue(l.EquipDirect(_c.Stack("armadura_pesada", Rarity.Raro), out ItemStack displaced, out _));
            Assert.AreEqual(_c.IndexOf("armadura_pesada"), l.Get(EquipSlot.Armadura).Def);
            Assert.AreEqual(_c.IndexOf("armadura_media"), displaced.Def, "armazenamento cheio: a velha volta para o contêiner");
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
            for (int i = 0; i < cap; i++) Assert.IsTrue(l.AddFound(_c.Stack("lanterna", Rarity.Comum)), "relíquia ocupa 1 casa");
            Assert.IsFalse(l.AddFound(_c.Stack("lanterna", Rarity.Raro)));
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
        public void Grade_tamanhos_e_armazenamento_por_raridade()
        {
            Assert.AreEqual(new UnityEngine.Vector2Int(1, 2), GridRules.Size(ItemKind.Arma));
            Assert.AreEqual(new UnityEngine.Vector2Int(2, 2), GridRules.Size(ItemKind.Armadura));
            Assert.AreEqual(new UnityEngine.Vector2Int(2, 2), GridRules.Size(ItemKind.Mochila));
            Assert.AreEqual(new UnityEngine.Vector2Int(1, 1), GridRules.Size(ItemKind.Botas));
            Assert.AreEqual(new UnityEngine.Vector2Int(1, 1), GridRules.Size(ItemKind.Consumivel));
            Assert.AreEqual(new UnityEngine.Vector2Int(1, 1), GridRules.Size(ItemKind.Recurso));
            Assert.AreEqual(new UnityEngine.Vector2Int(4, 2), GridRules.Backpack(false, Rarity.Comum));
            Assert.AreEqual(new UnityEngine.Vector2Int(5, 3), GridRules.Backpack(true, Rarity.Comum));
            Assert.AreEqual(new UnityEngine.Vector2Int(7, 4), GridRules.Backpack(true, Rarity.Lendario));
        }

        [Test]
        public void Grade_nao_deixa_sobrepor_nem_sair_da_mochila()
        {
            var l = new Loadout(_c);
            l.Equipped[(int)EquipSlot.Mochila] = _c.Stack("mochila", Rarity.Comum); // 5x3
            Assert.IsTrue(l.AddFound(_c.Stack("armadura_media", Rarity.Comum), 0, 0)); // 2x2 em (0,0)
            Assert.IsFalse(l.Fits(_c.Stack("cajado", Rarity.Comum), 1, 1), "sobrepõe a armadura");
            Assert.IsFalse(l.Fits(_c.Stack("cajado", Rarity.Comum), 4, 2), "1x2 sai por baixo");
            Assert.IsTrue(l.AddFound(_c.Stack("cajado", Rarity.Comum), 2, 1));
            Assert.AreEqual(2, l.Backpack[1].X);
            Assert.AreEqual(1, l.Backpack[1].Y);
            Assert.IsFalse(l.MoveInBackpack(1, 1, 0, out _), "cai em cima da armadura");
            Assert.IsTrue(l.MoveInBackpack(1, 4, 0, out _));
            Assert.AreEqual(6, l.BackpackUsedCells);
        }

        [Test]
        public void Item_grande_nao_cabe_quando_sobram_casas_soltas()
        {
            var l = new Loadout(_c); // sem mochila: 4x2
            Assert.IsTrue(l.AddFound(_c.Stack("lanterna", Rarity.Comum), 1, 0));
            Assert.IsTrue(l.AddFound(_c.Stack("lanterna", Rarity.Comum), 2, 1));
            Assert.IsFalse(l.AddFound(_c.Stack("armadura_media", Rarity.Comum)), "sobram 6 casas, mas não um bloco 2x2");
            Assert.IsTrue(l.AddFound(_c.Stack("cajado", Rarity.Comum)), "1x2 cabe na coluna 0");
        }

        [Test]
        public void Bolso_magico_e_bolsa_recebem_da_mochila()
        {
            var l = new Loadout(_c);
            l.Equipped[(int)EquipSlot.Mochila] = _c.Stack("mochila", Rarity.Comum);
            l.Equipped[(int)EquipSlot.Bolsa] = _c.Stack("bolsa", Rarity.Incomum);
            l.Equipped[(int)EquipSlot.BolsoMagico] = _c.Stack("bolso_magico", Rarity.Comum); // 1 item
            l.PlaceInBackpack(_c.Stack("lanterna", Rarity.Raro));
            l.PlaceInBackpack(_c.Stack("pocao_vida", Rarity.Comum));
            Assert.IsTrue(l.BackpackToPocket(0, out _));
            Assert.AreEqual(1, l.Pocket.Count);
            Assert.IsFalse(l.BackpackToPocket(0, out _), "bolso cheio");
            Assert.IsTrue(l.BackpackToBag(0, 1, out _));
            Assert.AreEqual(_c.IndexOf("pocao_vida"), l.Bag[1].Def);
            Assert.AreEqual(0, l.Backpack.Count);
            Assert.IsTrue(l.PocketToBackpack(0, out _, 3, 2));
            Assert.AreEqual(3, l.Backpack[0].X);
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

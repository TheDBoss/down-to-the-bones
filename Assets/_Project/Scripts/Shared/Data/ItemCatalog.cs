using System.Collections.Generic;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>Lista de todos os itens. O índice na lista é o que vai pela rede (ItemStack.Def).</summary>
    [CreateAssetMenu(menuName = "Down to the Bones/Catálogo de itens")]
    public class ItemCatalog : ScriptableObject
    {
        public ItemDefinition[] Items = new ItemDefinition[0];

        public ItemDefinition Get(int index) => index >= 0 && index < Items.Length ? Items[index] : null;

        public int IndexOf(string id)
        {
            for (int i = 0; i < Items.Length; i++)
                if (Items[i] != null && Items[i].Id == id) return i;
            return -1;
        }

        public ItemStack Stack(string id, Rarity rarity, int count = 1) => new(IndexOf(id), rarity, count);

        public string Describe(ItemStack s)
        {
            ItemDefinition d = Get(s.Def);
            if (s.IsEmpty || d == null) return "vazio";
            string count = s.Count > 1 ? $" x{s.Count}" : "";
            return $"{d.DisplayName} ({RarityRules.Name(s.Rarity)}){count}";
        }

        /// <summary>Índices de todos os itens de um tipo (para sortear drops).</summary>
        public List<int> OfKind(ItemKind kind)
        {
            var list = new List<int>();
            for (int i = 0; i < Items.Length; i++)
                if (Items[i] != null && Items[i].Kind == kind) list.Add(i);
            return list;
        }

        private static ItemCatalog _defaults;

        /// <summary>Catálogo da Etapa A, montado em código (o asset gerado no editor tem o mesmo conteúdo).</summary>
        public static ItemCatalog Defaults => _defaults != null ? _defaults : _defaults = CreateDefaults();

        public static ItemCatalog CreateDefaults()
        {
            var c = CreateInstance<ItemCatalog>();
            c.name = "Itens (padrão)";
            c.Items = DefaultItems().ToArray();
            return c;
        }

        private static void AddResource(List<ItemDefinition> list, ItemId id, string key, int maxStack, string description)
        {
            ItemDefinition d = ItemDefinition.Make(key, LootSettings.Name(id), ItemKind.Recurso);
            d.Resource = id;
            d.MaxStack = maxStack;
            d.Description = description;
            list.Add(d);
        }

        public static List<ItemDefinition> DefaultItems()
        {
            var list = new List<ItemDefinition>();

            ItemDefinition sword = ItemDefinition.Make("espada_escudo", "Espada e escudo", ItemKind.Arma);
            sword.Weapon = Weapon.SwordAndShield;
            sword.Description = "Esquerdo: golpe em combo. Direito: bloqueio frontal.";
            list.Add(sword);

            ItemDefinition staff = ItemDefinition.Make("cajado", "Cajado", ItemKind.Arma);
            staff.Weapon = Weapon.Staff;
            staff.Description = "Esquerdo: disparo. Direito: Barreira (provisória, bloqueio frontal).";
            list.Add(staff);

            ItemDefinition light = ItemDefinition.Make("armadura_leve", "Armadura leve", ItemKind.Armadura);
            light.Weight = ArmorWeight.Leve;
            light.ArmorAbility = ArmorAbility.PassosDeSombra;
            light.BonusHealth = 10;
            light.MoveMultiplier = 1.05f;
            light.Description = "Q: Passos de Sombra (monstros perdem você de vista e você anda mais rápido).";
            list.Add(light);

            ItemDefinition medium = ItemDefinition.Make("armadura_media", "Armadura média", ItemKind.Armadura);
            medium.Weight = ArmorWeight.Media;
            medium.ArmorAbility = ArmorAbility.PeleDePedra;
            medium.BonusHealth = 25;
            medium.Description = "Q: Pele de Pedra (recebe metade do dano por alguns segundos).";
            list.Add(medium);

            ItemDefinition heavy = ItemDefinition.Make("armadura_pesada", "Armadura pesada", ItemKind.Armadura);
            heavy.Weight = ArmorWeight.Pesada;
            heavy.ArmorAbility = ArmorAbility.Grito;
            heavy.BonusHealth = 40;
            heavy.MoveMultiplier = 0.93f;
            heavy.Description = "Q: Grito (inimigos perto ficam lentos e se afastam).";
            list.Add(heavy);

            ItemDefinition boots = ItemDefinition.Make("botas_comuns", "Botas Comuns", ItemKind.Botas);
            boots.Description = "Espaço: esquiva curta. Raridade maior = recarga menor.";
            list.Add(boots);

            ItemDefinition lantern = ItemDefinition.Make("lanterna", "Lanterna", ItemKind.Reliquia);
            lantern.RelicAbility = RelicAbility.Lanterna;
            lantern.Description = "E: a tocha ilumina muito mais longe por alguns segundos.";
            list.Add(lantern);

            ItemDefinition bell = ItemDefinition.Make("sino", "Sino dos Ossos", ItemKind.Reliquia);
            bell.RelicAbility = RelicAbility.Sino;
            bell.Description = "E: revela os monstros por perto por alguns segundos.";
            list.Add(bell);

            ItemDefinition bag = ItemDefinition.Make("bolsa", "Bolsa de utilidades", ItemKind.Bolsa);
            bag.Description = "Raridade = espaços nas teclas 1 a 5.";
            list.Add(bag);

            ItemDefinition backpack = ItemDefinition.Make("mochila", "Mochila", ItemKind.Mochila);
            backpack.Description = "Aumenta o armazenamento. Raridade = mais casas.";
            list.Add(backpack);

            ItemDefinition pocket = ItemDefinition.Make("bolso_magico", "Bolso mágico", ItemKind.BolsoMagico);
            pocket.Description = "Guarda de 1 a 4 itens seguros (regra de morte na Etapa C).";
            list.Add(pocket);

            ItemDefinition potion = ItemDefinition.Make("pocao_vida", "Poção de vida", ItemKind.Consumivel);
            potion.Effect = ConsumableEffect.PocaoDeVida;
            potion.Power = 40;
            potion.Description = "Cura ao longo de 2 s.";
            list.Add(potion);

            ItemDefinition scroll = ItemDefinition.Make("pergaminho_fogo", "Pergaminho de bola de fogo", ItemKind.Consumivel);
            scroll.Effect = ConsumableEffect.PergaminhoBolaDeFogo;
            scroll.Power = 35;
            scroll.MaxStack = 2;
            scroll.Description = "Lança uma bola de fogo no cursor (uso único).";
            list.Add(scroll);

            // Recursos viram itens de 1x1 que empilham (no fim da lista: os índices de cima vão pela rede).
            AddResource(list, ItemId.Gold, "ouro", 200, "Moeda. Ocupa espaço no armazenamento; 200 por casa.");
            AddResource(list, ItemId.Bone, "osso", 20, "Material.");
            AddResource(list, ItemId.Iron, "ferro", 20, "Material.");
            AddResource(list, ItemId.Crystal, "cristal", 10, "Material raro.");
            AddResource(list, ItemId.Key, "chave", 1, "Abre a sala do Tesouro.");
            AddResource(list, ItemId.Sigil, "olho_hidra", 1, "No altar da sala de Combate, invoca as Falsas Hidras.");

            return list;
        }
    }
}

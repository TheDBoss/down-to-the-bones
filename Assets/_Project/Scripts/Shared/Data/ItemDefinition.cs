using System.Collections.Generic;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Definição de um item (o "molde"). A raridade é do item achado, não da definição: os números daqui são os
    /// do Comum, multiplicados por <see cref="RarityRules.Multiplier"/>.
    /// Gerado pelo editor em Assets/_Project/Data/Items (Down to the Bones > Fase 0 > Gerar itens).
    /// </summary>
    [CreateAssetMenu(menuName = "Down to the Bones/Item")]
    public class ItemDefinition : ScriptableObject
    {
        public string Id = "item";
        public string DisplayName = "Item";
        public ItemKind Kind;
        [TextArea] public string Description = "";

        [Header("Arma")]
        public Weapon Weapon;

        [Header("Armadura")]
        public ArmorWeight Weight;
        public ArmorAbility ArmorAbility;
        [Tooltip("Vida extra no Comum.")] public int BonusHealth;
        [Tooltip("Velocidade de andar (1 = normal).")] public float MoveMultiplier = 1f;

        [Header("Relíquia")]
        public RelicAbility RelicAbility;

        [Header("Consumível")]
        public ConsumableEffect Effect;
        public int MaxStack = 3;
        [Tooltip("Cura (poção) ou dano (pergaminho) no Comum.")] public int Power;

        public static ItemDefinition Make(string id, string name, ItemKind kind)
        {
            var d = CreateInstance<ItemDefinition>();
            d.name = id;
            d.Id = id;
            d.DisplayName = name;
            d.Kind = kind;
            return d;
        }
    }
}

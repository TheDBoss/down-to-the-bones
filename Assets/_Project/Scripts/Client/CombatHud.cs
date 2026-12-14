using Game.Net;
using Game.Shared;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// Barra de habilidades do jogador local (Etapa A): arma, Q (armadura), E (Relíquia), Espaço (botas) e
    /// 1–5 (bolsa), com recarga e moldura na cor da raridade. Mostra também os monstros revelados pelo Sino.
    /// </summary>
    public class CombatHud : MonoBehaviour
    {
        private PlayerMotor _motor;
        private PlayerMagic _magic;
        private PlayerEquipment _equipment;
        private Transform _cached;
        private GUIStyle _small;
        private GUIStyle _key;

        private const float Size = 54f;
        private const float Gap = 6f;

        private void OnGUI()
        {
            Transform local = LocalPlayer.Current;
            if (local == null) return;
            if (local != _cached)
            {
                _cached = local;
                _motor = local.GetComponent<PlayerMotor>();
                _magic = local.GetComponent<PlayerMagic>();
                _equipment = local.GetComponent<PlayerEquipment>();
            }
            if (_motor == null || _equipment == null) return;
            _small ??= new GUIStyle(GUI.skin.label) { fontSize = 10, alignment = TextAnchor.LowerCenter, wordWrap = true };
            _key ??= new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };

            DrawRevealedMonsters();

            int slots = 3 + 5;
            float width = slots * Size + (slots - 1) * Gap + 2 * Gap;
            float x = (Screen.width - width) / 2f + Gap;
            float y = Screen.height - Size - 16f;

            // Arma e mana (o cajado ainda usa mana no disparo).
            ItemStack weapon = _equipment.Equipped(EquipSlot.Arma);
            ItemDefinition weaponDef = _equipment.Def(weapon);
            string weaponText = weaponDef != null ? $"{weaponDef.DisplayName} ({RarityRules.Name(weapon.Rarity)})" : "sem arma";
            string right = _motor.CurrentWeapon == Weapon.Staff ? "Barreira" : "bloqueio";
            GUI.Label(new Rect(x, y - 40f, 420f, 20f), $"Arma: {weaponText}   [esq] ataque  [dir] {right}");
            if (_magic != null && _motor.CurrentWeapon == Weapon.Staff)
            {
                float fill = _magic.MaxMana > 0f ? Mathf.Clamp01(_magic.Mana / _magic.MaxMana) : 0f;
                DrawBar(new Rect(x, y - 18f, 160f, 8f), fill, new Color(0.25f, 0.45f, 1f));
            }

            EquipStats stats = _motor.Stats;
            Slot(ref x, y, "Q", AbilityRules.ArmorName(stats.ArmorAbility), _equipment.Equipped(EquipSlot.Armadura),
                _motor.ArmorCooldownSeconds, AbilityRules.ArmorCooldown(stats.ArmorAbility), _motor.ArmorActive);
            Slot(ref x, y, "E", AbilityRules.RelicName(stats.RelicAbility), _equipment.Equipped(EquipSlot.Reliquia),
                _motor.RelicCooldownSeconds, AbilityRules.RelicCooldown(stats.RelicAbility), _motor.RelicActive);
            Slot(ref x, y, "Esp", stats.HasBoots ? "Esquiva" : "sem botas", _equipment.Equipped(EquipSlot.Botas),
                _motor.DodgeCooldownSeconds, 1f, _motor.IsDodging);

            int bagSlots = _equipment.BagSlots;
            for (int i = 0; i < 5; i++)
            {
                ItemStack s = i < _equipment.Bag.Count ? _equipment.Bag[i] : ItemStack.Empty;
                bool locked = i >= bagSlots;
                ItemDefinition def = _equipment.Def(s);
                string name = locked ? "bloqueado" : def != null ? $"{Short(def)} x{s.Count}" : "vazio";
                Slot(ref x, y, (i + 1).ToString(), name, locked ? ItemStack.Empty : s, locked ? 0f : _motor.ItemCooldownSeconds,
                    AbilityRules.ItemCooldown, false, locked);
            }
        }

        private static string Short(ItemDefinition def) => def.Effect switch
        {
            ConsumableEffect.PocaoDeVida => "Poção",
            ConsumableEffect.PergaminhoBolaDeFogo => "Bola de fogo",
            _ => def.DisplayName,
        };

        private void Slot(ref float x, float y, string key, string name, ItemStack item, float cooldown, float maxCooldown,
            bool active, bool locked = false)
        {
            var r = new Rect(x, y, Size, Size);
            x += Size + Gap;
            Color frame = item.IsEmpty ? new Color(0.25f, 0.25f, 0.25f) : RarityRules.Color(item.Rarity);
            Fill(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), active ? Color.white : frame);
            Fill(r, locked ? new Color(0.05f, 0.05f, 0.05f, 0.9f) : new Color(0.08f, 0.08f, 0.1f, 0.85f));
            if (cooldown > 0.05f && maxCooldown > 0f)
                Fill(new Rect(r.x, r.y, r.width, r.height * Mathf.Clamp01(cooldown / maxCooldown)), new Color(0f, 0f, 0f, 0.6f));
            GUI.Label(new Rect(r.x + 3f, r.y + 1f, r.width, 16f), key, _key);
            GUI.Label(new Rect(r.x + 1f, r.y, r.width - 2f, r.height - 2f), name, _small);
            if (cooldown > 0.05f) GUI.Label(new Rect(r.x, r.y + 14f, r.width, 18f), $"{cooldown:F1}", _key);
        }

        /// <summary>Sino dos Ossos: marca os esqueletos por perto, mesmo atrás das paredes.</summary>
        private void DrawRevealedMonsters()
        {
            if (!_motor.RelicActive || _motor.Stats.RelicAbility != RelicAbility.Sino) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            foreach (Monster m in Monster.All)
            {
                if (m == null || m.IsDead) continue;
                if ((m.transform.position - _cached.position).sqrMagnitude > AbilityRules.BellRadius * AbilityRules.BellRadius) continue;
                Vector3 sp = cam.WorldToScreenPoint(m.transform.position + Vector3.up * 2.2f);
                if (sp.z <= 0f) continue;
                Fill(new Rect(sp.x - 6f, Screen.height - sp.y - 6f, 12f, 12f), new Color(1f, 0.85f, 0.3f, 0.9f));
            }
        }

        private static void Fill(Rect r, Color c)
        {
            Color previous = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static void DrawBar(Rect r, float fill, Color color)
        {
            Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), Color.black);
            Fill(new Rect(r.x, r.y, r.width * fill, r.height), color);
        }
    }
}

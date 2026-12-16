using Game.Net;
using Game.Shared;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// HUD de combate no estilo Nanquim (direção A): vida numa tira de papel com sangue hachurado e, embaixo,
    /// a barra de ações: Esq (arma) e Dir (habilidade da arma) | Q armadura, E Relíquia, Espaço botas | bolsa 1–5.
    /// Moldura na cor da raridade (tinta), recarga em hachura com os segundos. Mostra também os monstros revelados
    /// pelo Sino dos Ossos.
    /// </summary>
    public class CombatHud : MonoBehaviour
    {
        private PlayerMotor _motor;
        private PlayerMagic _magic;
        private PlayerEquipment _equipment;
        private PlayerHealth _health;
        private Transform _cached;
        private float _ghost = 1f;

        private const float Size = 62f;
        private const float BagSize = 50f;
        private const float Gap = 12f;
        private const float Group = 22f;

        private static readonly string[] CooldownText = BuildCooldownText();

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
                _health = local.GetComponent<PlayerHealth>();
            }
            if (_motor == null || _equipment == null) return;
            if (_health != null && _health.Run != null && _health.Run.IsOut) return;

            InkUi.Begin();
            DrawRevealedMonsters();

            float bagW = 5 * BagSize + 4 * 6f + 12f;
            float width = (2 * Size + Gap) + Group + (3 * Size + 2 * Gap) + Group + bagW;
            float x = (InkUi.W - width) / 2f;
            float y = InkUi.H - 26f - Size;

            DrawHealth(new Rect(InkUi.W / 2f - 260f, y - 58f, 520f, 30f));

            // Arma (Esq) e habilidade da arma (Dir).
            ItemStack weapon = _equipment.Equipped(EquipSlot.Arma);
            ItemDefinition weaponDef = _equipment.Def(weapon);
            Slot(new Rect(x, y, Size, Size), "Esq", weaponDef != null ? weaponDef.DisplayName : "sem arma", weapon, 0f, 0f, false);
            x += Size + Gap;
            EquipStats stats = _motor.Stats;
            string right = stats.Unarmed ? "—" : _motor.CurrentWeapon == Weapon.Staff ? "Barreira" : "Bloqueio";
            Slot(new Rect(x, y, Size, Size), "Dir", right, ItemStack.Empty, 0f, 0f, _motor.IsBlocking, plain: true);
            x += Size + Group;

            Slot(new Rect(x, y, Size, Size), "Q", AbilityRules.ArmorName(stats.ArmorAbility), _equipment.Equipped(EquipSlot.Armadura),
                _motor.ArmorCooldownSeconds, AbilityRules.ArmorCooldown(stats.ArmorAbility), _motor.ArmorActive);
            x += Size + Gap;
            Slot(new Rect(x, y, Size, Size), "E", AbilityRules.RelicName(stats.RelicAbility), _equipment.Equipped(EquipSlot.Reliquia),
                _motor.RelicCooldownSeconds, AbilityRules.RelicCooldown(stats.RelicAbility), _motor.RelicActive);
            x += Size + Gap;
            Slot(new Rect(x, y, Size, Size), "Espaço", stats.HasBoots ? "Esquiva" : "sem botas", _equipment.Equipped(EquipSlot.Botas),
                _motor.DodgeCooldownSeconds, 1f, _motor.IsDodging);
            x += Size + Group;

            DrawBag(new Rect(x, y + Size - BagSize - 12f, bagW, BagSize + 12f));
            InkUi.End();
        }

        private void DrawHealth(Rect r)
        {
            if (_health == null) return;
            float max = Mathf.Max(1, _health.MaxHealth);
            float fill = _health.Health / max;
            // "Fantasma": a parte perdida some devagar, para o golpe ser lido.
            _ghost = fill > _ghost ? fill : Mathf.MoveTowards(_ghost, fill, Time.unscaledDeltaTime * 0.35f);
            InkUi.Bar(r, fill, InkUi.Blood, _ghost);
            InkUi.Text(r, _health.IsDead ? "Morto" : $"<b>{_health.Health}</b> / {_health.MaxHealth}", InkUi.Center, InkUi.Bone, TextAnchor.MiddleCenter, true);

            if (_magic != null && _motor.CurrentWeapon == Weapon.Staff)
            {
                float mana = _magic.MaxMana > 0f ? Mathf.Clamp01(_magic.Mana / _magic.MaxMana) : 0f;
                var m = new Rect(r.x + 60f, r.y - 14f, r.width - 120f, 10f);
                InkUi.Fill(new Rect(m.x + 2f, m.y + 2f, m.width, m.height), InkUi.Shadow);
                InkUi.Fill(m, InkUi.PaperTint);
                InkUi.Fill(new Rect(m.x + 2f, m.y + 2f, (m.width - 4f) * mana, m.height - 4f), InkUi.RarityInk(Rarity.Raro));
                InkUi.Frame(m, InkUi.Ink, 1f);
            }
        }

        private void DrawBag(Rect tray)
        {
            InkUi.Paper(tray);
            InkUi.Text(new Rect(tray.x + 2f, tray.y - 22f, 80f, 20f), "Utilidades", InkUi.CapsS, InkUi.Bone, null, true);
            int bagSlots = _equipment.BagSlots;
            float x = tray.x + 6f, y = tray.y + 6f;
            for (int i = 0; i < 5; i++)
            {
                var r = new Rect(x, y, BagSize, BagSize);
                x += BagSize + 6f;
                if (i >= bagSlots)
                {
                    InkUi.Hatch(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.28f));
                    continue;
                }
                ItemStack s = i < _equipment.Bag.Count ? _equipment.Bag[i] : ItemStack.Empty;
                ItemDefinition def = _equipment.Def(s);
                if (s.IsEmpty)
                {
                    InkUi.Frame(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.35f), 1f);
                }
                else
                {
                    InkUi.Frame(r, InkUi.RarityInk(s.Rarity), 2f);
                    if (!InkUi.DrawIcon(new Rect(r.x + 6f, r.y + 6f, r.width - 12f, r.height - 12f), def?.Id))
                        InkUi.Text(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), def != null ? Short(def) : "?", InkUi.Small, InkUi.Ink);
                    if (s.Count > 1) InkUi.Text(new Rect(r.x, r.yMax - 16f, r.width - 3f, 16f), s.Count.ToString(), InkUi.BodyS, InkUi.Ink, TextAnchor.MiddleRight);
                    Cooldown(r, _motor.ItemCooldownSeconds, AbilityRules.ItemCooldown, 18);
                }
                SmallKey(r.x - 6f, r.y - 8f, i);
            }
        }

        private static void SmallKey(float x, float y, int index)
        {
            InkUi.Fill(new Rect(x, y, 18f, 18f), InkUi.Ink);
            InkUi.Text(new Rect(x, y, 18f, 18f), Digits[index], InkUi.CapsXS, InkUi.Bone, TextAnchor.MiddleCenter);
        }

        private static readonly string[] Digits = { "1", "2", "3", "4", "5" };

        private static string Short(ItemDefinition def) => def.Effect switch
        {
            ConsumableEffect.PocaoDeVida => "Poção",
            ConsumableEffect.PergaminhoBolaDeFogo => "Bola de fogo",
            _ => def.DisplayName,
        };

        private static void Slot(Rect r, string key, string name, ItemStack item, float cooldown, float maxCooldown, bool active, bool plain = false)
        {
            Color frame = active ? InkUi.Blood : item.IsEmpty ? InkUi.Ink : InkUi.RarityInk(item.Rarity);
            InkUi.Paper(r, 1f, frame, item.IsEmpty && !active ? 2f : 3f);
            if (active) InkUi.Hatch(r, new Color(InkUi.Blood.r, InkUi.Blood.g, InkUi.Blood.b, 0.25f));
            // Em recarga só o número aparece: o nome vazava pelas bordas da etiqueta.
            ItemDefinition def = item.IsEmpty || PlayerEquipment.Local == null ? null : PlayerEquipment.Local.Def(item);
            if (cooldown <= 0.05f || maxCooldown <= 0f)
            {
                // Com ícone de nanquim, o quadrado mostra o desenho; sem, o nome.
                if (plain || !InkUi.DrawIcon(new Rect(r.x + 9f, r.y + 9f, r.width - 18f, r.height - 18f), def?.Id))
                    InkUi.Text(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), name, plain ? InkUi.CapsXS : InkUi.Small, InkUi.Ink);
            }
            Cooldown(r, cooldown, maxCooldown, 24);
            InkUi.Key(r.x - 9f, r.y - 11f, key);
        }

        /// <summary>Recarga: hachura cobrindo de baixo para cima e os segundos num pedaço de papel.</summary>
        private static void Cooldown(Rect r, float cooldown, float maxCooldown, int fontSize)
        {
            if (cooldown <= 0.05f || maxCooldown <= 0f) return;
            float k = Mathf.Clamp01(cooldown / maxCooldown);
            var cover = new Rect(r.x + 3f, r.yMax - 3f - (r.height - 6f) * k, r.width - 6f, (r.height - 6f) * k);
            InkUi.Fill(cover, new Color(InkUi.PaperTint.r * 0.8f, InkUi.PaperTint.g * 0.8f, InkUi.PaperTint.b * 0.8f, 0.75f));
            InkUi.Hatch(cover, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.8f));
            string text = CooldownText[Mathf.Clamp(Mathf.CeilToInt(cooldown), 0, CooldownText.Length - 1)];
            float w = fontSize + 8f;
            var tag = new Rect(r.center.x - w / 2f, r.center.y - 14f, w, 28f);
            InkUi.Fill(tag, InkUi.PaperTint);
            InkUi.Text(tag, text, InkUi.Number, InkUi.Ink, TextAnchor.MiddleCenter);
        }

        private static string[] BuildCooldownText()
        {
            var t = new string[61];
            for (int i = 0; i < t.Length; i++) t[i] = i.ToString();
            return t;
        }

        /// <summary>Sino dos Ossos: marca os esqueletos por perto, mesmo atrás das paredes (losango de tinta e osso).</summary>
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
                Vector2 p = InkUi.FromScreen(sp);
                InkUi.Fill(new Rect(p.x - 8f, p.y - 8f, 16f, 16f), InkUi.Ink);
                InkUi.Fill(new Rect(p.x - 5f, p.y - 5f, 10f, 10f), InkUi.Bone);
                InkUi.Fill(new Rect(p.x - 2f, p.y - 2f, 4f, 4f), InkUi.Blood);
            }
        }
    }
}

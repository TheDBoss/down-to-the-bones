using Game.Net;
using Game.Shared;
using UnityEngine;

namespace Game.Client
{
    /// <summary>HUD mínimo no canto: arma atual, mana e recargas de Q/E/R do jogador local.</summary>
    public class CombatHud : MonoBehaviour
    {
        private PlayerMotor _motor;
        private PlayerMagic _magic;
        private Transform _cached;

        private void OnGUI()
        {
            Transform local = LocalPlayer.Current;
            if (local == null) return;
            if (local != _cached)
            {
                _cached = local;
                _motor = local.GetComponent<PlayerMotor>();
                _magic = local.GetComponent<PlayerMagic>();
            }
            if (_motor == null) return;

            const float x = 12f;
            float y = Screen.height - 120f;
            var box = new Rect(x - 6f, y - 6f, 250f, 110f);
            GUI.Box(box, GUIContent.none);

            string weapon = _motor.CurrentWeapon == Weapon.Staff ? "Cajado" : "Espada e escudo";
            if (_motor.IsSwitchingWeapon) weapon += " (trocando...)";
            GUI.Label(new Rect(x, y, 240f, 20f), $"Arma: {weapon}   [1] espada  [2] cajado");

            if (_magic != null)
            {
                float fill = _magic.MaxMana > 0f ? Mathf.Clamp01(_magic.Mana / _magic.MaxMana) : 0f;
                GUI.Label(new Rect(x, y + 20f, 80f, 20f), $"Mana {_magic.Mana:F0}");
                DrawBar(new Rect(x + 70f, y + 25f, 160f, 10f), fill, new Color(0.25f, 0.45f, 1f));
            }

            DrawSpell(x, y + 44f, "Q", "Bola de fogo", Spell.Fireball);
            DrawSpell(x, y + 62f, "E", "Rajada de gelo", Spell.Frost);
            DrawSpell(x, y + 80f, "R", "Cura", Spell.Heal);
        }

        private void DrawSpell(float x, float y, string key, string name, Spell spell)
        {
            float cd = _motor.SpellCooldownSeconds(spell);
            float cost = _magic != null ? _magic.Settings.ManaCost(spell) : 0f;
            bool noMana = _magic != null && _magic.Mana + 1e-4f < cost;
            string status = cd > 0.05f ? $"{cd:F1} s" : noMana ? "sem mana" : "pronta";
            GUI.Label(new Rect(x, y, 240f, 20f), $"[{key}] {name} ({cost:F0} mana): {status}");
        }

        private static void DrawBar(Rect r, float fill, Color color)
        {
            Color previous = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * fill, r.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}

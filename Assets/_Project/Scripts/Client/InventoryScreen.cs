using System.Collections.Generic;
using FishNet;
using Game.Net;
using Game.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Client
{
    /// <summary>
    /// Inventário (Tab ou I) e janela de saque (Etapa A).
    /// Inventário: espaços equipados, bolsa 1–5, mochila e bolso mágico, com moldura na cor da raridade.
    /// Clique num item da mochila equipa (troca com o que estava); clique num equipado tira; Shift+clique larga.
    /// Saque: à esquerda o inventário, à direita o contêiner. Os itens aparecem um por um, cada espaço "girando"
    /// as cores das raridades até parar (estilo jackpot). Quem decide o conteúdo e a ordem é o servidor;
    /// aqui só se anima o que ele manda. Clique num item revelado para pegar, ou "Pegar tudo".
    /// </summary>
    public class InventoryScreen : MonoBehaviour
    {
        private bool _open;
        private LootDrop _loot;
        private int _shownRevealed;
        private float _lastSpinSound;
        private GUIStyle _cell;
        private GUIStyle _title;
        private GUIStyle _tip;
        private string _tooltip;

        private AudioSource _audio;
        private readonly AudioClip[] _revealClips = new AudioClip[RarityRules.Count];
        private AudioClip _spinClip;

        private const float Cell = 58f;
        private const float Gap = 5f;

        public static bool IsOpen { get; private set; }

        private void Start()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            for (int i = 0; i < _revealClips.Length; i++) _revealClips[i] = Chime(i);
            _spinClip = Tick();
            LootDrop.EntryRevealed += OnRevealed;
        }

        private void OnDestroy()
        {
            LootDrop.EntryRevealed -= OnRevealed;
            PlayerMotor.InputBlocked = false;
        }

        private void Update()
        {
            PlayerEquipment eq = PlayerEquipment.Local;
            Keyboard kb = Keyboard.current;
            if (eq == null)
            {
                _open = false;
                _loot = null;
            }
            else if (kb != null)
            {
                if (kb.tabKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame) _open = !_open;
                if (kb.escapeKey.wasPressedThisFrame && (_open || _loot != null))
                {
                    _open = false;
                    CloseLoot();
                }
            }

            // A janela de saque abre sozinha quando o servidor diz que este jogador está saqueando.
            LootDrop current = null;
            if (eq != null)
                foreach (LootDrop d in LootDrop.All)
                    if (d != null && !d.Taken && d.Looter == eq.OwnerId) { current = d; break; }
            if (current != _loot)
            {
                _loot = current;
                _shownRevealed = current != null ? current.RevealedCount : 0;
            }

            if (_loot != null && _loot.IsRevealing && FeelSettings.Sounds && Time.time - _lastSpinSound > 0.09f)
            {
                _lastSpinSound = Time.time;
                _audio.pitch = 0.8f + 0.6f * _loot.RevealProgress(InstanceFinder.TimeManager.Tick);
                _audio.PlayOneShot(_spinClip, 0.25f);
            }

            IsOpen = _open || _loot != null;
            PlayerMotor.InputBlocked = IsOpen;
        }

        private void CloseLoot()
        {
            if (_loot != null && PlayerRun.Local != null) PlayerRun.Local.RequestStopLoot(_loot);
            _loot = null;
        }

        private void OnRevealed(LootDrop drop, LootEntry entry)
        {
            if (drop != _loot || !FeelSettings.Sounds || _audio == null) return;
            _audio.pitch = 1f;
            _audio.PlayOneShot(_revealClips[(int)entry.Rarity], 0.6f);
        }

        // ---------- Desenho ----------

        private void OnGUI()
        {
            PlayerEquipment eq = PlayerEquipment.Local;
            if (eq == null || (!_open && _loot == null)) return;
            _cell ??= new GUIStyle(GUI.skin.label) { fontSize = 10, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _title ??= new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            _tip ??= new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.UpperLeft, wordWrap = true };
            _tooltip = null;

            float panelW = 6 * (Cell + Gap) + 30f;
            float panelH = 470f;
            float total = _loot != null ? panelW * 2 + 20f : panelW;
            float x = (Screen.width - total) / 2f;
            float y = (Screen.height - panelH) / 2f - 30f;

            DrawInventory(eq, new Rect(x, y, panelW, panelH));
            if (_loot != null) DrawLoot(new Rect(x + panelW + 20f, y, panelW, panelH));

            if (_tooltip != null)
            {
                Vector2 m = Event.current.mousePosition;
                GUI.Box(new Rect(m.x + 16f, m.y + 8f, 260f, 74f), _tooltip, _tip);
            }
        }

        private void DrawInventory(PlayerEquipment eq, Rect panel)
        {
            Fill(panel, new Color(0.05f, 0.05f, 0.07f, 0.92f));
            float x = panel.x + 15f, y = panel.y + 10f;
            GUI.Label(new Rect(x, y, panel.width, 24f), "Inventário  (Tab/I fecha)", _title);
            y += 28f;

            string[] names = { "Arma", "Armadura", "Botas", "Relíquia", "Bolsa", "Mochila", "Bolso" };
            for (int i = 0; i < Loadout.SlotCount; i++)
            {
                float cx = x + (i % 4) * (Cell + Gap + 14f);
                float cy = y + (i / 4) * (Cell + 20f);
                GUI.Label(new Rect(cx, cy, Cell + 14f, 16f), names[i], _cell);
                ItemStack s = eq.Equipped((EquipSlot)i);
                if (ItemCell(new Rect(cx, cy + 16f, Cell, Cell), eq, s, false) && !s.IsEmpty)
                    eq.RequestUnequip((EquipSlot)i);
            }
            y += 2 * (Cell + 20f) + 6f;

            GUI.Label(new Rect(x, y, panel.width, 18f), $"Bolsa (teclas 1–5): {eq.BagSlots} espaços");
            y += 18f;
            for (int i = 0; i < Loadout.MaxBagSlots; i++)
            {
                var r = new Rect(x + i * (Cell + Gap), y, Cell, Cell);
                if (i >= eq.BagSlots)
                {
                    Fill(r, new Color(0.02f, 0.02f, 0.02f, 0.9f));
                    GUI.Label(r, "—", _cell);
                    continue;
                }
                ItemStack s = i < eq.Bag.Count ? eq.Bag[i] : ItemStack.Empty;
                if (ItemCell(r, eq, s, false) && !s.IsEmpty) eq.RequestUnbag(i);
            }
            y += Cell + 8f;

            GUI.Label(new Rect(x, y, panel.width, 18f), $"Mochila: {eq.Backpack.Count}/{eq.BackpackCapacity}   (clique equipa, Shift+clique larga)");
            y += 18f;
            int cap = eq.BackpackCapacity;
            for (int i = 0; i < cap; i++)
            {
                var r = new Rect(x + (i % 6) * (Cell + Gap), y + (i / 6) * (Cell + Gap), Cell, Cell);
                ItemStack s = i < eq.Backpack.Count ? eq.Backpack[i] : ItemStack.Empty;
                if (!ItemCell(r, eq, s, false) || s.IsEmpty) continue;
                bool shift = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
                if (shift) eq.RequestDrop(i);
                else eq.RequestEquip(i);
            }
            y += Mathf.CeilToInt(cap / 6f) * (Cell + Gap) + 4f;

            PlayerRun run = PlayerRun.Local;
            if (run != null)
            {
                int[] c = run.Counts();
                GUI.Label(new Rect(x, y, panel.width, 18f),
                    $"Recursos: ouro {c[0]}  osso {c[1]}  ferro {c[2]}  cristal {c[3]}{(c[4] > 0 ? "  CHAVE" : "")}");
                y += 18f;
            }
            GUI.Label(new Rect(x, y, panel.width, 18f), $"Bolso mágico: {eq.Pocket.Count}/{eq.PocketSlots} (regra de morte na Etapa C)");
        }

        private void DrawLoot(Rect panel)
        {
            Fill(panel, new Color(0.07f, 0.05f, 0.04f, 0.92f));
            float x = panel.x + 15f, y = panel.y + 10f;
            string label = string.IsNullOrEmpty(_loot.Label) ? "Contêiner" : _loot.Label;
            GUI.Label(new Rect(x, y, panel.width, 24f), char.ToUpper(label[0]) + label.Substring(1), _title);
            y += 26f;
            string state = _loot.IsRevealing ? "Revelando... (andar ou levar dano interrompe)" :
                _loot.FullyRevealed ? "Tudo revelado" : "Parado: F para continuar";
            GUI.Label(new Rect(x, y, panel.width, 18f), $"{_loot.RevealedCount}/{_loot.Total}  {state}");
            y += 24f;

            uint tick = InstanceFinder.TimeManager != null ? InstanceFinder.TimeManager.Tick : 0;
            PlayerEquipment eq = PlayerEquipment.Local;
            for (int i = 0; i < _loot.Total; i++)
            {
                var r = new Rect(x + (i % 6) * (Cell + Gap), y + (i / 6) * (Cell + Gap), Cell, Cell);
                if (i < _loot.RevealedCount)
                {
                    LootEntry e = _loot.Revealed[i];
                    if (e.Taken)
                    {
                        Fill(r, new Color(0.03f, 0.03f, 0.03f, 0.8f));
                        GUI.Label(r, "pego", _cell);
                        continue;
                    }
                    if (EntryCell(r, eq, e, i >= _shownRevealed)) PlayerRun.Local?.RequestTake(_loot, i);
                }
                else if (i == _loot.RevealedCount && _loot.IsRevealing)
                {
                    SpinCell(r, _loot.RevealProgress(tick), i);
                }
                else
                {
                    Fill(r, new Color(0.12f, 0.1f, 0.08f, 0.9f));
                    GUI.Label(r, "?", _title);
                }
            }
            if (Event.current.type == EventType.Repaint) _shownRevealed = Mathf.Max(_shownRevealed, _loot.RevealedCount - 1);
            y += Mathf.CeilToInt(Mathf.Max(1, _loot.Total) / 6f) * (Cell + Gap) + 10f;

            if (GUI.Button(new Rect(x, y, 140f, 28f), "Pegar tudo revelado")) PlayerRun.Local?.RequestTake(_loot, -1);
            if (GUI.Button(new Rect(x + 150f, y, 90f, 28f), "Fechar")) CloseLoot();
        }

        /// <summary>
        /// O espaço que está sendo revelado: as cores das raridades passam cada vez mais devagar (jackpot).
        /// A cor final não é conhecida aqui; o servidor manda o item quando o tempo acaba.
        /// </summary>
        private void SpinCell(Rect r, float progress, int index)
        {
            float speed = Mathf.Lerp(18f, 3f, progress);
            int color = Mathf.FloorToInt(Time.time * speed + index * 1.7f) % 5;
            Color c = RarityRules.Color((Rarity)color);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 20f);
            Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), Color.Lerp(c, Color.white, pulse * 0.3f));
            Fill(r, new Color(0.08f, 0.07f, 0.06f, 0.95f));
            Fill(new Rect(r.x, r.yMax - 6f, r.width * progress, 6f), c);
            GUI.Label(r, "?", _title);
        }

        private bool EntryCell(Rect r, PlayerEquipment eq, LootEntry e, bool fresh)
        {
            if (e.IsResource)
            {
                Color c = RarityRules.Color(e.Rarity);
                DrawFrame(r, c, fresh);
                string name = LootSettings.Name((ItemId)e.Resource);
                GUI.Label(r, $"{name}\nx{e.Amount}", _cell);
                if (r.Contains(Event.current.mousePosition)) _tooltip = $"{name} x{e.Amount}\nRecurso (vale ouro na extração).";
                return GUI.Button(r, GUIContent.none, GUIStyle.none);
            }
            return ItemCell(r, eq, e.Item, fresh);
        }

        private bool ItemCell(Rect r, PlayerEquipment eq, ItemStack s, bool fresh)
        {
            if (s.IsEmpty)
            {
                Fill(r, new Color(0.1f, 0.1f, 0.12f, 0.9f));
                return false;
            }
            ItemDefinition def = eq != null ? eq.Def(s) : ItemCatalog.Defaults.Get(s.Def);
            DrawFrame(r, RarityRules.Color(s.Rarity), fresh);
            string name = def != null ? def.DisplayName : "?";
            GUI.Label(r, s.Count > 1 ? $"{name}\nx{s.Count}" : name, _cell);
            if (r.Contains(Event.current.mousePosition) && def != null)
                _tooltip = $"{def.DisplayName} — {RarityRules.Name(s.Rarity)} (x{RarityRules.Multiplier(s.Rarity):F2})\n{def.Description}";
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private static void DrawFrame(Rect r, Color c, bool fresh)
        {
            float glow = fresh ? 0.5f + 0.5f * Mathf.Sin(Time.time * 12f) : 0f;
            Fill(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), Color.Lerp(c, Color.white, glow * 0.5f));
            Fill(r, Color.Lerp(new Color(0.08f, 0.08f, 0.1f, 0.95f), c, 0.18f));
        }

        private static void Fill(Rect r, Color c)
        {
            Color previous = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        // ---------- Sons gerados em código ----------

        /// <summary>Sino da revelação: mais agudo e com mais notas para raridade maior.</summary>
        private static AudioClip Chime(int rarity)
        {
            const int rate = 44100;
            float seconds = 0.25f + 0.08f * rarity;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1568f };
            int count = 1 + Mathf.Min(rarity, 4);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float v = 0f;
                for (int k = 0; k < count; k++)
                {
                    float start = k * 0.06f;
                    if (t < start) continue;
                    float tt = t - start;
                    v += Mathf.Sin(2f * Mathf.PI * notes[Mathf.Min(k + rarity / 2, notes.Length - 1)] * tt) * Mathf.Exp(-tt * 8f);
                }
                data[i] = v * 0.35f / count * Mathf.Clamp01(t * 800f);
            }
            AudioClip clip = AudioClip.Create($"revelar_{rarity}", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>"Tic" da roleta girando.</summary>
        private static AudioClip Tick()
        {
            const int rate = 44100;
            int n = rate / 40;
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                data[i] = Mathf.Sin(2f * Mathf.PI * 2200f * t) * Mathf.Exp(-t * 300f) * 0.5f;
            }
            AudioClip clip = AudioClip.Create("roleta", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

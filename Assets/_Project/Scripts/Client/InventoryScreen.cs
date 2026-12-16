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
        private bool _hasHover;
        private LootEntry _hoverEntry;

        private AudioSource _audio;
        private readonly AudioClip[] _revealClips = new AudioClip[RarityRules.Count];
        private AudioClip _spinClip;

        public static bool IsOpen { get; private set; }
        /// <summary>Janela de saque aberta (usado pelas capturas automáticas).</summary>
        public static bool LootOpen { get; private set; }
        /// <summary>Força o inventário aberto (capturas automáticas, UiShots).</summary>
        public static bool PreviewOpen;
        private bool _wasPreview;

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

            if (PreviewOpen != _wasPreview) { _open = PreviewOpen; _wasPreview = PreviewOpen; }
            LootOpen = _loot != null;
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

        // ---------- Desenho (estilo Nanquim) ----------

        private static readonly string[] SlotNames = { "Arma", "Armadura", "Botas", "Relíquia", "Bolsa", "Mochila", "Bolso mágico" };
        private static readonly string[] SlotKeys = { "Esq", "Q", "Espaço", "E", "1-5", null, null };

        private const float SheetGap = 36f;

        private void OnGUI()
        {
            PlayerEquipment eq = PlayerEquipment.Local;
            if (eq == null || (!_open && _loot == null)) return;
            GUI.depth = -20; // na frente de tudo: HUD, nomes e números de dano
            InkUi.Begin();
            _hasHover = false;

            InkUi.Fill(new Rect(0f, 0f, InkUi.W, InkUi.H), new Color(0f, 0f, 0f, 0.5f));
            float total = 400f + SheetGap + 460f + (_loot != null ? SheetGap + 400f : 0f);
            float x = Mathf.Max(20f, (InkUi.W - total) / 2f);
            float y = Mathf.Max(30f, (InkUi.H - 720f) / 2f - 20f);

            DrawEquipment(eq, new Rect(x, y, 400f, 720f));
            Rect detail = DrawBackpack(eq, new Rect(x + 400f + SheetGap, y + 16f, 460f, 720f));
            if (_loot != null) DrawLoot(eq, x + 400f + SheetGap + 460f + SheetGap, y + 32f);
            DrawDetail(eq, detail);

            // Dicas acima das folhas: embaixo ficariam por cima da barra de habilidades.
            InkUi.Text(new Rect(x, y - 40f, InkUi.W - 2f * x, 26f),
                "<b>Tab</b> fechar     <b>Clique</b> equipa ou tira     <b>Shift+clique</b> larga     <b>Clique no saque</b> pega",
                InkUi.BodyS, InkUi.Bone, null, true);
            InkUi.End();
        }

        private static void Sheet(Rect r, string title, string right = null)
        {
            InkUi.Paper(r, 1.4f);
            InkUi.Text(new Rect(r.x + 26f, r.y + 18f, r.width - 52f, 36f), title, InkUi.Title, InkUi.Ink);
            if (right != null) InkUi.Text(new Rect(r.x + 26f, r.y + 18f, r.width - 52f, 36f), right, InkUi.Body, InkUi.Ink, TextAnchor.MiddleRight);
            InkUi.Fill(new Rect(r.x + 24f, r.y + 58f, r.width - 48f, 2f), InkUi.Ink);
        }

        private void DrawEquipment(PlayerEquipment eq, Rect sheet)
        {
            Sheet(sheet, "Equipamento");
            float y = sheet.y + 78f;
            for (int i = 0; i < Loadout.SlotCount; i++)
            {
                ItemStack s = eq.Equipped((EquipSlot)i);
                ItemDefinition def = eq.Def(s);
                var cell = new Rect(sheet.x + 28f, y, 60f, 60f);
                if (Cell(cell, s, def, false, false) && !s.IsEmpty) eq.RequestUnequip((EquipSlot)i);
                float tx = cell.xMax + 18f, tw = sheet.xMax - 26f - tx;
                InkUi.Text(new Rect(tx, y, tw, 18f), SlotNames[i], InkUi.CapsXS, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.7f), TextAnchor.MiddleLeft);
                // Tecla ao lado do nome do espaço (no canto do quadrado ela cobria o nome).
                if (SlotKeys[i] != null) InkUi.Key(tx + InkUi.Width(SlotNames[i], InkUi.CapsXS) + 8f, y - 2f, SlotKeys[i]);
                if (s.IsEmpty)
                {
                    InkUi.Text(new Rect(tx, y + 20f, tw, 24f), "vazio", InkUi.Italic, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.6f));
                }
                else
                {
                    InkUi.Text(new Rect(tx, y + 19f, tw, 24f), def != null ? def.DisplayName : "?", InkUi.Body, InkUi.Ink);
                    InkUi.Text(new Rect(tx, y + 41f, tw, 20f), RarityRules.Name(s.Rarity), InkUi.ItalicS, InkUi.RarityInk(s.Rarity));
                }
                y += 86f;
            }
        }

        /// <summary>Folha da mochila: grade, bolsa 1–5, bolso mágico e recursos. Devolve onde vai o detalhe do item.</summary>
        private Rect DrawBackpack(PlayerEquipment eq, Rect sheet)
        {
            int cap = eq.BackpackCapacity;
            Sheet(sheet, "Mochila", $"{eq.Backpack.Count} / {cap}");
            float x0 = sheet.x + 26f, y = sheet.y + 78f;
            const float cell = 72f, gap = 12f;
            int rows = Mathf.Max(1, Mathf.CeilToInt(cap / 5f));
            for (int i = 0; i < rows * 5; i++)
            {
                var r = new Rect(x0 + (i % 5) * (cell + gap), y + (i / 5) * (cell + gap), cell, cell);
                if (i >= cap)
                {
                    InkUi.Hatch(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.18f));
                    continue;
                }
                ItemStack s = i < eq.Backpack.Count ? eq.Backpack[i] : ItemStack.Empty;
                if (!Cell(r, s, eq.Def(s), false, true) || s.IsEmpty) continue;
                bool shift = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
                if (shift) eq.RequestDrop(i);
                else eq.RequestEquip(i);
            }
            y += rows * (cell + gap) + 8f;

            InkUi.Text(new Rect(x0, y, 300f, 22f), "Bolsa · teclas 1 a 5", InkUi.CapsS, InkUi.Ink);
            y += 26f;
            for (int i = 0; i < Loadout.MaxBagSlots; i++)
            {
                var r = new Rect(x0 + i * 64f, y, 56f, 56f);
                if (i >= eq.BagSlots)
                {
                    InkUi.Hatch(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.28f));
                    continue;
                }
                ItemStack s = i < eq.Bag.Count ? eq.Bag[i] : ItemStack.Empty;
                if (Cell(r, s, eq.Def(s), false, true) && !s.IsEmpty) eq.RequestUnbag(i);
            }
            y += 66f;

            InkUi.Text(new Rect(x0, y, 140f, 22f), "Bolso mágico", InkUi.CapsS, InkUi.Ink);
            InkUi.Text(new Rect(x0 + 130f, y, 200f, 22f), "· salvo na morte", InkUi.ItalicS, InkUi.Ink);
            y += 26f;
            if (eq.PocketSlots == 0) InkUi.Text(new Rect(x0, y, 300f, 24f), "sem bolso equipado", InkUi.Italic, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.6f));
            for (int i = 0; i < eq.PocketSlots; i++)
            {
                var r = new Rect(x0 + i * 72f, y, 64f, 64f);
                ItemStack s = i < eq.Pocket.Count ? eq.Pocket[i] : ItemStack.Empty;
                InkUi.Frame(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), InkUi.Ink, 1f);
                Cell(r, s, eq.Def(s), false, false);
            }
            y += 76f;

            PlayerRun run = PlayerRun.Local;
            if (run != null)
            {
                int[] c = run.Counts();
                InkUi.Text(new Rect(x0, y, sheet.width - 52f, 24f),
                    $"Ouro {c[0]}  ·  Osso {c[1]}  ·  Ferro {c[2]}  ·  Cristal {c[3]}{(c[4] > 0 ? "  ·  Chave" : "")}", InkUi.BodyS, InkUi.Ink);
                y += 28f;
            }
            InkUi.Fill(new Rect(sheet.x + 24f, y + 4f, sheet.width - 48f, 1.5f), InkUi.Ink);
            return new Rect(x0, y + 14f, sheet.width - 52f, sheet.yMax - y - 30f);
        }

        private void DrawDetail(PlayerEquipment eq, Rect r)
        {
            if (!_hasHover)
            {
                InkUi.Text(r, "Passe o mouse num item para ver o que ele faz.", InkUi.ItalicS, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.6f), TextAnchor.UpperLeft);
                return;
            }
            string name, kind, desc;
            if (_hoverEntry.IsResource)
            {
                name = $"{LootSettings.Name((ItemId)_hoverEntry.Resource)} ×{_hoverEntry.Amount}";
                kind = "Recurso";
                desc = "Vale ouro na extração.";
            }
            else
            {
                ItemDefinition def = eq.Def(_hoverEntry.Item);
                name = def != null ? def.DisplayName : "?";
                kind = $"×{RarityRules.Multiplier(_hoverEntry.Item.Rarity):F2} de poder";
                desc = def != null ? def.Description : "";
            }
            Rarity rar = _hoverEntry.Rarity;
            InkUi.Text(new Rect(r.x, r.y, r.width, 28f), name, InkUi.Body, InkUi.Ink);
            InkUi.Text(new Rect(r.x, r.y, r.width, 28f), RarityRules.Name(rar), InkUi.ItalicS, InkUi.RarityInk(rar), TextAnchor.MiddleRight);
            InkUi.Text(new Rect(r.x, r.y + 28f, r.width, 20f), kind, InkUi.CapsXS, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.7f), TextAnchor.MiddleLeft);
            InkUi.Text(new Rect(r.x, r.y + 52f, r.width, r.height - 52f), desc, InkUi.Wrap, InkUi.Ink);
        }

        private void DrawLoot(PlayerEquipment eq, float x, float y)
        {
            int total = _loot.Total;
            bool list = total <= 8;
            int gridRows = Mathf.CeilToInt(Mathf.Max(1, total) / 4f);
            float h = 110f + (list ? total * 66f : gridRows * 84f) + 78f;
            var sheet = new Rect(x, y, 400f, h);
            string label = string.IsNullOrEmpty(_loot.Label) ? "Contêiner" : _loot.Label;
            Sheet(sheet, char.ToUpper(label[0]) + label.Substring(1));
            string state = _loot.IsRevealing ? "Saqueando… você está exposto" :
                _loot.FullyRevealed ? "Tudo revelado" : "Parado: F para continuar";
            InkUi.Text(new Rect(sheet.x + 26f, sheet.y + 64f, 300f, 24f), state, InkUi.ItalicS, _loot.IsRevealing ? InkUi.Blood : InkUi.Ink);
            InkUi.Text(new Rect(sheet.x + 26f, sheet.y + 64f, sheet.width - 52f, 24f), $"{_loot.RevealedCount} / {total}", InkUi.BodyS, InkUi.Ink, TextAnchor.MiddleRight);

            uint tick = InstanceFinder.TimeManager != null ? InstanceFinder.TimeManager.Tick : 0;
            float cy = sheet.y + 100f;
            for (int i = 0; i < total; i++)
            {
                Rect r = list ? new Rect(sheet.x + 26f, cy + i * 66f, 58f, 58f)
                              : new Rect(sheet.x + 26f + (i % 4) * 88f, cy + (i / 4) * 84f, 72f, 72f);
                Rect text = new Rect(r.xMax + 16f, r.y, sheet.xMax - 26f - r.xMax - 16f, r.height);
                if (i < _loot.RevealedCount)
                {
                    LootEntry e = _loot.Revealed[i];
                    if (e.Taken)
                    {
                        InkUi.Hatch(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.2f));
                        if (list) InkUi.Text(text, "pego", InkUi.Italic, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.5f));
                        continue;
                    }
                    bool fresh = i >= _shownRevealed;
                    bool clicked = EntryCell(r, eq, e, fresh, !list);
                    if (list)
                    {
                        string name = e.IsResource ? LootSettings.Name((ItemId)e.Resource) : eq.Def(e.Item)?.DisplayName ?? "?";
                        if (e.Amount > 1) name += $" ×{e.Amount}";
                        InkUi.Text(new Rect(text.x, text.y + 6f, text.width, 26f), name, InkUi.Body, InkUi.Ink);
                        InkUi.Text(new Rect(text.x, text.y + 32f, text.width, 20f), RarityRules.Name(e.Rarity), InkUi.ItalicS, InkUi.RarityInk(e.Rarity));
                        if (GUI.Button(text, GUIContent.none, GUIStyle.none)) clicked = true;
                    }
                    if (clicked) PlayerRun.Local?.RequestTake(_loot, i);
                }
                else if (i == _loot.RevealedCount && _loot.IsRevealing)
                {
                    float progress = _loot.RevealProgress(tick);
                    SpinCell(r, progress, i);
                    if (list)
                    {
                        InkUi.Text(new Rect(text.x, text.y + 6f, text.width, 24f), "Revelando…", InkUi.Italic, InkUi.Ink);
                        var bar = new Rect(text.x, text.y + 36f, text.width, 10f);
                        InkUi.Frame(bar, InkUi.Ink, 1f);
                        InkUi.Fill(new Rect(bar.x + 2f, bar.y + 2f, (bar.width - 4f) * progress, bar.height - 4f), InkUi.Blood);
                        InkUi.Hatch(new Rect(bar.x + 2f, bar.y + 2f, (bar.width - 4f) * progress, bar.height - 4f), new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.5f));
                    }
                }
                else
                {
                    InkUi.Hatch(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.3f));
                    InkUi.Frame(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.5f), 1f);
                    if (list) InkUi.Text(text, "?", InkUi.Title, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.45f));
                }
            }
            if (Event.current.type == EventType.Repaint) _shownRevealed = Mathf.Max(_shownRevealed, _loot.RevealedCount - 1);

            float by = sheet.yMax - 62f;
            if (InkUi.PaperButton(new Rect(sheet.x + 26f, by, 190f, 40f), "Pegar tudo", true)) PlayerRun.Local?.RequestTake(_loot, -1);
            if (InkUi.PaperButton(new Rect(sheet.x + 232f, by, sheet.width - 258f, 40f), "Fechar")) CloseLoot();
        }

        /// <summary>
        /// O espaço que está sendo revelado: a moldura passa pelas cores das raridades cada vez mais devagar
        /// (jackpot). A cor final não é conhecida aqui; o servidor manda o item quando o tempo acaba.
        /// </summary>
        private static void SpinCell(Rect r, float progress, int index)
        {
            float speed = Mathf.Lerp(18f, 3f, progress);
            int color = Mathf.FloorToInt(Time.time * speed + index * 1.7f) % 5;
            Color c = InkUi.RarityInk((Rarity)color);
            InkUi.Fill(r, new Color(1f, 0.98f, 0.92f, 0.3f));
            InkUi.Hatch(new Rect(r.x, r.y + r.height * (1f - progress), r.width, r.height * progress), new Color(c.r, c.g, c.b, 0.5f));
            InkUi.Frame(r, c, 3f);
            InkUi.Text(r, "?", InkUi.Title, c, TextAnchor.MiddleCenter);
        }

        private bool EntryCell(Rect r, PlayerEquipment eq, LootEntry e, bool fresh, bool showName)
        {
            if (e.IsResource)
            {
                string name = showName ? LootSettings.Name((ItemId)e.Resource) : null;
                bool hover = DrawCellBody(r, e.Rarity, name, e.Amount, fresh, true);
                if (hover) Hover(e);
                return GUI.Button(r, GUIContent.none, GUIStyle.none);
            }
            ItemDefinition def = eq.Def(e.Item);
            bool h = DrawCellBody(r, e.Item.Rarity, showName ? def?.DisplayName ?? "?" : null, e.Item.Count, fresh, true);
            if (h) Hover(e);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>Espaço de item: papel claro, moldura da raridade em tinta, nome dentro. Devolve true no clique.</summary>
        private bool Cell(Rect r, ItemStack s, ItemDefinition def, bool fresh, bool hoverable)
        {
            if (s.IsEmpty)
            {
                InkUi.Frame(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.3f), 1f);
                return false;
            }
            bool hover = DrawCellBody(r, s.Rarity, def != null ? def.DisplayName : "?", s.Count, fresh, hoverable);
            if (hover) Hover(LootEntry.OfItem(s));
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private static bool DrawCellBody(Rect r, Rarity rarity, string name, int count, bool fresh, bool hoverable)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            InkUi.Fill(r, new Color(1f, 0.98f, 0.92f, 0.3f));
            if (hover && hoverable) InkUi.Hatch(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.12f));
            if (fresh)
            {
                float glow = 0.5f + 0.5f * Mathf.Sin(Time.time * 12f);
                Color light = InkUi.RarityLight(rarity);
                InkUi.Frame(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), new Color(light.r, light.g, light.b, glow), 3f);
            }
            InkUi.Frame(r, InkUi.RarityInk(rarity), hover ? 3f : 2.6f);
            if (name != null) InkUi.Text(new Rect(r.x + 4f, r.y + 3f, r.width - 8f, r.height - 8f), name, InkUi.Small, InkUi.Ink);
            if (count > 1) InkUi.Text(new Rect(r.x, r.yMax - 18f, r.width - 4f, 16f), $"{count}", InkUi.BodyS, InkUi.Ink, TextAnchor.MiddleRight);
            return hover;
        }

        private void Hover(LootEntry e)
        {
            _hasHover = true;
            _hoverEntry = e;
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

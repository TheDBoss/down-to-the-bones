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
    /// Arrastar move, equipa ou larga. Ctrl+clique equipa direto (do armazenamento ou do saque). Shift+clique passa entre
    /// armazenamento e saque aberto; sem saque, equipa. Equipado, bolsa e bolso voltam para o armazenamento.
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

        // ---------- Desenho (estilo Nanquim) e arrastar ----------

        private static readonly string[] SlotNames = { "Arma", "Armadura", "Botas", "Relíquia", "Bolsa de utilidades", "Mochila", "Bolso mágico" };
        private static readonly string[] SlotKeys = { "Esq", "Q", "Espaço", "E", "1-5", null, null };

        private const float SheetGap = 36f;
        private const float Pitch = 64f;     // tamanho de uma casa da grade
        private const float PackW = 520f;    // folha do armazenamento: cabe a maior grade (7 colunas)
        private const int LootColumns = 5;
        private const float DragStart = 6f;  // pixels até virar arrasto

        private enum Src : byte { None, Backpack, Equip, Bag, Pocket, Loot }

        private struct Hit
        {
            public Rect Rect;
            public Src Src;
            public int Index;
        }

        private readonly List<Hit> _hits = new();
        private readonly Rect[] _equipRects = new Rect[Loadout.SlotCount];
        private readonly Rect[] _bagRects = new Rect[Loadout.MaxBagSlots];
        private Rect _pocketRect, _gridRect, _lootRect, _equipSheet, _packSheet;
        private Vector2Int _grid;
        private readonly List<Vector2Int> _lootSizes = new();
        private readonly List<Vector2Int> _lootPos = new();

        // Arrasto: botão apertado num item (pendente) e, passado DragStart, arrastando.
        private Src _pressSrc;
        private int _pressIndex;
        private Vector2 _pressAt;
        private Vector2 _grab;          // posição do mouse dentro do item, no clique
        private bool _dragging;
        private Src _selSrc;
        private int _selIndex = -1;

        private void OnGUI()
        {
            PlayerEquipment eq = PlayerEquipment.Local;
            if (eq == null || (!_open && _loot == null))
            {
                _pressSrc = Src.None;
                _dragging = false;
                return;
            }
            GUI.depth = -20; // na frente de tudo: HUD, nomes e números de dano
            InkUi.Begin();
            _hasHover = false;
            _hits.Clear();

            InkUi.Fill(new Rect(0f, 0f, InkUi.W, InkUi.H), new Color(0f, 0f, 0f, 0.5f));
            float total = 400f + SheetGap + PackW + (_loot != null ? SheetGap + 400f : 0f);
            float x = Mathf.Max(20f, (InkUi.W - total) / 2f);
            float y = Mathf.Max(60f, (InkUi.H - 720f) / 2f - 10f);

            _equipSheet = new Rect(x, y, 400f, 720f);
            _packSheet = new Rect(x + 400f + SheetGap, y + 16f, PackW, 720f);
            DrawEquipment(eq, _equipSheet);
            Rect detail = DrawBackpack(eq, _packSheet);
            _lootRect = default;
            if (_loot != null) DrawLoot(eq, x + 400f + SheetGap + PackW + SheetGap, y + 32f);
            if (!_hasHover && _selIndex >= 0) HoverSelected(eq);
            DrawDetail(eq, detail);

            // Dicas acima das folhas: embaixo ficariam por cima da barra de habilidades.
            InkUi.Text(new Rect(x, y - 40f, InkUi.W - 2f * x, 26f),
                "<b>Arrastar</b> move, equipa ou larga fora     <b>Shift+clique</b> passa entre armazenamento e saque     <b>Ctrl+clique</b> equipa     <b>Tab</b> fecha",
                InkUi.BodyS, InkUi.Bone, null, true);

            if (_dragging) DrawDragGhost(eq);
            HandleMouse(eq);
            InkUi.End();
        }

        private static void Sheet(Rect r, string title, string right = null)
        {
            InkUi.Paper(r, 1.4f);
            InkUi.Text(new Rect(r.x + 26f, r.y + 18f, r.width - 52f, 36f), title, InkUi.Title, InkUi.Ink);
            if (right != null) InkUi.Text(new Rect(r.x + 26f, r.y + 18f, r.width - 52f, 36f), right, InkUi.Body, InkUi.Ink, TextAnchor.MiddleRight);
            InkUi.Fill(new Rect(r.x + 24f, r.y + 58f, r.width - 48f, 2f), InkUi.Ink);
        }

        private bool IsDragged(Src src, int index) => _dragging && _pressSrc == src && _pressIndex == index;

        /// <summary>
        /// Folha do equipamento (estrutura do Rob Run, traço Nanquim): cada espaço tem o tamanho real do item na
        /// grade. Em cima arma (1x2), armadura (2x2) e mochila (2x2); depois botas e relíquia; a bolsa de utilidades
        /// com os 5 espaços dela ao lado e o bolso mágico com os 4 dele (X = espaço que esse item não tem).
        /// Espaço vazio mostra a silhueta do que entra nele.
        /// </summary>
        private void DrawEquipment(PlayerEquipment eq, Rect sheet)
        {
            Sheet(sheet, "Equipamento");
            float left = sheet.x + 26f, top = sheet.y + 100f;
            const float gapA = 14f, gapB = 30f;
            EquipSlot[] rowA = { EquipSlot.Arma, EquipSlot.Armadura, EquipSlot.Mochila };
            EquipSlot? target = DraggedSlot(eq);

            float x = left;
            foreach (EquipSlot slot in rowA)
            {
                Vector2Int z = SlotSize(slot);
                EquipBox(eq, slot, new Rect(x, top, z.x * Pitch, z.y * Pitch), target);
                x += z.x * Pitch + gapA;
            }
            // Botas e relíquia.
            float y = top + 2f * Pitch + 42f;
            EquipBox(eq, EquipSlot.Botas, new Rect(left, y, Pitch, Pitch), target);
            EquipBox(eq, EquipSlot.Reliquia, new Rect(left + Pitch + gapB, y, Pitch, Pitch), target);

            // Bolsa de utilidades e, ao lado, o que vai dentro dela (X = espaço que essa bolsa não tem).
            y += Pitch + 42f;
            EquipBox(eq, EquipSlot.Bolsa, new Rect(left, y, Pitch, Pitch), target);
            float sx = left + Pitch + gapA;
            for (int i = 0; i < Loadout.MaxBagSlots; i++)
            {
                var r = new Rect(sx + i * (Inner + 4f), y + (Pitch - Inner) / 2f, Inner, Inner);
                _bagRects[i] = i < eq.BagSlots ? r : default;
                if (i >= eq.BagSlots) { Locked(r); continue; }
                InkUi.Text(new Rect(r.x, r.y - 20f, r.width, 18f), $"{i + 1}", InkUi.CapsXS, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.6f), TextAnchor.MiddleCenter);
                if (_dragging && r.Contains(Event.current.mousePosition)) InkUi.Frame(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), InkUi.Ink, 1f);
                ItemStack st = i < eq.Bag.Count ? eq.Bag[i] : ItemStack.Empty;
                ItemCell(r, st, eq.Def(st), Src.Bag, i);
            }

            // Bolso mágico e o que está dentro dele (salvo na morte).
            y += Pitch + 42f;
            EquipBox(eq, EquipSlot.BolsoMagico, new Rect(left, y, Pitch, Pitch), target);
            InkUi.Text(new Rect(sx, y - 24f, 220f, 20f), "salvo na morte", InkUi.ItalicS, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.7f), TextAnchor.MiddleLeft);
            const int maxPocket = 4;
            float py = y + (Pitch - Inner) / 2f;
            _pocketRect = eq.PocketSlots > 0 ? new Rect(sx - 4f, py - 4f, eq.PocketSlots * (Inner + 4f) + 4f, Inner + 8f) : default;
            if (_dragging && _pocketRect.Contains(Event.current.mousePosition)) InkUi.Hatch(_pocketRect, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.12f));
            for (int i = 0; i < maxPocket; i++)
            {
                var r = new Rect(sx + i * (Inner + 4f), py, Inner, Inner);
                if (i >= eq.PocketSlots) { Locked(r); continue; }
                ItemStack st = i < eq.Pocket.Count ? eq.Pocket[i] : ItemStack.Empty;
                ItemCell(r, st, eq.Def(st), Src.Pocket, i);
            }
        }

        private const float Inner = 52f; // espaços de dentro da bolsa e do bolso

        /// <summary>Casa que o recipiente atual não tem: hachura clara e um X de tinta.</summary>
        private static void Locked(Rect r)
        {
            InkUi.Hatch(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.16f));
            InkUi.Frame(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.25f), 1f);
            InkUi.Text(r, "×", InkUi.Title, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.35f), TextAnchor.MiddleCenter);
        }

        /// <summary>Tamanho do espaço = tamanho do item que entra nele (em casas).</summary>
        private static Vector2Int SlotSize(EquipSlot slot) => slot switch
        {
            EquipSlot.Arma => GridRules.Size(ItemKind.Arma),
            EquipSlot.Armadura => GridRules.Size(ItemKind.Armadura),
            EquipSlot.Mochila => GridRules.Size(ItemKind.Mochila),
            _ => Vector2Int.one,
        };

        /// <summary>Em que espaço entraria o item sendo arrastado (para acender o espaço certo).</summary>
        private EquipSlot? DraggedSlot(PlayerEquipment eq)
        {
            if (!_dragging || !TryGetItem(eq, _pressSrc, _pressIndex, out LootEntry e) || e.IsResource) return null;
            ItemDefinition d = eq.Def(e.Item);
            return d != null && Loadout.SlotFor(d.Kind, out EquipSlot slot) ? slot : null;
        }

        private void EquipBox(PlayerEquipment eq, EquipSlot slot, Rect r, EquipSlot? target)
        {
            int i = (int)slot;
            _equipRects[i] = new Rect(r.x - 6f, r.y - 6f, r.width + 12f, r.height + 12f);
            // Rótulo e tecla em cima do espaço.
            string label = slot == EquipSlot.Bolsa ? "Bolsa" : slot == EquipSlot.BolsoMagico ? "Bolso" : SlotNames[i];
            InkUi.Text(new Rect(r.x - 4f, r.y - 24f, r.width + 40f, 20f), label, InkUi.CapsXS, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.75f), TextAnchor.MiddleLeft);
            string key = slot == EquipSlot.Botas ? "Esp" : SlotKeys[i]; // curto: os espaços 1x1 ficam lado a lado
            if (key != null) InkUi.Key(r.x - 4f + InkUi.Width(label, InkUi.CapsXS) + 6f, r.y - 26f, key);

            ItemStack s = eq.Equipped(slot);
            InkUi.Fill(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.06f));
            if (s.IsEmpty || IsDragged(Src.Equip, i)) Silhouette(slot, r);
            else InkUi.Fill(r, WithAlpha(InkUi.RarityLight(s.Rarity), 0.3f)); // fundo na cor da raridade
            if (target == slot) InkUi.Hatch(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.22f));
            InkUi.Frame(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, target == slot ? 0.9f : 0.45f), target == slot ? 2.5f : 1.5f);
            if (!s.IsEmpty) ItemCell(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), s, eq.Def(s), Src.Equip, i);
        }

        private static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, a);

        /// <summary>Silhueta de tinta clara do que entra no espaço (provisória até os ícones em nanquim).</summary>
        private static void Silhouette(EquipSlot slot, Rect r)
        {
            string icon = slot switch
            {
                EquipSlot.Arma => "espada_escudo",
                EquipSlot.Armadura => "armadura_media",
                EquipSlot.Mochila => "mochila",
                EquipSlot.Botas => "botas_comuns",
                EquipSlot.Reliquia => "lanterna",
                EquipSlot.Bolsa => "bolsa",
                _ => "bolso_magico",
            };
            float pad = Mathf.Min(r.width, r.height) * 0.16f;
            if (InkUi.DrawIcon(new Rect(r.x + pad, r.y + pad, r.width - 2f * pad, r.height - 2f * pad), icon, 0.18f)) return;
            Color c = new(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.2f);
            float w = r.width, h = r.height;
            void F(float x, float y, float fw, float fh) => InkUi.Fill(new Rect(r.x + x * w, r.y + y * h, fw * w, fh * h), c);
            switch (slot)
            {
                case EquipSlot.Arma: // espada em pé
                    F(0.44f, 0.08f, 0.12f, 0.56f); F(0.22f, 0.64f, 0.56f, 0.05f); F(0.45f, 0.69f, 0.10f, 0.16f); F(0.40f, 0.85f, 0.20f, 0.05f);
                    break;
                case EquipSlot.Armadura: // peitoral com ombreiras
                    F(0.12f, 0.16f, 0.22f, 0.16f); F(0.66f, 0.16f, 0.22f, 0.16f); F(0.26f, 0.22f, 0.48f, 0.56f); F(0.32f, 0.78f, 0.36f, 0.08f);
                    break;
                case EquipSlot.Mochila: // corpo, aba e alças
                    F(0.22f, 0.22f, 0.56f, 0.64f); F(0.18f, 0.18f, 0.64f, 0.20f); F(0.40f, 0.08f, 0.20f, 0.12f); F(0.30f, 0.52f, 0.40f, 0.18f);
                    break;
                case EquipSlot.Botas: // bota em L
                    F(0.32f, 0.16f, 0.30f, 0.52f); F(0.32f, 0.62f, 0.48f, 0.20f);
                    break;
                case EquipSlot.Reliquia: // amuleto na corrente
                    F(0.48f, 0.12f, 0.04f, 0.26f); F(0.32f, 0.38f, 0.36f, 0.36f); F(0.40f, 0.46f, 0.20f, 0.20f);
                    break;
                case EquipSlot.Bolsa: // bolsinha amarrada
                    F(0.24f, 0.40f, 0.52f, 0.44f); F(0.36f, 0.26f, 0.28f, 0.16f); F(0.30f, 0.36f, 0.40f, 0.05f);
                    break;
                default: // bolso mágico: bolso com uma faísca
                    F(0.22f, 0.36f, 0.56f, 0.46f); F(0.22f, 0.36f, 0.56f, 0.10f); F(0.62f, 0.12f, 0.06f, 0.20f); F(0.55f, 0.19f, 0.20f, 0.06f);
                    break;
            }
        }

        /// <summary>Folha do armazenamento: grade (recursos inclusos) e o detalhe do item. Devolve onde vai o detalhe do item.</summary>
        private Rect DrawBackpack(PlayerEquipment eq, Rect sheet)
        {
            _grid = eq.BackpackGrid;
            Sheet(sheet, "Armazenamento", $"{eq.BackpackUsedCells} / {_grid.x * _grid.y}");
            // Mostra sempre a grade da maior mochila; o que a mochila atual não alcança fica com X.
            Vector2Int max = GridRules.Backpack(true, Rarity.Lendario);
            float x0 = sheet.x + (sheet.width - max.x * Pitch) / 2f, y = sheet.y + 76f;
            _gridRect = new Rect(x0, y, _grid.x * Pitch, _grid.y * Pitch);

            for (int gy = 0; gy < max.y; gy++)
            for (int gx = 0; gx < max.x; gx++)
            {
                var c = new Rect(x0 + gx * Pitch, y + gy * Pitch, Pitch, Pitch);
                if (gx < _grid.x && gy < _grid.y) InkUi.Fill(c, new Color(1f, 0.98f, 0.92f, 0.22f));
                else Locked(new Rect(c.x + 3f, c.y + 3f, c.width - 6f, c.height - 6f));
            }
            for (int gx = 0; gx <= _grid.x; gx++) InkUi.Fill(new Rect(x0 + gx * Pitch - 0.5f, y, 1f, _gridRect.height), new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.28f));
            for (int gy = 0; gy <= _grid.y; gy++) InkUi.Fill(new Rect(x0, y + gy * Pitch - 0.5f, _gridRect.width, 1f), new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.28f));
            InkUi.Frame(new Rect(x0 - 2f, y - 2f, _gridRect.width + 4f, _gridRect.height + 4f), InkUi.Ink, 2f);

            for (int i = 0; i < eq.Backpack.Count; i++)
            {
                ItemStack s = eq.Backpack[i];
                Vector2Int z = eq.SizeOf(s);
                var r = new Rect(x0 + s.X * Pitch + 3f, y + s.Y * Pitch + 3f, z.x * Pitch - 6f, z.y * Pitch - 6f);
                ItemCell(r, s, eq.Def(s), Src.Backpack, i);
            }
            if (_dragging) DrawGridPreview(eq);
            y += max.y * Pitch + 18f;
            InkUi.Text(new Rect(sheet.x + 26f, y, sheet.width - 52f, 22f),
                eq.Equipped(EquipSlot.Mochila).IsEmpty ? "Sem mochila: só os bolsos da roupa. Ache uma mochila para liberar as casas com X." :
                "Mochila melhor libera as casas com X.", InkUi.ItalicS, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.7f));
            y += 28f;

            InkUi.Fill(new Rect(sheet.x + 24f, y + 4f, sheet.width - 48f, 1.5f), InkUi.Ink);
            return new Rect(sheet.x + 26f, y + 14f, sheet.width - 52f, sheet.yMax - y - 30f);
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
                desc = "Vale ouro na extração. Não ocupa a grade.";
            }
            else
            {
                ItemDefinition def = eq.Def(_hoverEntry.Item);
                Vector2Int z = eq.SizeOf(_hoverEntry.Item);
                name = def != null ? def.DisplayName : "?";
                kind = $"{z.x}x{z.y} casas  ·  ×{RarityRules.Multiplier(_hoverEntry.Item.Rarity):F2} de poder";
                desc = def != null ? def.Description : "";
            }
            Rarity rar = _hoverEntry.Rarity;
            InkUi.Text(new Rect(r.x, r.y, r.width, 28f), name, InkUi.Body, InkUi.Ink);
            InkUi.Text(new Rect(r.x, r.y, r.width, 28f), RarityRules.Name(rar), InkUi.ItalicS, InkUi.RarityInk(rar), TextAnchor.MiddleRight);
            InkUi.Text(new Rect(r.x, r.y + 28f, r.width, 20f), kind, InkUi.CapsXS, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.7f), TextAnchor.MiddleLeft);
            InkUi.Text(new Rect(r.x, r.y + 52f, r.width, r.height - 52f), desc, InkUi.Wrap, InkUi.Ink);
        }

        /// <summary>
        /// Contêiner em grade (5 colunas): os itens ficam na ordem que o servidor revelou, cada um na primeira casa
        /// livre com o seu tamanho; os que faltam revelar ocupam 1 casa com "?". Pego = casa vazia (não mexe nos outros).
        /// </summary>
        private void DrawLoot(PlayerEquipment eq, float x, float y)
        {
            int total = _loot.Total;
            _lootSizes.Clear();
            for (int i = 0; i < total; i++)
            {
                if (i < _loot.RevealedCount)
                {
                    LootEntry e = _loot.Revealed[i];
                    _lootSizes.Add(e.IsResource ? Vector2Int.one : eq.SizeOf(e.Item));
                }
                else _lootSizes.Add(Vector2Int.one);
            }
            int rows = Mathf.Max(1, GridRules.Pack(_lootSizes, LootColumns, _lootPos));

            float gridW = LootColumns * Pitch;
            float h = 104f + rows * Pitch + 86f;
            var sheet = new Rect(x, y, 400f, h);
            _lootRect = sheet;
            string label = string.IsNullOrEmpty(_loot.Label) ? "Contêiner" : _loot.Label;
            Sheet(sheet, char.ToUpper(label[0]) + label.Substring(1));
            string state = _loot.IsRevealing ? "Saqueando… você está exposto" :
                _loot.FullyRevealed ? "Tudo revelado" : "Parado: F para continuar";
            InkUi.Text(new Rect(sheet.x + 26f, sheet.y + 64f, 300f, 24f), state, InkUi.ItalicS, _loot.IsRevealing ? InkUi.Blood : InkUi.Ink);
            InkUi.Text(new Rect(sheet.x + 26f, sheet.y + 64f, sheet.width - 52f, 24f), $"{_loot.RevealedCount} / {total}", InkUi.BodyS, InkUi.Ink, TextAnchor.MiddleRight);

            float gx = sheet.x + (sheet.width - gridW) / 2f, gy = sheet.y + 98f;
            var gridRect = new Rect(gx, gy, gridW, rows * Pitch);
            InkUi.Fill(gridRect, new Color(1f, 0.98f, 0.92f, 0.22f));
            for (int c = 0; c <= LootColumns; c++) InkUi.Fill(new Rect(gx + c * Pitch - 0.5f, gy, 1f, gridRect.height), new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.28f));
            for (int r0 = 0; r0 <= rows; r0++) InkUi.Fill(new Rect(gx, gy + r0 * Pitch - 0.5f, gridW, 1f), new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.28f));
            InkUi.Frame(new Rect(gx - 2f, gy - 2f, gridW + 4f, gridRect.height + 4f), InkUi.Ink, 2f);

            uint tick = InstanceFinder.TimeManager != null ? InstanceFinder.TimeManager.Tick : 0;
            for (int i = 0; i < total; i++)
            {
                Vector2Int p = _lootPos[i], z = _lootSizes[i];
                var r = new Rect(gx + p.x * Pitch + 3f, gy + p.y * Pitch + 3f, Mathf.Min(z.x, LootColumns) * Pitch - 6f, z.y * Pitch - 6f);
                if (i < _loot.RevealedCount)
                {
                    LootEntry e = _loot.Revealed[i];
                    if (e.Taken) continue;
                    if (IsDragged(Src.Loot, i)) { InkUi.Frame(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.35f), 1f); continue; }
                    string name = e.IsResource ? LootSettings.Name((ItemId)e.Resource) : eq.Def(e.Item) is { } d ? d.DisplayName : "?";
                    if (DrawCellBody(r, e.Rarity, name, e.Amount, i >= _shownRevealed, true, icon: IconOf(eq, e))) Hover(e);
                    _hits.Add(new Hit { Rect = r, Src = Src.Loot, Index = i });
                }
                else if (i == _loot.RevealedCount && _loot.IsRevealing)
                {
                    SpinCell(r, _loot.RevealProgress(tick), i);
                }
                else
                {
                    InkUi.Hatch(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.3f));
                    InkUi.Text(r, "?", InkUi.Title, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.45f), TextAnchor.MiddleCenter);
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

        /// <summary>Desenha um item (ou espaço vazio) e registra onde ele está para o clique e o arrasto.</summary>
        private void ItemCell(Rect r, ItemStack s, ItemDefinition def, Src src, int index)
        {
            if (s.IsEmpty)
            {
                if (src != Src.Backpack) InkUi.Frame(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.3f), 1f);
                return;
            }
            if (IsDragged(src, index))
            {
                InkUi.Frame(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.35f), 1f);
                return;
            }
            bool selected = _selSrc == src && _selIndex == index;
            if (DrawCellBody(r, s.Rarity, def != null ? def.DisplayName : "?", s.Count, false, true, selected, def?.Id)) Hover(LootEntry.OfItem(s));
            _hits.Add(new Hit { Rect = r, Src = src, Index = index });
        }

        private static bool DrawCellBody(Rect r, Rarity rarity, string name, int count, bool fresh, bool hoverable, bool selected = false, string icon = null)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            InkUi.Fill(r, new Color(1f, 0.98f, 0.92f, 0.45f));
            if ((hover && hoverable) || selected) InkUi.Hatch(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, selected ? 0.18f : 0.12f));
            if (fresh)
            {
                float glow = 0.5f + 0.5f * Mathf.Sin(Time.time * 12f);
                Color light = InkUi.RarityLight(rarity);
                InkUi.Frame(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), new Color(light.r, light.g, light.b, glow), 3f);
            }
            InkUi.Frame(r, InkUi.RarityInk(rarity), hover || selected ? 3f : 2.6f);
            // Com ícone, o nome fica só no detalhe (passar o mouse); sem ícone, o nome escrito no quadrado.
            float pad = Mathf.Min(r.width, r.height) * 0.14f + 2f;
            if (InkUi.DrawIcon(new Rect(r.x + pad, r.y + pad, r.width - 2f * pad, r.height - 2f * pad), icon)) name = null;
            if (name != null)
            {
                var tr = new Rect(r.x + 4f, r.y + 3f, r.width - 8f, r.height - 8f);
                InkUi.Text(tr, name, FitStyle(name, tr), InkUi.Ink);
            }
            if (count > 1) InkUi.Text(new Rect(r.x, r.yMax - 18f, r.width - 4f, 16f), $"{count}", InkUi.BodyS, InkUi.Ink, TextAnchor.MiddleRight);
            return hover;
        }

        private static GUIStyle _tiny;

        /// <summary>Letra do nome no quadrado: a pequena, ou uma menor se o nome não couber (até entrarem os ícones).</summary>
        private static GUIStyle FitStyle(string name, Rect r)
        {
            if (InkUi.Small.CalcHeight(new GUIContent(name), r.width) <= r.height) return InkUi.Small;
            _tiny ??= new GUIStyle(InkUi.Small) { fontSize = 11 };
            return _tiny;
        }

        private void Hover(LootEntry e)
        {
            _hasHover = true;
            _hoverEntry = e;
        }

        private void HoverSelected(PlayerEquipment eq)
        {
            if (TryGetItem(eq, _selSrc, _selIndex, out LootEntry e)) Hover(e);
            else _selIndex = -1;
        }

        // ---------- Mouse: clique, Shift+clique e arrastar ----------

        private bool TryGetItem(PlayerEquipment eq, Src src, int index, out LootEntry entry)
        {
            entry = default;
            ItemStack s = ItemStack.Empty;
            switch (src)
            {
                case Src.Backpack: if (index >= 0 && index < eq.Backpack.Count) s = eq.Backpack[index]; break;
                case Src.Equip: if (index >= 0 && index < Loadout.SlotCount) s = eq.Equipped((EquipSlot)index); break;
                case Src.Bag: if (index >= 0 && index < eq.Bag.Count) s = eq.Bag[index]; break;
                case Src.Pocket: if (index >= 0 && index < eq.Pocket.Count) s = eq.Pocket[index]; break;
                case Src.Loot:
                    if (_loot == null || index < 0 || index >= _loot.RevealedCount || _loot.Revealed[index].Taken) return false;
                    entry = _loot.Revealed[index];
                    return true;
            }
            if (s.IsEmpty) return false;
            entry = LootEntry.OfItem(s);
            return true;
        }

        private Vector2Int DraggedSize(PlayerEquipment eq)
        {
            if (!TryGetItem(eq, _pressSrc, _pressIndex, out LootEntry e)) return Vector2Int.one;
            return e.IsResource ? Vector2Int.one : eq.SizeOf(e.Item);
        }

        /// <summary>Casa da mochila onde cairia o canto do item arrastado (pode ser fora da grade).</summary>
        private Vector2Int DropCell()
        {
            Vector2 topLeft = Event.current.mousePosition - _grab - _gridRect.position;
            return new Vector2Int(Mathf.RoundToInt(topLeft.x / Pitch), Mathf.RoundToInt(topLeft.y / Pitch));
        }

        private bool OverGrid(PlayerEquipment eq)
        {
            Vector2Int c = DropCell(), z = DraggedSize(eq);
            var r = new Rect(_gridRect.x + c.x * Pitch, _gridRect.y + c.y * Pitch, z.x * Pitch, z.y * Pitch);
            return _gridRect.Overlaps(r) && _gridRect.Contains(Event.current.mousePosition);
        }

        private bool DropTargetIsEquip(int slot) => _equipRects[slot].Contains(Event.current.mousePosition);

        /// <summary>Sombra na grade mostrando onde o item vai cair: tinta se cabe, sangue se não cabe.</summary>
        private void DrawGridPreview(PlayerEquipment eq)
        {
            if (!OverGrid(eq) || !TryGetItem(eq, _pressSrc, _pressIndex, out LootEntry e)) return;
            if (e.IsResource) return;
            Vector2Int c = DropCell(), z = eq.SizeOf(e.Item);
            bool fits = eq.Fits(e.Item, c.x, c.y, _pressSrc == Src.Backpack ? _pressIndex : -1);
            var r = new Rect(_gridRect.x + c.x * Pitch, _gridRect.y + c.y * Pitch, z.x * Pitch, z.y * Pitch);
            Color col = fits ? InkUi.Ink : InkUi.Blood;
            InkUi.Hatch(r, new Color(col.r, col.g, col.b, 0.35f));
            InkUi.Frame(r, col, 2f);
        }

        /// <summary>O item arrastado, preso ao mouse, no tamanho da grade.</summary>
        private void DrawDragGhost(PlayerEquipment eq)
        {
            if (!TryGetItem(eq, _pressSrc, _pressIndex, out LootEntry e)) { _dragging = false; _pressSrc = Src.None; return; }
            Vector2Int z = e.IsResource ? Vector2Int.one : eq.SizeOf(e.Item);
            Vector2 p = Event.current.mousePosition - _grab;
            var r = new Rect(p.x + 3f, p.y + 3f, z.x * Pitch - 6f, z.y * Pitch - 6f);
            string name = e.IsResource ? LootSettings.Name((ItemId)e.Resource) : eq.Def(e.Item) is { } d ? d.DisplayName : "?";
            InkUi.Fill(new Rect(r.x + 4f, r.y + 6f, r.width, r.height), InkUi.Shadow);
            InkUi.Fill(r, new Color(InkUi.PaperTint.r, InkUi.PaperTint.g, InkUi.PaperTint.b, 0.95f));
            DrawCellBody(r, e.Rarity, name, e.Amount, false, false, icon: IconOf(eq, e));
        }

        private static string IconOf(PlayerEquipment eq, LootEntry e) =>
            e.IsResource ? InkUi.ResourceIcon((ItemId)e.Resource) : eq.Def(e.Item)?.Id;

        private void HandleMouse(PlayerEquipment eq)
        {
            Event ev = Event.current;
            if (ev.button != 0) return;
            Vector2 m = ev.mousePosition;
            switch (ev.type)
            {
                case EventType.MouseDown:
                {
                    for (int i = _hits.Count - 1; i >= 0; i--)
                    {
                        Hit h = _hits[i];
                        if (!h.Rect.Contains(m)) continue;
                        if (ev.control || ev.command) QuickEquip(eq, h.Src, h.Index);
                        else if (ev.shift) QuickMove(eq, h.Src, h.Index);
                        else
                        {
                            _pressSrc = h.Src;
                            _pressIndex = h.Index;
                            _pressAt = m;
                            _grab = m - h.Rect.position + new Vector2(3f, 3f);
                            if (h.Src != Src.Backpack && h.Src != Src.Loot) _grab = new Vector2(Pitch * 0.5f, Pitch * 0.5f);
                        }
                        ev.Use();
                        return;
                    }
                    _selIndex = -1;
                    break;
                }
                case EventType.MouseDrag:
                    if (_pressSrc != Src.None && !_dragging && (m - _pressAt).sqrMagnitude > DragStart * DragStart) _dragging = true;
                    if (_pressSrc != Src.None) ev.Use();
                    break;
                case EventType.MouseUp:
                    if (_pressSrc == Src.None) break;
                    if (_dragging) Drop(eq);
                    else { _selSrc = _pressSrc; _selIndex = _pressIndex; }
                    _pressSrc = Src.None;
                    _dragging = false;
                    ev.Use();
                    break;
            }
        }

        /// <summary>Ctrl+clique: equipa direto (do armazenamento ou do saque) e troca com o que estava no espaço.</summary>
        private void QuickEquip(PlayerEquipment eq, Src src, int index)
        {
            switch (src)
            {
                case Src.Loot: PlayerRun.Local?.RequestTakeAndEquip(_loot, index); break;
                case Src.Backpack: eq.RequestEquip(index); break;
                default: QuickMove(eq, src, index); return;
            }
            _selIndex = -1;
        }

        /// <summary>
        /// Shift+clique: com saque aberto, passa entre o armazenamento e o contêiner. Sem saque, equipa o que está no
        /// armazenamento (igual ao Ctrl). Equipado, bolsa e bolso voltam para o armazenamento.
        /// </summary>
        private void QuickMove(PlayerEquipment eq, Src src, int index)
        {
            switch (src)
            {
                case Src.Loot: PlayerRun.Local?.RequestTake(_loot, index); break;
                case Src.Backpack:
                    if (_loot != null) PlayerRun.Local?.RequestPut(_loot, index);
                    else eq.RequestEquip(index);   // consumível vai para a bolsa de utilidades
                    break;
                case Src.Equip: eq.RequestUnequip((EquipSlot)index); break;
                case Src.Bag: eq.RequestUnbag(index); break;
                case Src.Pocket: eq.RequestFromPocket(index); break;
            }
            _selIndex = -1;
        }

        /// <summary>Soltou o item arrastado: decide o pedido ao servidor pelo lugar onde o mouse está.</summary>
        private void Drop(PlayerEquipment eq)
        {
            Vector2 m = Event.current.mousePosition;
            Src src = _pressSrc;
            int index = _pressIndex;
            _selIndex = -1;

            if (OverGrid(eq))
            {
                Vector2Int c = DropCell();
                switch (src)
                {
                    case Src.Backpack: eq.RequestMove(index, c.x, c.y); break;
                    case Src.Equip: eq.RequestUnequip((EquipSlot)index, c.x, c.y); break;
                    case Src.Bag: eq.RequestUnbag(index, c.x, c.y); break;
                    case Src.Pocket: eq.RequestFromPocket(index, c.x, c.y); break;
                    case Src.Loot: PlayerRun.Local?.RequestTake(_loot, index, c.x, c.y); break;
                }
                return;
            }
            for (int i = 0; i < Loadout.SlotCount; i++)
            {
                if (!_equipRects[i].Contains(m)) continue;
                if (src == Src.Backpack) eq.RequestEquip(index);
                else if (src == Src.Loot) PlayerRun.Local?.RequestTakeAndEquip(_loot, index);
                return;
            }
            for (int i = 0; i < Loadout.MaxBagSlots; i++)
            {
                if (!_bagRects[i].Contains(m)) continue;
                if (src == Src.Backpack) eq.RequestToBag(index, i);
                else if (src == Src.Loot) PlayerRun.Local?.RequestTake(_loot, index);
                return;
            }
            if (_pocketRect.Contains(m))
            {
                if (src == Src.Backpack) eq.RequestToPocket(index);
                return;
            }
            // Do armazenamento para a folha do saque: guarda no contêiner.
            if (_loot != null && _lootRect.Contains(m) && src == Src.Backpack)
            {
                PlayerRun.Local?.RequestPut(_loot, index);
                return;
            }
            // Fora das folhas: largar no chão (só o que está no armazenamento).
            bool onSheet = _equipSheet.Contains(m) || _packSheet.Contains(m) || _lootRect.Contains(m);
            if (!onSheet && src == Src.Backpack) eq.RequestDrop(index);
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

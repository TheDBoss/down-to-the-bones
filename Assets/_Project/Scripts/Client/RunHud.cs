using Game.Net;
using Game.Shared;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// HUD da partida no estilo Nanquim: cartão da mochila no canto com valor total, aviso "F ..." quando perto
    /// de algo, barra de extração, mensagens curtas, folha de resultado ao extrair e resumo no fim da partida.
    /// </summary>
    public class RunHud : MonoBehaviour
    {
        [SerializeField] private LootSettings _loot;
        [SerializeField] private MatchSettings _match;

        private string _notice;
        private float _noticeUntil;
        private string _summary;
        private float _summaryUntil;
        private int _summaryMatch;

        private LootSettings Loot => _loot != null ? _loot : LootSettings.Defaults;
        private MatchSettings Match => _match != null ? _match : MatchSettings.Defaults;

        private void OnEnable()
        {
            PlayerRun.Notice += OnNotice;
            RunState.SummaryReceived += OnSummary;
        }

        private void OnDisable()
        {
            PlayerRun.Notice -= OnNotice;
            RunState.SummaryReceived -= OnSummary;
        }

        private void OnNotice(string text)
        {
            _notice = text;
            _noticeUntil = Time.time + 3f;
        }

        private void OnSummary(string text, float seconds)
        {
            _summary = text;
            _summaryUntil = Time.time + seconds;
            _summaryMatch = RunState.Instance != null ? RunState.Instance.Match : 0;
        }

        private void OnGUI()
        {
            PlayerRun run = PlayerRun.Local;
            if (run == null) return;
            InkUi.Begin();
            DrawBag(run);

            bool summary = _summary != null && Time.time < _summaryUntil &&
                           RunState.Instance != null && RunState.Instance.Phase == MatchPhase.Summary &&
                           RunState.Instance.Match == _summaryMatch;
            if (summary)
            {
                DrawPanel("Fim da partida", _summary + $"\n<i>({Mathf.CeilToInt(_summaryUntil - Time.time)} s)</i>");
                InkUi.End();
                return;
            }

            if (run.IsExtracted)
            {
                DrawPanel("Você extraiu!", $"{LootRules.Describe(run.Counts())}\nValor: <b>{run.ExtractedValue}</b> de ouro\n\n" +
                          "<i>Assistindo o outro jogador até a partida acabar.</i>");
                InkUi.End();
                return;
            }

            if (!run.Health.IsDead && PlayerRun.FindTarget(run.transform.position, run.HasKey, Match.InteractRange, out InteractTarget target, run.HasSigil))
                DrawPrompt(target);

            if (run.ExtractProgress > 0f)
            {
                float w = 380f, x = InkUi.W / 2f - w / 2f, y = InkUi.H * 0.68f;
                InkUi.Text(new Rect(x, y - 30f, w, 26f), "Extraindo… fique no portal", InkUi.CapsM, InkUi.Bone, TextAnchor.MiddleCenter, true);
                InkUi.Bar(new Rect(x, y, w, 26f), run.ExtractProgress, InkUi.RarityInk(Rarity.Raro));
            }

            if (_notice != null && Time.time < _noticeUntil)
            {
                float w = Mathf.Min(InkUi.Width(_notice, InkUi.Italic) + 40f, 900f);
                var r = new Rect(InkUi.W / 2f - w / 2f, InkUi.H * 0.2f, w, 40f);
                InkUi.Paper(r);
                InkUi.Text(r, _notice, InkUi.Italic, InkUi.Ink, TextAnchor.MiddleCenter);
            }
            InkUi.End();
        }

        /// <summary>"F" de tinta + tira de papel com a ação. Bloqueado: só o texto, em sangue.</summary>
        private static void DrawPrompt(InteractTarget target)
        {
            string label = target.Label ?? "";
            bool hasKey = label.StartsWith("F: ");
            if (hasKey) label = label.Substring(3);
            if (label.Length > 0) label = char.ToUpper(label[0]) + label.Substring(1);
            float w = InkUi.Width(label, InkUi.Body) + 24f;
            float total = w + (hasKey ? 32f : 0f);
            float x = InkUi.W / 2f - total / 2f, y = InkUi.H * 0.6f;
            if (hasKey && !target.Blocked)
            {
                InkUi.Key(x, y + 7f, "F");
                x += 32f;
            }
            var r = new Rect(x, y, w, 36f);
            InkUi.Paper(r, 0.7f, target.Blocked ? InkUi.Blood : InkUi.Ink);
            InkUi.Text(r, label, target.Blocked ? InkUi.Italic : InkUi.Body, target.Blocked ? InkUi.Blood : InkUi.Ink, TextAnchor.MiddleCenter);
        }

        /// <summary>Cartão da mochila no canto inferior esquerdo: recursos, valor total e espaços de itens.</summary>
        private void DrawBag(PlayerRun run)
        {
            const float w = 300f;
            int[] counts = run.Counts();
            int lines = 0;
            foreach (int c in counts) if (c > 0) lines++;
            float h = 50f + Mathf.Max(1, lines) * 24f + 34f;
            float x = 28f, y = InkUi.H - 26f - 24f - h;
            var card = new Rect(x, y, w, h);
            InkUi.Paper(card);

            PlayerEquipment eq = PlayerEquipment.Local;
            InkUi.Text(new Rect(x + 14f, y + 8f, 160f, 30f), "Mochila", InkUi.Title, InkUi.Ink);
            if (eq != null)
                InkUi.Text(new Rect(x + w - 150f, y + 8f, 136f, 30f), $"{eq.BackpackUsedCells} / {eq.BackpackCapacity}", InkUi.Body, InkUi.Ink, TextAnchor.MiddleRight);
            InkUi.Fill(new Rect(x + 12f, y + 42f, w - 24f, 1.5f), InkUi.Ink);

            float ly = y + 50f;
            if (lines == 0)
            {
                InkUi.Text(new Rect(x + 14f, ly, w - 28f, 24f), eq != null && eq.Backpack.Count > 0 ? "sem recursos" : "vazia", InkUi.Italic, InkUi.Ink);
                ly += 24f;
            }
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] <= 0) continue;
                var item = (ItemId)i;
                string right = item == ItemId.Key ? "abre o Tesouro" : item == ItemId.Sigil ? "invoca no altar" : $"{counts[i] * Loot.Value(item)}";
                InkUi.Text(new Rect(x + 14f, ly, 170f, 24f), $"{LootSettings.Name(item)} ×{counts[i]}", InkUi.BodyS, InkUi.Ink);
                InkUi.Text(new Rect(x + 150f, ly, w - 164f, 24f), right, InkUi.ItalicS, InkUi.Ink, TextAnchor.MiddleRight);
                ly += 24f;
            }
            InkUi.Fill(new Rect(x + 12f, ly + 4f, w - 24f, 1f), new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.5f));
            InkUi.Text(new Rect(x + 14f, ly + 6f, w - 28f, 26f), "Valor", InkUi.CapsS, InkUi.Ink);
            InkUi.Text(new Rect(x + 14f, ly + 6f, w - 28f, 26f), $"<b>{LootRules.Value(counts, Loot)}</b> de ouro", InkUi.BodyS, InkUi.Ink, TextAnchor.MiddleRight);
            InkUi.Text(new Rect(x + 2f, card.yMax + 4f, 300f, 20f), "Tab · inventário     Esc · menu", InkUi.ItalicS, InkUi.Bone, null, true);
        }

        /// <summary>Folha grande de papel no alto da tela (resultado da extração, resumo da partida).</summary>
        private static void DrawPanel(string title, string text)
        {
            float w = 620f;
            float textH = InkUi.Wrap.CalcHeight(new GUIContent(text), w - 56f);
            float h = 76f + textH + 28f;
            var rect = new Rect(InkUi.W / 2f - w / 2f, InkUi.H * 0.16f, w, h);
            InkUi.Paper(rect, 1.4f);
            InkUi.Text(new Rect(rect.x + 28f, rect.y + 18f, w - 56f, 36f), title, InkUi.Title, InkUi.Ink);
            InkUi.Fill(new Rect(rect.x + 26f, rect.y + 60f, w - 52f, 2f), InkUi.Ink);
            InkUi.Text(new Rect(rect.x + 28f, rect.y + 74f, w - 56f, textH), text, InkUi.Wrap, InkUi.Ink);
        }
    }
}

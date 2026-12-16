using Game.Net;
using Game.Shared;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// HUD da partida no estilo Nanquim (mockup A): andar e Ganância no topo esquerdo, portal e kill feed no topo
    /// direito, tira do armazenamento embaixo à esquerda, aviso "F ..." perto de algo, barra de extração, mensagens
    /// curtas, folha de resultado ao extrair e resumo no fim da partida.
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
            PlayerHealth.AnyDied += OnAnyDied;
        }

        private void OnDisable()
        {
            PlayerRun.Notice -= OnNotice;
            RunState.SummaryReceived -= OnSummary;
            PlayerHealth.AnyDied -= OnAnyDied;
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
            DrawCorners(run);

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

        // ---------- Cantos do HUD (mockup A, Nanquim) ----------

        /// <summary>
        /// Ganância provisória: sobe com o valor que o jogador carrega (o sistema de verdade, com bônus de loot,
        /// ainda não existe). Por enquanto é só um termômetro de risco.
        /// </summary>
        private static readonly int[] GreedSteps = { 1, 150, 400, 800, 1500 };

        private void DrawCorners(PlayerRun run)
        {
            DrawFloorAndGreed(run);
            DrawPortalCard(run);
            DrawKillFeed();
            DrawStorageStrip(run);
        }

        /// <summary>Topo esquerdo: tira "Andar II · nome" e tira da Ganância com 5 crânios.</summary>
        private void DrawFloorAndGreed(PlayerRun run)
        {
            int floor = RunState.Instance != null ? RunState.Instance.Match : 1;
            FloorEvent ev = FloorEvents.For(DungeonNetwork.CurrentSeed);
            string title = $"Andar {Roman(floor)}";
            string sub = ev == FloorEvent.Nenhum ? "Catacumbas" : $"Catacumbas · {FloorEvents.Name(ev)}";
            float tw = InkUi.Width(title, InkUi.Title), sw = InkUi.Width(sub, InkUi.Italic);
            var strip = new Rect(28f, 24f, 14f + tw + 12f + sw + 18f, 44f);
            InkUi.Paper(strip);
            InkUi.Text(new Rect(strip.x + 14f, strip.y + 2f, tw + 4f, 40f), title, InkUi.Title, InkUi.Ink, TextAnchor.MiddleLeft);
            InkUi.Text(new Rect(strip.x + 14f + tw + 12f, strip.y + 6f, sw + 8f, 36f), sub, InkUi.Italic, InkUi.Ink, TextAnchor.MiddleLeft);

            int value = LootRules.Value(run.Counts(), Loot);
            int level = 0;
            foreach (int step in GreedSteps) if (value >= step) level++;
            string risk = value > 0 ? $"{value} de ouro em risco" : "nada em risco";
            float lw = InkUi.Width("Ganância", InkUi.CapsS), rw = InkUi.Width(risk, InkUi.ItalicS);
            var g = new Rect(28f, strip.yMax + 10f, 14f + lw + 10f + 5f * 28f + 8f + rw + 16f, 40f);
            InkUi.Paper(g);
            InkUi.Text(new Rect(g.x + 14f, g.y, lw + 4f, g.height), "Ganância", InkUi.CapsS, InkUi.Ink, TextAnchor.MiddleLeft);
            float sx = g.x + 14f + lw + 10f;
            for (int i = 0; i < 5; i++)
                Skull(new Rect(sx + i * 28f, g.y + 8f, 24f, 24f), i < level ? InkUi.Ink : new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.25f));
            InkUi.Text(new Rect(sx + 5f * 28f + 8f, g.y, rw + 8f, g.height), risk, InkUi.ItalicS, InkUi.Blood, TextAnchor.MiddleLeft);
        }

        /// <summary>Topo direito: cartão do portal de extração com o tempo até o andar fechar e a distância.</summary>
        private static void DrawPortalCard(PlayerRun run)
        {
            if (RunState.Instance == null || !RunFloor.HasPortal) return;
            float left = RunState.Instance.SecondsLeft;
            int meters = Mathf.RoundToInt((RunFloor.Flat(run.transform.position) - RunFloor.Portal).magnitude);
            string line = $"fecha em <b>{(int)left / 60}:{(int)left % 60:00}</b>  ·  {meters} m";
            const float w = 300f;
            var r = new Rect(InkUi.W - 28f - w, 24f, w, 62f);
            InkUi.Paper(r, 1f, left < 60f ? InkUi.Blood : InkUi.Ink);
            PortalMark(new Rect(r.x + 14f, r.y + 13f, 36f, 36f));
            InkUi.Text(new Rect(r.x + 60f, r.y + 6f, w - 74f, 24f), "Portal de extração", InkUi.CapsS, InkUi.Ink, TextAnchor.MiddleLeft);
            InkUi.Text(new Rect(r.x + 60f, r.y + 30f, w - 74f, 26f), line, InkUi.Italic, left < 60f ? InkUi.Blood : InkUi.Ink, TextAnchor.MiddleLeft);
        }

        private struct Kill { public string Text; public float At; }
        private readonly System.Collections.Generic.List<Kill> _kills = new();

        private void OnAnyDied(PlayerHealth victim, int attacker)
        {
            string v = victim == null ? "?" : victim.IsOwner ? "Você" : PlayerRun.Find(victim.OwnerId)?.PlayerName ?? "?";
            string text;
            if (attacker < 0) text = $"<b>{v}</b> <i>caiu na masmorra</i>";
            else
            {
                PlayerRun a = PlayerRun.Find(attacker);
                string an = a == null ? "?" : a.IsOwner ? "Você" : a.PlayerName;
                text = $"<b>{an}</b> <i>abateu</i> <b>{v}</b>";
            }
            _kills.Insert(0, new Kill { Text = text, At = Time.time });
            if (_kills.Count > 4) _kills.RemoveAt(_kills.Count - 1);
        }

        /// <summary>Kill feed embaixo dos avisos do canto direito (some depois de 8 s).</summary>
        private void DrawKillFeed()
        {
            float y = 196f;
            for (int i = 0; i < _kills.Count; i++)
            {
                float age = Time.time - _kills[i].At;
                if (age > 8f) continue;
                float a = Mathf.Clamp01((8f - age) / 1.5f);
                InkUi.Text(new Rect(InkUi.W - 28f - 420f, y, 420f, 24f), _kills[i].Text, InkUi.BodyS,
                    new Color(InkUi.Bone.r, InkUi.Bone.g, InkUi.Bone.b, a), TextAnchor.MiddleRight, true);
                y += 24f;
            }
        }

        /// <summary>Embaixo à esquerda: tira compacta (armazenamento, bolso mágico, ouro) e a dica do Tab.</summary>
        private static void DrawStorageStrip(PlayerRun run)
        {
            PlayerEquipment eq = PlayerEquipment.Local;
            if (eq == null) return;
            // Como no mockup: ícone + número, sem palavras (mochila = armazenamento, bolso mágico, ouro).
            (string icon, string text)[] parts =
            {
                ("mochila", $"{eq.BackpackUsedCells} / {eq.BackpackCapacity}"),
                ("bolso_magico", $"{eq.Pocket.Count} / {eq.PocketSlots}"),
                ("ouro", $"{run.Count(ItemId.Gold)}"),
            };
            float w = 16f;
            foreach (var p in parts) w += 30f + InkUi.Width(p.text, InkUi.Body) + 18f;
            var r = new Rect(28f, InkUi.H - 26f - 22f - 42f, w, 42f);
            InkUi.Paper(r);
            float x = r.x + 14f;
            foreach (var p in parts)
            {
                if (!InkUi.DrawIcon(new Rect(x, r.y + 8f, 26f, 26f), p.icon))
                    InkUi.Text(new Rect(x, r.y, 26f, r.height), p.icon.Substring(0, 1).ToUpper(), InkUi.CapsS, InkUi.Ink, TextAnchor.MiddleCenter);
                x += 30f;
                float tw = InkUi.Width(p.text, InkUi.Body);
                InkUi.Text(new Rect(x, r.y, tw + 4f, r.height), p.text, InkUi.Body, InkUi.Ink, TextAnchor.MiddleLeft);
                x += tw + 18f;
            }
            InkUi.Text(new Rect(r.x + 2f, r.yMax + 4f, 300f, 20f), "Tab · inventário     Esc · menu", InkUi.ItalicS, InkUi.Bone, null, true);
        }

        /// <summary>Crânio de tinta (provisório até os ícones em nanquim): cabeça, maxilar e dois olhos vazados.</summary>
        private static void Skull(Rect r, Color c)
        {
            if (InkUi.DrawIcon(r, "cranio", c.a)) return;
            float w = r.width, h = r.height;
            InkUi.Fill(new Rect(r.x + w * 0.12f, r.y, w * 0.76f, h * 0.62f), c);
            InkUi.Fill(new Rect(r.x, r.y + h * 0.14f, w, h * 0.38f), c);
            InkUi.Fill(new Rect(r.x + w * 0.24f, r.y + h * 0.6f, w * 0.52f, h * 0.32f), c);
            var hole = new Color(InkUi.PaperTint.r, InkUi.PaperTint.g, InkUi.PaperTint.b, Mathf.Max(c.a, 0.6f));
            InkUi.Fill(new Rect(r.x + w * 0.2f, r.y + h * 0.26f, w * 0.22f, h * 0.2f), hole);
            InkUi.Fill(new Rect(r.x + w * 0.58f, r.y + h * 0.26f, w * 0.22f, h * 0.2f), hole);
            InkUi.Fill(new Rect(r.x + w * 0.46f, r.y + h * 0.5f, w * 0.08f, h * 0.1f), hole);
            for (int i = 0; i < 3; i++) InkUi.Fill(new Rect(r.x + w * (0.34f + i * 0.13f), r.y + h * 0.7f, w * 0.04f, h * 0.22f), hole);
        }

        /// <summary>Arco de portal em tinta (provisório): dois pilares, verga e o vão hachurado.</summary>
        private static void PortalMark(Rect r)
        {
            if (InkUi.DrawIcon(r, "portal")) return;
            float w = r.width, h = r.height;
            InkUi.Hatch(new Rect(r.x + w * 0.22f, r.y + h * 0.22f, w * 0.56f, h * 0.78f), new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.6f));
            InkUi.Fill(new Rect(r.x + w * 0.08f, r.y + h * 0.12f, w * 0.14f, h * 0.88f), InkUi.Ink);
            InkUi.Fill(new Rect(r.x + w * 0.78f, r.y + h * 0.12f, w * 0.14f, h * 0.88f), InkUi.Ink);
            InkUi.Fill(new Rect(r.x, r.y, w, h * 0.16f), InkUi.Ink);
        }

        private static string Roman(int n)
        {
            if (n <= 0 || n > 39) return n.ToString();
            string[] tens = { "", "X", "XX", "XXX" };
            string[] ones = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX" };
            return tens[n / 10] + ones[n % 10];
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

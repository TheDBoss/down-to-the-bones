using Game.Net;
using Game.Shared;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// HUD da partida (provisório, IMGUI): mochila no canto com valor total, aviso "F: ..." quando perto de algo,
    /// barra de extração, mensagens curtas, tela de resultado ao extrair e resumo no fim da partida.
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
        private GUIStyle _center;
        private GUIStyle _big;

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

        private void Styles()
        {
            if (_center != null) return;
            _center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, richText = true };
            _big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 20, richText = true, wordWrap = true };
        }

        private void OnGUI()
        {
            PlayerRun run = PlayerRun.Local;
            if (run == null) return;
            Styles();

            DrawBag(run);

            bool summary = _summary != null && Time.time < _summaryUntil &&
                           RunState.Instance != null && RunState.Instance.Phase == MatchPhase.Summary &&
                           RunState.Instance.Match == _summaryMatch;
            if (summary)
            {
                DrawPanel(_summary + $"\n({Mathf.CeilToInt(_summaryUntil - Time.time)} s)");
                return;
            }

            if (run.IsExtracted)
            {
                DrawPanel($"<b>Você extraiu!</b>\n{LootRules.Describe(run.Counts())}\nValor: {run.ExtractedValue} de ouro\n\n" +
                          "Assistindo o outro jogador até a partida acabar.");
                return;
            }

            if (!run.Health.IsDead && PlayerRun.FindTarget(run.transform.position, run.HasKey, Match.InteractRange, out InteractTarget target, run.HasSigil))
            {
                Color previous = GUI.color;
                GUI.color = target.Blocked ? new Color(1f, 0.6f, 0.5f) : Color.white;
                GUI.Label(new Rect(Screen.width / 2f - 200f, Screen.height * 0.62f, 400f, 30f), target.Label, _center);
                GUI.color = previous;
            }

            if (run.ExtractProgress > 0f)
            {
                float w = 320f, x = Screen.width / 2f - w / 2f, y = Screen.height * 0.7f;
                GUI.Label(new Rect(x, y - 26f, w, 24f), "Extraindo... fique no portal", _center);
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(x - 2f, y - 2f, w + 4f, 18f), Texture2D.whiteTexture);
                GUI.color = new Color(0.3f, 0.85f, 1f);
                GUI.DrawTexture(new Rect(x, y, w * run.ExtractProgress, 14f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            if (_notice != null && Time.time < _noticeUntil)
                GUI.Label(new Rect(Screen.width / 2f - 250f, Screen.height * 0.2f, 500f, 30f), _notice, _center);
        }

        /// <summary>Mochila no canto inferior direito: itens, quantidades e valor total em ouro.</summary>
        private void DrawBag(PlayerRun run)
        {
            const float w = 200f;
            int[] counts = run.Counts();
            int lines = 0;
            foreach (int c in counts) if (c > 0) lines++;
            float h = 46f + Mathf.Max(1, lines) * 18f;
            float x = Screen.width - w - 12f, y = Screen.height - h - 12f;
            GUI.Box(new Rect(x - 6f, y - 6f, w + 12f, h + 6f), GUIContent.none);
            GUI.Label(new Rect(x, y, w, 20f), "<b>Mochila</b>", new GUIStyle(GUI.skin.label) { richText = true });
            float ly = y + 20f;
            if (lines == 0)
            {
                GUI.Label(new Rect(x, ly, w, 18f), "vazia");
                ly += 18f;
            }
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] <= 0) continue;
                var item = (ItemId)i;
                int value = counts[i] * Loot.Value(item);
                string right = item == ItemId.Key ? "abre o Tesouro" : item == ItemId.Sigil ? "invoca as Falsas Hidras no altar" : $"{value} de ouro";
                GUI.Label(new Rect(x, ly, w, 18f), $"{LootSettings.Name(item)} x{counts[i]}  ({right})");
                ly += 18f;
            }
            GUI.Label(new Rect(x, ly + 4f, w, 20f), $"Valor total: {LootRules.Value(counts, Loot)} de ouro");
        }

        private void DrawPanel(string text)
        {
            float w = 560f, h = 220f;
            var rect = new Rect(Screen.width / 2f - w / 2f, Screen.height * 0.18f, w, h);
            GUI.Box(rect, GUIContent.none);
            GUI.Box(rect, GUIContent.none);
            GUI.Label(new Rect(rect.x + 16f, rect.y + 14f, w - 32f, h - 20f), text, _big);
        }
    }
}

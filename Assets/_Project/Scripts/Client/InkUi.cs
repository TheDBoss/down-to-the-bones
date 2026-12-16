using System.Collections.Generic;
using Game.Shared;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// Kit visual da interface "Nanquim" (direção A, aprovada em 16/12): tiras de papel sépia, moldura de tinta,
    /// hachura e letra IM Fell. Tudo em IMGUI, desenhado numa tela virtual de 1080 de altura (escala pelo tamanho
    /// da janela). Texturas geradas uma vez em código (papel 256 px, hachura 8 px, moldura 16 px): sem arquivos
    /// de imagem. Fontes em Resources/UI/Fonts (OFL, ver Docs/licencas-assets.md).
    /// </summary>
    public static class InkUi
    {
        public const float RefHeight = 1080f;

        public static readonly Color Ink = new(0.118f, 0.102f, 0.086f);
        public static readonly Color PaperTint = new(0.80f, 0.75f, 0.62f);
        public static readonly Color Blood = new(0.478f, 0.118f, 0.102f);
        public static readonly Color DeepBlood = new(0.37f, 0.09f, 0.07f);
        public static readonly Color Bone = new(0.90f, 0.855f, 0.75f);
        public static readonly Color Shadow = new(0f, 0f, 0f, 0.55f);

        /// <summary>Escala da tela virtual (altura 1080) para pixels reais.</summary>
        public static float Scale { get; private set; } = 1f;
        /// <summary>Largura e altura da tela virtual.</summary>
        public static float W { get; private set; } = 1920f;
        public static float H => RefHeight;

        public static GUIStyle Title, CapsM, CapsS, CapsXS, Body, BodyS, Italic, ItalicS, Number, Center, CenterItalic, Small, Wrap, Field;

        private static Texture2D _paper, _hatch, _frame, _thinFrame;
        private static GUIStyle _frameStyle, _thinFrameStyle;
        private static Font _regular, _italic, _caps;
        private static bool _ready;
        private static readonly Stack<Matrix4x4> Matrices = new();

        /// <summary>Começa o desenho na tela virtual. Sempre feche com <see cref="End"/>.</summary>
        public static void Begin()
        {
            Init();
            Scale = Mathf.Max(0.5f, Screen.height / RefHeight);
            W = Screen.width / Scale;
            Matrices.Push(GUI.matrix);
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
        }

        public static void End()
        {
            GUI.matrix = Matrices.Count > 0 ? Matrices.Pop() : Matrix4x4.identity;
            GUI.color = Color.white;
            GUI.contentColor = Color.white;
        }

        /// <summary>Ponto de tela (WorldToScreenPoint) para a tela virtual.</summary>
        public static Vector2 FromScreen(Vector3 screen) => new(screen.x / Scale, (Screen.height - screen.y) / Scale);

        public static bool Repaint => Event.current.type == EventType.Repaint;

        // ---------- Ícones em nanquim ----------
        // PNG de 128 px guardados como .bytes em Resources/UI/Icons (fora do Git LFS, que a nuvem não alcança).
        // O nome do arquivo é o Id do item no catálogo (ou "cranio", "portal" para o HUD).

        private static readonly Dictionary<string, Texture2D> Icons = new();

        public static Texture2D Icon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (Icons.TryGetValue(id, out Texture2D t)) return t;
            var bytes = Resources.Load<TextAsset>("UI/Icons/" + id);
            if (bytes != null)
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "icone_" + id, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                if (!t.LoadImage(bytes.bytes)) t = null;
            }
            Icons[id] = t;
            return t;
        }

        /// <summary>Desenha o ícone centrado e quadrado dentro de <paramref name="r"/>. False se não houver ícone.</summary>
        public static bool DrawIcon(Rect r, string id, float alpha = 1f)
        {
            Texture2D t = Icon(id);
            if (t == null) return false;
            if (!Repaint) return true;
            float size = Mathf.Min(r.width, r.height);
            var sq = new Rect(r.center.x - size / 2f, r.center.y - size / 2f, size, size);
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(sq, t, ScaleMode.ScaleToFit, true);
            GUI.color = prev;
            return true;
        }

        /// <summary>Ícone de um recurso (ouro, osso...).</summary>
        public static string ResourceIcon(ItemId id) => id switch
        {
            ItemId.Gold => "ouro",
            ItemId.Bone => "osso",
            ItemId.Iron => "ferro",
            ItemId.Crystal => "cristal",
            ItemId.Key => "chave",
            _ => "olho_hidra",
        };

        // ---------- Peças ----------

        /// <summary>Tira de papel com moldura de tinta e sombra dura (como papel colado sobre a cena).</summary>
        public static void Paper(Rect r, float shadow = 1f, Color? frame = null, float frameWidth = 2f)
        {
            if (!Repaint) return;
            if (shadow > 0f) Fill(new Rect(r.x + 3f * shadow, r.y + 4f * shadow, r.width, r.height), Shadow);
            Color prev = GUI.color;
            GUI.color = PaperTint * 1.18f;
            GUI.DrawTextureWithTexCoords(r, _paper, new Rect(r.x / 256f, r.y / 256f, r.width / 256f, r.height / 256f));
            GUI.color = prev;
            Frame(r, frame ?? Ink, frameWidth);
        }

        /// <summary>Moldura de tinta (cor da raridade ou tinta preta).</summary>
        public static void Frame(Rect r, Color c, float width = 2f)
        {
            if (!Repaint) return;
            Color prev = GUI.color;
            GUI.color = c;
            if (width >= 2.5f)
            {
                _frameStyle.Draw(r, false, false, false, false);
                _frameStyle.Draw(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f), false, false, false, false);
            }
            else if (width >= 1.5f) _frameStyle.Draw(r, false, false, false, false);
            else _thinFrameStyle.Draw(r, false, false, false, false);
            GUI.color = prev;
        }

        /// <summary>Hachura de nanquim (recarga, espaço bloqueado, parte que falta da vida).</summary>
        public static void Hatch(Rect r, Color c)
        {
            if (!Repaint || r.width <= 0f || r.height <= 0f) return;
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTextureWithTexCoords(r, _hatch, new Rect(r.x / 8f, -r.y / 8f, r.width / 8f, r.height / 8f));
            GUI.color = prev;
        }

        public static void Fill(Rect r, Color c)
        {
            if (!Repaint) return;
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        /// <summary>Etiqueta de tecla: retângulo de tinta com letra clara.</summary>
        public static float Key(float x, float y, string key)
        {
            float w = Mathf.Max(22f, CapsXS.CalcSize(new GUIContent(key)).x + 10f);
            Fill(new Rect(x, y, w, 22f), Ink);
            Text(new Rect(x, y, w, 22f), key, CapsXS, Bone, TextAnchor.MiddleCenter);
            return w;
        }

        /// <summary>Barra de papel: preenchimento sangue com hachura por cima, resto em hachura clara.</summary>
        public static void Bar(Rect r, float fill, Color color, float ghost = 0f)
        {
            Paper(r, 1f);
            var inner = new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height - 8f);
            fill = Mathf.Clamp01(fill);
            if (ghost > fill) Fill(new Rect(inner.x, inner.y, inner.width * Mathf.Clamp01(ghost), inner.height), new Color(color.r, color.g, color.b, 0.35f));
            Fill(new Rect(inner.x, inner.y, inner.width * fill, inner.height), color);
            Hatch(new Rect(inner.x, inner.y, inner.width * fill, inner.height), new Color(Ink.r, Ink.g, Ink.b, 0.35f));
            Hatch(new Rect(inner.x + inner.width * fill, inner.y, inner.width * (1f - fill), inner.height), new Color(Ink.r, Ink.g, Ink.b, 0.18f));
        }

        /// <summary>Texto com cor; <paramref name="outline"/> desenha sombra escura (para texto sobre a cena).</summary>
        public static void Text(Rect r, string text, GUIStyle style, Color color, TextAnchor? anchor = null, bool outline = false)
        {
            TextAnchor old = style.alignment;
            if (anchor.HasValue) style.alignment = anchor.Value;
            Color prev = GUI.contentColor;
            if (outline)
            {
                GUI.contentColor = new Color(0f, 0f, 0f, 0.85f * color.a);
                GUI.Label(new Rect(r.x + 1f, r.y + 1.5f, r.width, r.height), text, style);
                GUI.Label(new Rect(r.x - 1f, r.y + 0.5f, r.width, r.height), text, style);
            }
            GUI.contentColor = color;
            GUI.Label(r, text, style);
            GUI.contentColor = prev;
            style.alignment = old;
        }

        public static float Width(string text, GUIStyle style) => style.CalcSize(new GUIContent(text)).x;

        /// <summary>Botão de papel com moldura de tinta. Devolve true no clique.</summary>
        public static bool PaperButton(Rect r, string text, bool primary = false)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            if (primary)
            {
                Fill(new Rect(r.x + 3f, r.y + 4f, r.width, r.height), Shadow);
                Fill(r, hover ? Blood : DeepBlood);
                Frame(r, Ink);
                Text(r, text, CapsM, Bone, TextAnchor.MiddleCenter);
            }
            else
            {
                Paper(r, hover ? 0.5f : 1f);
                if (hover) Hatch(r, new Color(Ink.r, Ink.g, Ink.b, 0.12f));
                Text(r, text, CapsM, Ink, TextAnchor.MiddleCenter);
            }
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>Cor da raridade em tinta escura, para molduras sobre o papel.</summary>
        public static Color RarityInk(Rarity r) => r switch
        {
            Rarity.Comum => new Color(0.42f, 0.40f, 0.38f),
            Rarity.Incomum => new Color(0.31f, 0.48f, 0.24f),
            Rarity.Raro => new Color(0.18f, 0.35f, 0.53f),
            Rarity.Epico => new Color(0.43f, 0.29f, 0.55f),
            Rarity.Lendario => new Color(0.60f, 0.44f, 0.13f),
            _ => Blood,
        };

        /// <summary>Cor da raridade clara, para texto sobre a cena escura.</summary>
        public static Color RarityLight(Rarity r) => r switch
        {
            Rarity.Comum => new Color(0.66f, 0.64f, 0.61f),
            Rarity.Incomum => new Color(0.50f, 0.68f, 0.41f),
            Rarity.Raro => new Color(0.44f, 0.60f, 0.82f),
            Rarity.Epico => new Color(0.71f, 0.54f, 0.84f),
            Rarity.Lendario => new Color(0.84f, 0.66f, 0.31f),
            _ => new Color(0.79f, 0.28f, 0.24f),
        };

        // ---------- Montagem ----------

        private static void Init()
        {
            if (_ready && _paper != null) return;
            _ready = true;
            _regular = Resources.Load<Font>("UI/Fonts/IMFeENrm28P");
            _italic = Resources.Load<Font>("UI/Fonts/IMFeENit28P");
            _caps = Resources.Load<Font>("UI/Fonts/IMFeENsc28P");
            if (_regular == null) Debug.LogWarning("[InkUi] Fonte IM Fell não achada em Resources/UI/Fonts; usando a padrão.");

            _paper = MakePaper();
            _hatch = MakeHatch();
            _frame = MakeFrame(16, 2);
            _thinFrame = MakeFrame(8, 1);
            _frameStyle = new GUIStyle { normal = { background = _frame }, border = new RectOffset(4, 4, 4, 4) };
            _thinFrameStyle = new GUIStyle { normal = { background = _thinFrame }, border = new RectOffset(2, 2, 2, 2) };

            Title = Make(_caps, 30, TextAnchor.MiddleLeft);
            CapsM = Make(_caps, 19, TextAnchor.MiddleLeft);
            CapsS = Make(_caps, 15, TextAnchor.MiddleLeft);
            CapsXS = Make(_caps, 13, TextAnchor.MiddleCenter);
            Body = Make(_regular, 20, TextAnchor.MiddleLeft);
            BodyS = Make(_regular, 16, TextAnchor.MiddleLeft);
            Italic = Make(_italic, 19, TextAnchor.MiddleLeft);
            ItalicS = Make(_italic, 15, TextAnchor.MiddleLeft);
            Number = Make(_regular, 22, TextAnchor.MiddleCenter);
            Number.fontStyle = FontStyle.Bold;
            Center = Make(_regular, 20, TextAnchor.MiddleCenter);
            CenterItalic = Make(_italic, 18, TextAnchor.MiddleCenter);
            Small = Make(_regular, 14, TextAnchor.MiddleCenter);
            Small.wordWrap = true;
            Small.clipping = TextClipping.Clip;
            Wrap = Make(_regular, 17, TextAnchor.UpperLeft);
            Wrap.wordWrap = true;
            Field = new GUIStyle(GUI.skin.textField) { font = _regular, fontSize = 19, padding = new RectOffset(8, 8, 4, 4) };
            Field.normal.textColor = Field.focused.textColor = Field.hover.textColor = Ink;
            Field.normal.background = Field.focused.background = Field.hover.background = null;
        }

        private static GUIStyle Make(Font font, int size, TextAnchor anchor)
        {
            var s = new GUIStyle(GUI.skin.label) { font = font, fontSize = size, alignment = anchor, wordWrap = false, richText = true, clipping = TextClipping.Overflow, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
            s.normal.textColor = Color.white;
            return s;
        }

        /// <summary>Papel: grão fino + fibras e manchas suaves. Ladrilhável (ruído em grade que fecha nas bordas).</summary>
        private static Texture2D MakePaper()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "InkUi_Paper" };
            var px = new Color32[n * n];
            var rng = new System.Random(7);
            var coarse = new float[17 * 17];
            for (int i = 0; i < coarse.Length; i++) coarse[i] = (float)rng.NextDouble();
            for (int y = 0; y < 17; y++) coarse[y * 17 + 16] = coarse[y * 17];
            for (int x = 0; x < 17; x++) coarse[16 * 17 + x] = coarse[x];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float gx = x / 16f, gy = y / 16f;
                int ix = (int)gx, iy = (int)gy;
                float fx = gx - ix, fy = gy - iy;
                fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
                float a = Mathf.Lerp(coarse[iy * 17 + ix], coarse[iy * 17 + ix + 1], fx);
                float b = Mathf.Lerp(coarse[(iy + 1) * 17 + ix], coarse[(iy + 1) * 17 + ix + 1], fx);
                float blot = Mathf.Lerp(a, b, fy);
                float grain = (float)rng.NextDouble();
                float v = 0.86f + (blot - 0.5f) * 0.07f + (grain - 0.5f) * 0.06f;
                if (rng.NextDouble() < 0.004) v -= 0.10f; // fibra/sujeira
                byte c = (byte)(Mathf.Clamp01(v) * 255f);
                px[y * n + x] = new Color32(c, c, c, 255);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Hachura diagonal de 8 px (linha de ~1,2 px), branca com alfa: a cor vem do GUI.color.</summary>
        private static Texture2D MakeHatch()
        {
            const int n = 8;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "InkUi_Hatch" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int d = (x + y) % n;
                float a = d == 0 ? 1f : d == 1 || d == n - 1 ? 0.35f : 0f;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Moldura 9-slice branca: borda com leve variação de alfa (traço de pena), miolo vazio.</summary>
        private static Texture2D MakeFrame(int n, int width)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "InkUi_Frame" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(n - 1 - x, n - 1 - y));
                float a = edge < width ? 0.92f + 0.08f * ((x * 7 + y * 13) % 5) / 4f : 0f;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}

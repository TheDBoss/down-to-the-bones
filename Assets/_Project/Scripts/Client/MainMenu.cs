using FishNet;
using FishNet.Managing;
using FishNet.Transporting;
using Game.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Client
{
    /// <summary>
    /// Menu principal no estilo Nanquim (IMGUI): nome, Hospedar, Entrar por IP, volume e resolução.
    /// Some quando a conexão começa; Esc no jogo abre as opções e o botão de sair da partida.
    /// Com -server ou -client na linha de comando, o menu não aparece (testes e servidor dedicado continuam iguais).
    /// Também desenha os nomes acima das cabeças.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        private string _name;
        private string _address;
        private string _port;
        private string _status;
        private bool _inGameMenu;
        /// <summary>Força o menu de pausa aberto (capturas automáticas, UiShots).</summary>
        public static bool PreviewMenu;
        private bool _wasPreview;
        private int _resolution;
        private Resolution[] _resolutions;

        private static bool Connected
        {
            get
            {
                NetworkManager nm = InstanceFinder.NetworkManager;
                return nm != null && (nm.ClientManager.Started || nm.ServerManager.Started);
            }
        }

        private void Awake()
        {
            _name = PlayerPrefs.GetString("menu_name", "");
            _address = PlayerPrefs.GetString("menu_address", "127.0.0.1");
            _port = PlayerPrefs.GetInt("menu_port", 7770).ToString();
            AudioListener.volume = PlayerPrefs.GetFloat("menu_volume", 0.8f);
            _resolutions = Screen.resolutions;
            _resolution = System.Array.FindIndex(_resolutions, r => r.width == Screen.width && r.height == Screen.height);
            if (_resolution < 0) _resolution = _resolutions.Length - 1;
            if (string.IsNullOrEmpty(PlayerRun.ChosenName) && !string.IsNullOrWhiteSpace(_name)) PlayerRun.ChosenName = _name;
        }

        private void Start()
        {
            HideFishNetHud();
            NetworkManager nm = InstanceFinder.NetworkManager;
            if (nm != null) nm.ClientManager.OnClientConnectionState += OnClientState;
        }

        /// <summary>
        /// O menu substitui os botões de teste do FishNet. Há duas cópias do NetworkHudCanvas: uma solta na cena e
        /// outra dentro do prefab NetworkManager do demo (filha, por isso GameObject.Find só achava a primeira e o
        /// logo continuava por baixo da tira do Andar). Desliga toda cópia pelo filho "ServerButton".
        /// </summary>
        private static void HideFishNetHud()
        {
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (t == null || t.name != "ServerButton" || t.parent == null) continue;
                t.parent.gameObject.SetActive(false);
            }
        }

        private float _hudCheckUntil = 30f;

        private void LateUpdate()
        {
            // O NetworkManager pode surgir depois do Start; confere de vez em quando nos primeiros segundos.
            if (Time.realtimeSinceStartup < _hudCheckUntil && Time.frameCount % 30 == 0) HideFishNetHud();
        }

        private void OnDestroy()
        {
            NetworkManager nm = InstanceFinder.NetworkManager;
            if (nm != null) nm.ClientManager.OnClientConnectionState -= OnClientState;
        }

        private void OnClientState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Stopped && !NetworkBootstrap.CommandLineStarts)
                _status = "Desconectado.";
            if (args.ConnectionState == LocalConnectionState.Started) _status = null;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && Connected && !InventoryScreen.IsOpen) _inGameMenu = !_inGameMenu;
            if (!Connected) _inGameMenu = false;
            if (PreviewMenu != _wasPreview) { _inGameMenu = PreviewMenu && Connected; _wasPreview = PreviewMenu; }
        }

        private void OnGUI()
        {
            GUI.depth = -10; // menu acima dos números de dano e barras do mundo (depth menor = na frente)
            InkUi.Begin();
            DrawNamePlates();
            if ((NetworkBootstrap.CommandLineStarts && !_inGameMenu) || (Connected && !_inGameMenu))
            {
                InkUi.End();
                return;
            }

            const float w = 440f;
            float h = Connected ? 400f : 560f;
            var area = new Rect((InkUi.W - w) / 2f, (InkUi.H - h) / 2f, w, h);
            InkUi.Fill(new Rect(0f, 0f, InkUi.W, InkUi.H), new Color(0f, 0f, 0f, Connected ? 0.45f : 0.6f));
            InkUi.Paper(area, 1.5f, InkUi.Ink, 3f);

            float x = area.x + 30f, y = area.y + 22f, cw = w - 60f;
            InkUi.Text(new Rect(x, y, cw, 44f), "Down to the Bones", InkUi.Title, InkUi.Ink, TextAnchor.MiddleCenter);
            y += 46f;
            InkUi.Fill(new Rect(x, y, cw, 2f), InkUi.Ink);
            InkUi.Text(new Rect(x, y + 4f, cw, 22f), Connected ? "pausa" : "masmorra de extração", InkUi.ItalicS, InkUi.Ink, TextAnchor.MiddleCenter);
            y += 34f;

            if (!Connected)
            {
                InkUi.Text(new Rect(x, y, cw, 22f), "Seu nome", InkUi.CapsS, InkUi.Ink);
                y += 24f;
                _name = InkField(new Rect(x, y, cw, 34f), _name ?? "", Game.Shared.NameRules.MaxLength);
                y += 44f;
                InkUi.Text(new Rect(x, y, 60f, 34f), "Porta", InkUi.CapsS, InkUi.Ink);
                _port = InkField(new Rect(x + 64f, y, 90f, 34f), _port, 5);
                y += 44f;
                if (InkUi.PaperButton(new Rect(x, y, cw, 42f), "Hospedar e jogar", true)) Host();
                y += 54f;
                InkUi.Text(new Rect(x, y, 60f, 34f), "IP", InkUi.CapsS, InkUi.Ink);
                _address = InkField(new Rect(x + 64f, y, cw - 64f, 34f), _address, 64);
                y += 44f;
                if (InkUi.PaperButton(new Rect(x, y, cw, 42f), "Entrar pelo IP")) Join();
                y += 54f;
            }

            y = Options(x, y, cw);

            if (Connected)
            {
                y += 6f;
                if (InkUi.PaperButton(new Rect(x, y, cw, 42f), "Voltar ao jogo", true)) _inGameMenu = false;
                y += 52f;
                if (InkUi.PaperButton(new Rect(x, y, cw, 42f), "Sair da partida")) { NetworkBootstrap.Stop(); _inGameMenu = false; }
                y += 52f;
            }
            else
            {
                if (InkUi.PaperButton(new Rect(x, y, cw, 38f), "Fechar o jogo")) Application.Quit();
                y += 48f;
            }

            if (!string.IsNullOrEmpty(_status)) InkUi.Text(new Rect(x, y, cw, 24f), _status, InkUi.ItalicS, InkUi.Blood, TextAnchor.MiddleCenter);
            InkUi.End();
        }

        private static string InkField(Rect r, string value, int max)
        {
            InkUi.Fill(r, new Color(1f, 0.98f, 0.92f, 0.35f));
            InkUi.Frame(r, InkUi.Ink, 1f);
            InkUi.Fill(new Rect(r.x, r.yMax - 2f, r.width, 2f), InkUi.Ink);
            return GUI.TextField(r, value, max, InkUi.Field);
        }

        private float Options(float x, float y, float cw)
        {
            InkUi.Text(new Rect(x, y, 90f, 26f), "Volume", InkUi.CapsS, InkUi.Ink);
            var track = new Rect(x + 96f, y + 9f, cw - 150f, 8f);
            InkUi.Fill(track, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, 0.25f));
            InkUi.Fill(new Rect(track.x, track.y, track.width * AudioListener.volume, track.height), InkUi.Blood);
            InkUi.Fill(new Rect(track.x + track.width * AudioListener.volume - 4f, track.y - 7f, 8f, 22f), InkUi.Ink);
            float volume = GUI.HorizontalSlider(new Rect(track.x, y, track.width, 26f), AudioListener.volume, 0f, 1f, GUIStyle.none, SliderThumb);
            InkUi.Text(new Rect(x + cw - 48f, y, 48f, 26f), $"{volume * 100f:F0}%", InkUi.BodyS, InkUi.Ink, TextAnchor.MiddleRight);
            if (!Mathf.Approximately(volume, AudioListener.volume))
            {
                AudioListener.volume = volume;
                PlayerPrefs.SetFloat("menu_volume", volume);
            }
            y += 38f;

            if (_resolutions.Length > 0)
            {
                InkUi.Text(new Rect(x, y, 90f, 30f), "Resolução", InkUi.CapsS, InkUi.Ink);
                if (InkUi.PaperButton(new Rect(x + 96f, y, 30f, 30f), "‹")) _resolution = Mathf.Max(0, _resolution - 1);
                Resolution r = _resolutions[_resolution];
                InkUi.Text(new Rect(x + 128f, y, 110f, 30f), $"{r.width}×{r.height}", InkUi.BodyS, InkUi.Ink, TextAnchor.MiddleCenter);
                if (InkUi.PaperButton(new Rect(x + 240f, y, 30f, 30f), "›")) _resolution = Mathf.Min(_resolutions.Length - 1, _resolution + 1);
                if (InkUi.PaperButton(new Rect(x + 280f, y, cw - 280f, 30f), "Aplicar")) Screen.SetResolution(r.width, r.height, Screen.fullScreenMode);
                y += 42f;
            }
            if (InkUi.PaperButton(new Rect(x, y, cw, 32f), Screen.fullScreen ? "Tela cheia: sim" : "Tela cheia: não")) Screen.fullScreen = !Screen.fullScreen;
            return y + 44f;
        }

        private static GUIStyle _sliderThumb;
        private static GUIStyle SliderThumb => _sliderThumb ??= new GUIStyle { fixedWidth = 12f, fixedHeight = 26f };

        private ushort Port() => ushort.TryParse(_port, out ushort p) ? p : (ushort)7770;

        private void SaveChoices()
        {
            PlayerRun.ChosenName = Game.Shared.NameRules.Clean(_name);
            PlayerPrefs.SetString("menu_name", PlayerRun.ChosenName);
            PlayerPrefs.SetString("menu_address", _address);
            PlayerPrefs.SetInt("menu_port", Port());
            PlayerPrefs.Save();
        }

        private void Host()
        {
            SaveChoices();
            _status = NetworkBootstrap.StartHost(Port()) ? "Iniciando..." : "Não deu para abrir a porta (já em uso?).";
        }

        private void Join()
        {
            SaveChoices();
            _status = NetworkBootstrap.StartClient(_address.Trim(), Port()) ? $"Conectando em {_address}..." : "Endereço inválido.";
        }

        /// <summary>Nomes acima das cabeças, em versalete cor de osso com contorno escuro (o seu em tom quente).</summary>
        private static void DrawNamePlates()
        {
            Camera cam = Camera.main;
            if (cam == null || PlayerRun.All.Count == 0) return;
            foreach (PlayerRun run in PlayerRun.All)
            {
                if (run == null || run.IsOut) continue;
                Vector3 screen = cam.WorldToScreenPoint(run.transform.position + Vector3.up * 2.55f);
                if (screen.z <= 0f) continue;
                Vector2 p = InkUi.FromScreen(screen);
                var rect = new Rect(p.x - 90f, p.y - 12f, 180f, 24f);
                InkUi.Text(rect, run.PlayerName, InkUi.CapsS, run.IsOwner ? new Color(0.95f, 0.86f, 0.62f) : InkUi.Bone, TextAnchor.MiddleCenter, true);
            }
        }
    }
}

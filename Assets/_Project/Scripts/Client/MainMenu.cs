using FishNet;
using FishNet.Managing;
using FishNet.Transporting;
using Game.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Client
{
    /// <summary>
    /// Menu principal simples (IMGUI): nome, Hospedar, Entrar por IP, volume e resolução.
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
        private int _resolution;
        private Resolution[] _resolutions;
        private GUIStyle _title;
        private GUIStyle _plate;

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
            // O menu substitui os botões de teste do FishNet.
            GameObject fishHud = GameObject.Find("NetworkHudCanvas");
            if (fishHud != null) fishHud.SetActive(false);
            NetworkManager nm = InstanceFinder.NetworkManager;
            if (nm != null) nm.ClientManager.OnClientConnectionState += OnClientState;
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
        }

        private void OnGUI()
        {
            DrawNamePlates();
            if (NetworkBootstrap.CommandLineStarts && !_inGameMenu) return;
            if (Connected && !_inGameMenu)
            {
                GUI.Label(new Rect(Screen.width - 190, 28, 180, 22), "Esc: menu");
                return;
            }

            _title ??= new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            const float w = 380f;
            float h = Connected ? 260f : 420f;
            var area = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            if (!Connected) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.blackTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.6f), 0, 0);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 16, area.y + 12, area.width - 32, area.height - 24));
            GUILayout.Label("Down to the Bones", _title, GUILayout.Height(44));

            if (!Connected)
            {
                GUILayout.Label("Seu nome");
                _name = GUILayout.TextField(_name ?? "", Game.Shared.NameRules.MaxLength);
                GUILayout.Space(8);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Porta", GUILayout.Width(60));
                _port = GUILayout.TextField(_port, 5, GUILayout.Width(70));
                GUILayout.EndHorizontal();
                if (GUILayout.Button("Hospedar (servidor + jogar)", GUILayout.Height(34))) Host();
                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                GUILayout.Label("IP", GUILayout.Width(60));
                _address = GUILayout.TextField(_address, 64);
                GUILayout.EndHorizontal();
                if (GUILayout.Button("Entrar pelo IP", GUILayout.Height(34))) Join();
                GUILayout.Space(8);
            }

            Options();

            if (Connected)
            {
                GUILayout.Space(8);
                if (GUILayout.Button("Voltar ao jogo")) _inGameMenu = false;
                if (GUILayout.Button("Sair da partida")) { NetworkBootstrap.Stop(); _inGameMenu = false; }
            }
            else if (GUILayout.Button("Fechar o jogo")) Application.Quit();

            if (!string.IsNullOrEmpty(_status)) GUILayout.Label(_status);
            GUILayout.EndArea();
        }

        private void Options()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Volume", GUILayout.Width(80));
            float volume = GUILayout.HorizontalSlider(AudioListener.volume, 0f, 1f);
            GUILayout.Label($"{volume * 100f:F0}%", GUILayout.Width(40));
            GUILayout.EndHorizontal();
            if (!Mathf.Approximately(volume, AudioListener.volume))
            {
                AudioListener.volume = volume;
                PlayerPrefs.SetFloat("menu_volume", volume);
            }

            if (_resolutions.Length == 0) return;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Resolução", GUILayout.Width(80));
            if (GUILayout.Button("<", GUILayout.Width(26))) _resolution = Mathf.Max(0, _resolution - 1);
            Resolution r = _resolutions[_resolution];
            GUILayout.Label($"{r.width}x{r.height}", GUILayout.Width(90));
            if (GUILayout.Button(">", GUILayout.Width(26))) _resolution = Mathf.Min(_resolutions.Length - 1, _resolution + 1);
            if (GUILayout.Button("Aplicar")) Screen.SetResolution(r.width, r.height, Screen.fullScreenMode);
            GUILayout.EndHorizontal();
            bool full = GUILayout.Toggle(Screen.fullScreen, " Tela cheia");
            if (full != Screen.fullScreen) Screen.fullScreen = full;
        }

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

        private void DrawNamePlates()
        {
            Camera cam = Camera.main;
            if (cam == null || PlayerRun.All.Count == 0) return;
            _plate ??= new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            foreach (PlayerRun run in PlayerRun.All)
            {
                if (run == null || run.IsOut) continue;
                Vector3 screen = cam.WorldToScreenPoint(run.transform.position + Vector3.up * 2.55f);
                if (screen.z <= 0f) continue;
                var rect = new Rect(screen.x - 80f, Screen.height - screen.y - 11f, 160f, 22f);
                Color previous = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.75f);
                GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), run.PlayerName, _plate);
                GUI.color = run.IsOwner ? new Color(1f, 0.9f, 0.6f) : Color.white;
                GUI.Label(rect, run.PlayerName, _plate);
                GUI.color = previous;
            }
        }
    }
}

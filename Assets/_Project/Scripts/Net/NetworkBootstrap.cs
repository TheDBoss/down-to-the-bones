using System;
using FishNet;
using FishNet.Managing;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// Inicia servidor ou cliente pela linha de comando:
    ///   -server [-port 7770]                 servidor dedicado
    ///   -client [-address 127.0.0.1] [-port 7770]
    ///   -autoquit                            (teste) servidor fecha após 30 s sem clientes
    ///   -lag 150                             (teste) latência simulada de ida e volta, em ms
    ///   -name Luiz                           nome mostrado acima da cabeça
    /// Sem -server nem -client, o menu principal (Game.Client.MainMenu) chama <see cref="StartHost"/> ou <see cref="StartClient"/>.
    /// </summary>
    public class NetworkBootstrap : MonoBehaviour
    {
        [SerializeField] private string _defaultAddress = "127.0.0.1";
        [SerializeField] private ushort _defaultPort = 7770;

        private const float AutoQuitSeconds = 30f;
        private const float ClientTimeoutSeconds = 10f;
        private bool _autoQuit;
        private float _lastTimeWithClients;

        private void Start()
        {
            // -mute: sem som (opcional; os scripts de teste não usam por padrão).
            string[] cmd = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(cmd, "-mute") >= 0)
            {
                AudioListener.volume = 0f;
                AudioListener.pause = true;
            }
            NetworkManager nm = InstanceFinder.NetworkManager;
            if (nm == null)
            {
                Debug.LogError("[Bootstrap] Nenhum NetworkManager na cena.");
                return;
            }

            string[] args = Environment.GetCommandLineArgs();
            if (GetArg(args, "-name") is { } name) PlayerRun.ChosenName = name;
            ushort port = ushort.TryParse(GetArg(args, "-port"), out ushort p) ? p : _defaultPort;
            string address = GetArg(args, "-address") ?? _defaultAddress;

            if (int.TryParse(GetArg(args, "-lag"), out int lagMs) && lagMs > 0)
                EnableLatencySimulator(nm, lagMs);

            if (HasArg(args, "-server") && !nm.ServerManager.Started)
            {
                Application.targetFrameRate = 60;
                _autoQuit = HasArg(args, "-autoquit");
                // No teste local, um cliente fechado à força (sem avisar) cai em 10 s, e não no padrão do transporte.
                if (_autoQuit) nm.TransportManager.Transport.SetTimeout(ClientTimeoutSeconds, true);
                nm.ServerManager.StartConnection(port);
                Debug.Log($"[Bootstrap] Servidor na porta {port}");
                _lastTimeWithClients = Time.unscaledTime;
            }

            if (HasArg(args, "-client"))
            {
                nm.ClientManager.StartConnection(address, port);
                Debug.Log($"[Bootstrap] Cliente conectando em {address}:{port}");
            }
        }

        /// <summary>
        /// Com -autoquit (usado pelo run-local.bat), o servidor de teste fecha sozinho depois de
        /// ficar 30 s sem nenhum cliente, para não ficar escondido segurando a porta.
        /// Um servidor dedicado de verdade não recebe essa flag.
        /// </summary>
        private static readonly bool LogMemory = HasArg(Environment.GetCommandLineArgs(), "-logpos") ||
                                                 HasArg(Environment.GetCommandLineArgs(), "-botmove");
        private float _nextMemoryLog = 10f;

        /// <summary>Teste longo: memória e quantidade de objetos a cada 30 s, para ver vazamento.</summary>
        private void LogMemoryUsage()
        {
            if (!LogMemory || Time.unscaledTime < _nextMemoryLog) return;
            _nextMemoryLog = Time.unscaledTime + 30f;
            long managed = GC.GetTotalMemory(false) / 1024;
            long unity = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1024;
            int objects = FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length;
            Debug.Log($"[Mem] t={Time.unscaledTime:F0} gerenciada_kb={managed} unity_kb={unity} objetos={objects} " +
                      $"monstros={Monster.All.Count} itens={LootDrop.All.Count} jogadores={PlayerHealth.All.Count}");
        }

        private void Update()
        {
            LogMemoryUsage();
            if (!_autoQuit) return;
            NetworkManager nm = InstanceFinder.NetworkManager;
            if (nm != null && nm.ServerManager.Started && nm.ServerManager.Clients.Count > 0)
            {
                _lastTimeWithClients = Time.unscaledTime;
                return;
            }
            if (Time.unscaledTime - _lastTimeWithClients < AutoQuitSeconds) return;

            Debug.Log($"[Bootstrap] Sem clientes há {AutoQuitSeconds:F0} s; encerrando o servidor de teste.");
            _autoQuit = false;
            Application.Quit();
        }

        /// <summary>
        /// Liga o simulador de latência do FishNet. Só é usado para teste, com -lag.
        /// O atraso vale para o que este processo envia; por isso passe -lag ao servidor e aos clientes:
        /// cada um atrasa metade, e o ida e volta fica com o valor pedido.
        /// </summary>
        private static void EnableLatencySimulator(NetworkManager nm, int roundTripMs)
        {
            var sim = nm.TransportManager.LatencySimulator;
            sim.SetLatency(roundTripMs / 2);
            sim.SetEnabled(true);
            Debug.Log($"[Bootstrap] Simulador de latência ligado: {roundTripMs} ms ida e volta ({roundTripMs / 2} ms por lado)");
        }

        /// <summary>Linha de comando pediu servidor ou cliente: o menu não aparece.</summary>
        public static bool CommandLineStarts
        {
            get
            {
                string[] args = Environment.GetCommandLineArgs();
                return HasArg(args, "-server") || HasArg(args, "-client");
            }
        }

        /// <summary>Menu: "Hospedar" (servidor e cliente neste mesmo jogo).</summary>
        public static bool StartHost(ushort port)
        {
            NetworkManager nm = InstanceFinder.NetworkManager;
            if (nm == null) return false;
            if (!nm.ServerManager.StartConnection(port)) return false;
            nm.ClientManager.StartConnection("127.0.0.1", port);
            Debug.Log($"[Bootstrap] Hospedando na porta {port}");
            return true;
        }

        /// <summary>Menu: "Entrar" num servidor pelo IP.</summary>
        public static bool StartClient(string address, ushort port)
        {
            NetworkManager nm = InstanceFinder.NetworkManager;
            if (nm == null) return false;
            Debug.Log($"[Bootstrap] Cliente conectando em {address}:{port}");
            return nm.ClientManager.StartConnection(address, port);
        }

        /// <summary>Menu: sair da partida (desliga cliente e, se hospedando, o servidor).</summary>
        public static void Stop()
        {
            NetworkManager nm = InstanceFinder.NetworkManager;
            if (nm == null) return;
            if (nm.ClientManager.Started) nm.ClientManager.StopConnection();
            if (nm.ServerManager.Started) nm.ServerManager.StopConnection(true);
        }

        private static bool HasArg(string[] args, string name) => Array.IndexOf(args, name) >= 0;

        private static string GetArg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}

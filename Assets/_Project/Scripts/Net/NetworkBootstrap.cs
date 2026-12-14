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
    ///   -lag 150                             (teste) latência simulada de ida e volta, em ms
    /// Sem argumentos (ex.: no editor), não faz nada e o NetworkHudCanvas do FishNet cuida dos botões.
    /// </summary>
    public class NetworkBootstrap : MonoBehaviour
    {
        [SerializeField] private string _defaultAddress = "127.0.0.1";
        [SerializeField] private ushort _defaultPort = 7770;

        private void Start()
        {
            NetworkManager nm = InstanceFinder.NetworkManager;
            if (nm == null)
            {
                Debug.LogError("[Bootstrap] Nenhum NetworkManager na cena.");
                return;
            }

            string[] args = Environment.GetCommandLineArgs();
            ushort port = ushort.TryParse(GetArg(args, "-port"), out ushort p) ? p : _defaultPort;
            string address = GetArg(args, "-address") ?? _defaultAddress;

            if (int.TryParse(GetArg(args, "-lag"), out int lagMs) && lagMs > 0)
                EnableLatencySimulator(nm, lagMs);

            if (HasArg(args, "-server") && !nm.ServerManager.Started)
            {
                Application.targetFrameRate = 60;
                nm.ServerManager.StartConnection(port);
                Debug.Log($"[Bootstrap] Servidor na porta {port}");
            }

            if (HasArg(args, "-client"))
            {
                nm.ClientManager.StartConnection(address, port);
                Debug.Log($"[Bootstrap] Cliente conectando em {address}:{port}");
            }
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

        private static bool HasArg(string[] args, string name) => Array.IndexOf(args, name) >= 0;

        private static string GetArg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}

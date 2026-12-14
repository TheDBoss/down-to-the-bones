using System;
using System.IO;
using Game.Shared;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// Telemetria do servidor em JSON, um arquivo por partida (JSON Lines: um evento por linha).
    /// Pasta: -telemetry &lt;pasta&gt;; senão Logs/Telemetry no editor e Telemetry ao lado do executável no build.
    /// Resumo: Tools/telemetry-summary.ps1.
    /// </summary>
    public static class TelemetryLog
    {
        private static StreamWriter _writer;
        private static float _matchStart;

        public static string Folder
        {
            get
            {
                string[] args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-telemetry");
                if (i >= 0 && i + 1 < args.Length) return args[i + 1];
                string projectOrExe = Path.GetDirectoryName(Application.dataPath) ?? ".";
                return Application.isEditor ? Path.Combine(projectOrExe, "Logs", "Telemetry") : Path.Combine(projectOrExe, "Telemetry");
            }
        }

        public static string CurrentFile { get; private set; }

        /// <summary>Abre o arquivo da partida (fecha o anterior).</summary>
        public static void BeginMatch(int match, int seed)
        {
            Close();
            try
            {
                Directory.CreateDirectory(Folder);
                CurrentFile = Path.Combine(Folder, $"partida_{DateTime.Now:yyyyMMdd_HHmmss}_{match:000}_seed{seed}.jsonl");
                _writer = new StreamWriter(CurrentFile, false) { AutoFlush = true };
                _matchStart = Time.time;
                Debug.Log($"[Telemetria] arquivo={CurrentFile}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Telemetria] sem arquivo de telemetria: {e.Message}");
                _writer = null;
            }
        }

        /// <summary>Um evento. <paramref name="fields"/> alterna chave e valor.</summary>
        public static void Write(string ev, params object[] fields)
        {
            if (_writer == null) return;
            try
            {
                _writer.WriteLine(TelemetryJson.Line(ev, Time.time - _matchStart, fields));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Telemetria] falha ao gravar: {e.Message}");
            }
        }

        public static void Close()
        {
            _writer?.Dispose();
            _writer = null;
        }

        /// <summary>"jogador" ou o tipo do monstro ("guerreiro"), para quem bateu/morreu.</summary>
        public static string Kind(ICombatant c) => c switch
        {
            null => "ambiente",
            PlayerHealth => "jogador",
            Monster m => m.KindName,
            _ => "outro",
        };
    }
}

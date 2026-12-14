using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Build do servidor dedicado (sem janela, sem som, sem gráficos), Windows e Linux.
    /// Linha de comando:
    ///   -executeMethod Game.Editor.ServerBuild.BuildWindows   -> Builds/Server/Windows/DownToTheBonesServer.exe
    ///   -executeMethod Game.Editor.ServerBuild.BuildLinux     -> Builds/Server/Linux/DownToTheBonesServer.x86_64
    ///   -executeMethod Game.Editor.ServerBuild.BuildAll       -> os dois (o que estiver instalado)
    /// Precisa dos módulos "Windows Dedicated Server Build Support" e "Linux Dedicated Server Build Support" no Unity Hub.
    /// Sem o módulo de servidor do Windows, gera um build normal do Windows que roda como servidor com
    /// -batchmode -nographics -server (mesmo resultado, só um pouco maior). Ver Docs/servidor-dedicado.md.
    /// </summary>
    public static class ServerBuild
    {
        private const string Scene = "Assets/_Project/Scenes/Dungeon.unity";

        [MenuItem("Down to the Bones/Build servidor dedicado/Windows")]
        public static void BuildWindows() => ExitIfFailed(Build(BuildTarget.StandaloneWindows64, "Builds/Server/Windows/DownToTheBonesServer.exe"));

        [MenuItem("Down to the Bones/Build servidor dedicado/Linux")]
        public static void BuildLinux() => ExitIfFailed(Build(BuildTarget.StandaloneLinux64, "Builds/Server/Linux/DownToTheBonesServer.x86_64"));

        [MenuItem("Down to the Bones/Build servidor dedicado/Windows e Linux")]
        public static void BuildAll()
        {
            bool windows = Build(BuildTarget.StandaloneWindows64, "Builds/Server/Windows/DownToTheBonesServer.exe");
            bool linux = Build(BuildTarget.StandaloneLinux64, "Builds/Server/Linux/DownToTheBonesServer.x86_64");
            ExitIfFailed(windows); // Linux sem módulo instalado não conta como falha (aviso no log).
            _ = linux;
        }

        private static bool Build(BuildTarget target, string path)
        {
            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
            bool serverModule = BuildPipeline.IsBuildTargetSupported(group, target) &&
                                ModuleInstalled(target, "server");
            bool playerModule = BuildPipeline.IsBuildTargetSupported(group, target);
            if (!playerModule)
            {
                Debug.LogWarning($"[Servidor] {target}: módulo de build não instalado no Unity Hub; pulando.");
                return false;
            }

            var options = new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = path,
                target = target,
                targetGroup = group,
                subtarget = (int)(serverModule ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player),
                options = BuildOptions.None,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            BuildReport report = BuildPipeline.BuildPlayer(options);
            string kind = serverModule ? "servidor dedicado" : "build normal (usar -batchmode -nographics -server)";
            Debug.Log($"[Servidor] {target} {kind}: {report.summary.result} em {report.summary.totalTime.TotalSeconds:F0}s -> {path}");
            if (report.summary.result == BuildResult.Succeeded) WriteStartScript(target, path);
            return report.summary.result == BuildResult.Succeeded;
        }

        /// <summary>Procura a variação "server" do player na pasta do editor (o módulo do Hub instala ela).</summary>
        private static bool ModuleInstalled(BuildTarget target, string variation)
        {
            string engines = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines");
            string folder = target == BuildTarget.StandaloneLinux64 ? "LinuxStandaloneSupport" : "windowsstandalonesupport";
            string variations = Path.Combine(engines, folder, "Variations");
            if (!Directory.Exists(variations)) return false;
            foreach (string dir in Directory.GetDirectories(variations))
                if (Path.GetFileName(dir).Contains(variation)) return true;
            return false;
        }

        private static void WriteStartScript(BuildTarget target, string exePath)
        {
            string folder = Path.GetDirectoryName(exePath);
            string exe = Path.GetFileName(exePath);
            if (target == BuildTarget.StandaloneLinux64)
            {
                File.WriteAllText(Path.Combine(folder, "iniciar-servidor.sh"),
                    "#!/bin/sh\n# Servidor dedicado. Porta padrão 7770 (UDP). Uso: ./iniciar-servidor.sh [porta]\n" +
                    "cd \"$(dirname \"$0\")\"\nchmod +x ./" + exe + "\n" +
                    "./" + exe + " -batchmode -nographics -server -port ${1:-7770} -logFile servidor.log\n");
            }
            else
            {
                File.WriteAllText(Path.Combine(folder, "iniciar-servidor.bat"),
                    "@echo off\r\nrem Servidor dedicado. Porta padrao 7770 (UDP). Uso: iniciar-servidor.bat [porta]\r\n" +
                    "set PORT=%1\r\nif \"%PORT%\"==\"\" set PORT=7770\r\ncd /d \"%~dp0\"\r\n" +
                    exe + " -batchmode -nographics -server -port %PORT% -logFile servidor.log\r\n");
            }
        }

        private static void ExitIfFailed(bool ok)
        {
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }
    }
}

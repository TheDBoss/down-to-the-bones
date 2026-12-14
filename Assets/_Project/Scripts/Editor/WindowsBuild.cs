using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Build de Windows usado pelo Tools/run-local.bat.
    /// Menu: Down to the Bones > Build Windows. Linha de comando: -executeMethod Game.Editor.WindowsBuild.Build
    /// </summary>
    public static class WindowsBuild
    {
        private const string OutputPath = "Builds/Windows/DownToTheBones.exe";

        [MenuItem("Down to the Bones/Build Windows")]
        public static void Build()
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/_Project/Scenes/Dungeon.unity" },
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[Build] {report.summary.result} em {report.summary.totalTime.TotalSeconds:F0}s -> {OutputPath}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}

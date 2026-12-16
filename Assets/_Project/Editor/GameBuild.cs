using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ModernDrone.Editor
{
    /// <summary>
    /// Windows player of the whole game (every scene in the build settings, main menu first). Run it from the menu or
    /// from the command line:
    /// <code>Unity.exe -batchmode -quit -projectPath . -executeMethod ModernDrone.Editor.GameBuild.BuildWindowsCli</code>
    /// </summary>
    public static class GameBuild
    {
        public const string OutputDir = "Builds/Release";
        public const string ExeName = "MODERN DRONE.exe";

        [MenuItem("Modern Drone/Build/Windows Player (all scenes)")]
        public static void BuildWindows() => Run();

        /// <summary>Command-line entry point: exits with 1 when the build fails, so CI and scripts can tell.</summary>
        public static void BuildWindowsCli()
        {
            bool ok = Run();
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Run()
        {
            var scenes = new List<string>();
            foreach (var s in EditorBuildSettings.scenes)
                if (s.enabled) scenes.Add(s.path);
            if (scenes.Count == 0)
            {
                Debug.LogError("[ModernDrone] No scenes in the build settings; run Modern Drone/Setup/Rebuild Everything first.");
                return false;
            }

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = $"{OutputDir}/{ExeName}",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            Debug.Log($"[ModernDrone] Build {summary.result}: {summary.outputPath}, {summary.totalSize / (1024 * 1024)} MB, {summary.totalTime.TotalSeconds:F0} s, {scenes.Count} scenes");
            return summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        }
    }
}

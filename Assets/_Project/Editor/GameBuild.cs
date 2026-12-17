using System.Collections.Generic;
using System.IO;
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

        /// <summary>
        /// Terrain data is generated, not in git (see TerrainBootstrap), and that bootstrap is skipped in batch mode:
        /// a command-line build of a fresh clone or worktree would otherwise ship mission scenes with no ground.
        /// </summary>
        static bool EnsureTerrains()
        {
            var missing = MissingTerrains();
            if (missing.Count == 0) return true;
            Debug.Log($"[ModernDrone] Terrain data missing or not linked for {string.Join(", ", missing)}: rebuilding all scenes before the build.");
            MainMenuSceneBuilder.RebuildAll();
            missing = MissingTerrains();
            if (missing.Count == 0) return true;
            Debug.LogError($"[ModernDrone] Terrain data still missing after the rebuild: {string.Join(", ", missing)}. Aborting the build.");
            return false;
        }

        static List<string> MissingTerrains()
        {
            var missing = new List<string>();
            foreach (var s in EditorBuildSettings.scenes)
            {
                if (!s.enabled) continue;
                string name = Path.GetFileNameWithoutExtension(s.path);
                if (!name.StartsWith("Mission_") && name != "ProvingGround") continue;
                string terrain = Path.Combine(Path.GetDirectoryName(s.path) ?? "", name + "_Terrain.asset").Replace('\\', '/');
                // Missing, or regenerated elsewhere with a new GUID the committed scene does not point at.
                string guid = File.Exists(terrain) ? AssetDatabase.AssetPathToGUID(terrain) : "";
                if (string.IsNullOrEmpty(guid) || !File.ReadAllText(s.path).Contains(guid)) missing.Add(name);
            }
            return missing;
        }

        static bool Run()
        {
            if (!EnsureTerrains()) return false;
            // The radio needs yt-dlp and ffmpeg; they ship with the game, and they are not in git (see .gitignore).
            if (!MusicToolsFetch.Ensure())
            {
                Debug.LogError("[ModernDrone] Music tools missing; run Modern Drone/Setup/Fetch Music Tools.");
                return false;
            }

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

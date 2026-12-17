using ModernDrone.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ModernDrone.UI
{
    /// <summary>Scene names and loading (always unpauses first).</summary>
    public static class GameScenes
    {
        public const string MainMenu = "MainMenu";
        public const string Mission01 = "Mission_01";
        public const string Mission02 = "Mission_02";
        public const string Mission03 = "Mission_03";
        public const string Mission04 = "Mission_04";
        public const string Mission05 = "Mission_05";
        public const string Mission06 = "Mission_06";
        public const string Mission07 = "Mission_07";
        public const string Mission08 = "Mission_08";
        public const string Mission09 = "Mission_09";
        public const string ProvingGround = "ProvingGround";

        /// <summary>Loads a scene behind the loading screen (never blocking: see <see cref="LoadingScreen"/>).</summary>
        public static void Load(string scene, string title = null, string note = null)
        {
            LoadingScreen.Load(scene, title, note);
        }

        public static void Reload() => Load(SceneManager.GetActiveScene().name, null, "перезапуск задачи");

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}

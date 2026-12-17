using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ModernDrone.Core
{
    /// <summary>
    /// The screen between the bench and a task. Scenes used to be loaded with the blocking SceneManager.LoadScene,
    /// which freezes the game - no frames, no sound, a window the system marks as not responding - for as long as it
    /// takes. Here the load is asynchronous, so the screen keeps drawing, and it stays up past activation while the
    /// scene finishes warming up (<see cref="LoadStep"/>), which is where most of the wait actually is.
    ///
    /// Lives on a DontDestroyOnLoad object: it has to outlive the scene it is leaving.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        /// <summary>A loading screen is up; menus and missions should not take input.</summary>
        public static bool Active { get; private set; }

        /// <summary>Share of the bar given to the scene load; the rest is the warm-up after activation.</summary>
        const float LoadShare = 0.7f;

        string _title = "", _note = "";
        float _shown;          // the bar lags the real figure, so it never jumps back
        float _target;
        AsyncOperation _op;

        /// <summary>Loads a scene by name behind the screen. Unpauses first, as the blocking path did.</summary>
        public static void Load(string scene, string title = null, string note = null)
        {
            if (Active) return; // a second click while the first load runs
            GamePause.Set(false);
            var go = new GameObject("LoadingScreen");
            DontDestroyOnLoad(go);
            var screen = go.AddComponent<LoadingScreen>();
            screen._title = string.IsNullOrEmpty(title) ? "ЗАГРУЗКА" : title.ToUpperInvariant();
            screen._note = note ?? "";
            Active = true;
            screen.StartCoroutine(screen.Run(scene));
        }

        IEnumerator Run(string scene)
        {
            yield return null; // one frame with the screen already up, so nothing of the old scene shows through

            _op = SceneManager.LoadSceneAsync(scene);
            _op.allowSceneActivation = false;
            // Unity stops an unactivated load at 0.9; treat that as the whole scene-load share.
            while (_op.progress < 0.9f)
            {
                _target = _op.progress / 0.9f * LoadShare;
                yield return null;
            }

            _target = LoadShare;
            yield return null;          // let the bar reach the hand-over point before the frame activation costs
            _op.allowSceneActivation = true;
            while (!_op.isDone) yield return null;

            // The scene's own warm-up (trees, merged meshes) reports through LoadStep. Wait a couple of frames for
            // it to start: Awake runs during activation, but a coroutine's first step is a frame later.
            for (int i = 0; i < 3 && !LoadStep.Busy; i++) yield return null;
            while (LoadStep.Busy)
            {
                _target = LoadShare + (1f - LoadShare) * LoadStep.Progress;
                yield return null;
            }

            _target = 1f;
            while (_shown < 0.999f) yield return null;  // let the bar finish filling
            Active = false;
            Destroy(gameObject);
        }

        void Update()
        {
            // 4 per second is slow enough to read and fast enough not to lie about the wait.
            _shown = Mathf.MoveTowards(_shown, _target, Mathf.Max(0.25f, (_target - _shown) * 4f) * Time.unscaledDeltaTime);
        }

        void OnGUI()
        {
            var t = UiTheme.T;
            float w = Screen.width, h = Screen.height;
            UiTheme.Background();

            float pad = UiTheme.Px(72f);
            float barH = UiTheme.Px(10f);
            float barW = Mathf.Min(w - pad * 2f, UiTheme.Px(900f));
            float barX = (w - barW) * 0.5f;
            float barY = h * 0.5f;

            UiTheme.Text(new Rect(barX, barY - UiTheme.Px(96f), barW, UiTheme.Px(52f)), _title, t.display, UiTheme.TextPrimary);
            if (!string.IsNullOrEmpty(_note))
                UiTheme.Text(new Rect(barX, barY - UiTheme.Px(44f), barW, UiTheme.Px(30f)), _note, t.body, UiTheme.TextSecondary);

            var track = new Rect(barX, barY, barW, barH);
            UiTheme.Fill(track, UiTheme.Surface);
            UiTheme.Fill(new Rect(track.x, track.y, track.width * _shown, track.height), UiTheme.Accent);
            UiTheme.Frame(track, UiTheme.Border);

            string step = LoadStep.Busy && !string.IsNullOrEmpty(LoadStep.What) ? LoadStep.What : "чтение сцены";
            UiTheme.Text(new Rect(barX, barY + barH + UiTheme.Px(12f), barW * 0.7f, UiTheme.Px(28f)), step, t.caption, UiTheme.TextSecondary);
            UiTheme.Text(new Rect(barX + barW * 0.7f, barY + barH + UiTheme.Px(12f), barW * 0.3f, UiTheme.Px(28f)),
                $"{Mathf.RoundToInt(_shown * 100f)} %", t.captionRight, UiTheme.TextSecondary);
        }
    }
}

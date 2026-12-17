using UnityEngine;

namespace ModernDrone.Core
{
    /// <summary>
    /// Work a freshly loaded scene still has to finish before the pilot should see it: instancing the terrain's
    /// trees, merging the far ones. Unity's own load progress ends the moment the scene is activated, so without
    /// this the loading screen would come down and the first frame would then hang. Whoever does such work wraps it
    /// in Begin / Report / End, and the loading screen stays up while <see cref="Busy"/>.
    /// </summary>
    public static class LoadStep
    {
        public static bool Busy { get; private set; }
        /// <summary>What is being built, for the loading screen (Russian, lower case).</summary>
        public static string What { get; private set; } = "";
        /// <summary>0..1 within the current step.</summary>
        public static float Progress { get; private set; }

        public static void Begin(string what)
        {
            Busy = true;
            What = what;
            Progress = 0f;
        }

        public static void Report(float progress) => Progress = Mathf.Clamp01(progress);

        public static void End()
        {
            Busy = false;
            What = "";
            Progress = 1f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Busy = false;
            What = "";
            Progress = 0f;
        }
    }
}

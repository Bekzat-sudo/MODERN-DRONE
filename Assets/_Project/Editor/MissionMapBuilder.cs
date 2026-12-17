using System.Collections.Generic;
using System.IO;
using ModernDrone.Missions;
using ModernDrone.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ModernDrone.Editor
{
    /// <summary>
    /// Reads the campaign map out of the built mission scenes: where each objective stands and what covers it,
    /// in metres east and north of that mission's launch point. The menu draws from this, so the map on the bench
    /// shows the ground the pilot will actually fly over instead of a picture kept in step by hand.
    ///
    /// Written to Resources/MissionMaps.json. Run after the mission scenes are built (Rebuild Everything does).
    /// </summary>
    public static class MissionMapBuilder
    {
        const string OutputPath = "Assets/_Project/Resources/MissionMaps.json";

        /// <summary>Objects that are not objectives but belong on the map, matched by the name the builders give them.</summary>
        static readonly (string contains, string label)[] Threats =
        {
            ("перехватчик", "Перехватчики"),
            ("МОГ", "Огневая группа"),
            ("EwStation", "РЭБ"),
            ("РЭБ", "РЭБ"),
        };

        [MenuItem("Modern Drone/Setup/Build Mission Maps")]
        public static void BuildAll()
        {
            var book = new MissionMapBook();
            foreach (var scene in Scenes())
            {
                var entry = Read(scene);
                if (entry != null) book.missions.Add(entry);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            File.WriteAllText(OutputPath, JsonUtility.ToJson(book, true));
            AssetDatabase.ImportAsset(OutputPath);
            Debug.Log($"[ModernDrone] Mission maps: {book.missions.Count} missions -> {OutputPath}");
        }

        static IEnumerable<string> Scenes()
        {
            for (int i = 1; i <= 9; i++) yield return $"Assets/_Project/Scenes/Mission_{i:00}.unity";
        }

        static MissionMapEntry Read(string path)
        {
            if (!File.Exists(path)) return null;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            var spawn = GameObject.FindWithTag("Respawn");
            if (spawn == null)
            {
                Debug.LogWarning($"[ModernDrone] {scene.name}: no launch point, skipped");
                return null;
            }
            var origin = spawn.transform.position;
            var entry = new MissionMapEntry { scene = scene.name };

            foreach (var target in Object.FindObjectsByType<MissionTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                entry.marks.Add(Mark(target.transform.position, origin, target.Label, true));

            // Everything else on the map is named by the builder that placed it.
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.parent != null || t.GetComponent<MissionTarget>() != null) continue;
                foreach (var (contains, label) in Threats)
                {
                    if (t.name.IndexOf(contains, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    entry.marks.Add(Mark(t.position, origin, label, false));
                    break;
                }
            }

            return entry;
        }

        static MissionMark Mark(Vector3 world, Vector3 origin, string label, bool objective) => new MissionMark
        {
            east = Mathf.Round(world.x - origin.x),
            north = Mathf.Round(world.z - origin.z),
            label = label,
            objective = objective,
        };
    }
}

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
        const string GroundPath = "Assets/_Project/Resources/MissionMapGround.png";

        /// <summary>Half the side of the ground picture, m: enough for the farthest task with room around it.</summary>
        const float GroundExtent = 1700f;
        const int GroundPixels = 768;
        /// <summary>Contour interval, m. The land rolls over some 35 m, so five metres draws a readable set.</summary>
        const float Contour = 5f;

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
            _ground = null;
            foreach (var scene in Scenes())
            {
                var entry = Read(scene);
                if (entry != null) book.missions.Add(entry);
            }
            if (_ground != null)
            {
                BakeGround(_ground.Value.terrainData, _ground.Value.terrainOrigin, _ground.Value.launch);
                book.groundExtent = GroundExtent;
            }
            else
            {
                Debug.LogWarning("[ModernDrone] Mission maps: no terrain to bake the ground from; the map draws bare");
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
            KeepGround(scene.name, origin);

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


        // ------------------------------------------------------------------ the ground itself

        struct GroundSource
        {
            public TerrainData terrainData;
            public Vector3 terrainOrigin;
            public Vector3 launch;
            public float inside;
        }

        static GroundSource? _ground;

        /// <summary>
        /// Every mission is fought on the same landscape (one generator, one seed), so one scene's terrain is the
        /// sector's ground. Kept here is whichever launch point leaves the most of the baked square on real land.
        /// </summary>
        static void KeepGround(string sceneName, Vector3 launch)
        {
            var terrains = Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var terrain = terrains.Length > 0 ? terrains[0] : null;
            // Terrain data is generated, not kept in git, so a scene from a fresh clone points at an asset that is
            // not there yet (and one rebuilt in a worktree has a different GUID). Fall back to the file beside it.
            var data = terrain != null ? terrain.terrainData : null;
            if (data == null) data = AssetDatabase.LoadAssetAtPath<TerrainData>($"Assets/_Project/Scenes/{sceneName}_Terrain.asset");
            if (data == null) return;
            var at = terrain != null ? terrain.transform.position : Vector3.zero;
            // The campaign looks north, so what counts is how much of the ground ahead of the launch point is real.
            float south = 0.15f * GroundExtent;
            float x0 = Mathf.Max(at.x, launch.x - GroundExtent), x1 = Mathf.Min(at.x + data.size.x, launch.x + GroundExtent);
            float z0 = Mathf.Max(at.z, launch.z - south), z1 = Mathf.Min(at.z + data.size.z, launch.z + GroundExtent);
            float inside = Mathf.Max(0f, x1 - x0) * Mathf.Max(0f, z1 - z0) / (2f * GroundExtent * (GroundExtent + south));
            if (_ground != null && _ground.Value.inside >= inside) return;
            _ground = new GroundSource { terrainData = data, terrainOrigin = at, launch = launch, inside = inside };
        }

        // The sector map's palette: the menu's own surface, with the ground cover told apart by tone alone.
        static readonly Color Outside = new Color32(0x16, 0x19, 0x12, 0xff);
        static readonly Color Bare = new Color32(0x1a, 0x1f, 0x14, 0xff);
        static readonly Color ContourInk = new Color32(0x2a, 0x30, 0x23, 0xff);
        static readonly Color[] Cover =            // one colour per terrain layer, in WorldBuilder.Layers() order
        {
            new Color32(0x1c, 0x21, 0x15, 0xff),   // grass
            new Color32(0x23, 0x26, 0x18, 0xff),   // dry grass
            new Color32(0x1a, 0x20, 0x14, 0xff),   // wide grass
            new Color32(0x30, 0x28, 0x1a, 0xff),   // mud: the dirt tracks
            new Color32(0x16, 0x1c, 0x11, 0xff),   // forest floor
            new Color32(0x2a, 0x2b, 0x24, 0xff),   // rock
            new Color32(0x27, 0x20, 0x16, 0xff),   // plowed
            new Color32(0x2b, 0x28, 0x1b, 0xff),   // stubble
            new Color32(0x34, 0x2d, 0x1a, 0xff),   // wheat
            new Color32(0x15, 0x15, 0x10, 0xff),   // burnt
        };
        static readonly Color Forest = new Color32(0x13, 0x1b, 0x0f, 0xff);

        /// <summary>
        /// Paints the sector from the terrain: ground cover from the splat maps, the tree belts from the terrain's
        /// own trees, contour lines from the heightmap, and a light raked across it so the ridges read.
        /// Row 0 of the picture is <see cref="GroundExtent"/> metres north of the launch point.
        /// </summary>
        static void BakeGround(TerrainData data, Vector3 at, Vector3 launch)
        {
            int n = GroundPixels;
            float metresPerPixel = 2f * GroundExtent / n;
            var pixels = new Color[n * n];

            int hres = data.heightmapResolution;
            var heights = data.GetHeights(0, 0, hres, hres);
            var cover = new float[n * n][];
            SampleCover(data, at, launch, n, metresPerPixel, cover);
            var trees = new float[n * n];
            SampleTrees(data, at, launch, n, metresPerPixel, trees);

            for (int py = 0; py < n; py++)
            for (int px = 0; px < n; px++)
            {
                float wx = launch.x + (px + 0.5f) * metresPerPixel - GroundExtent;
                float wz = launch.z + GroundExtent - (py + 0.5f) * metresPerPixel;
                float u = (wx - at.x) / data.size.x, v = (wz - at.z) / data.size.z;
                int i = py * n + px;
                if (u < 0f || u > 1f || v < 0f || v > 1f)
                {
                    pixels[i] = Outside;
                    continue;
                }

                var c = Bare;
                var mix = cover[i];
                if (mix != null)
                {
                    float sum = 0f;
                    var blend = Color.black;
                    for (int l = 0; l < mix.Length && l < Cover.Length; l++)
                    {
                        blend += Cover[l] * mix[l];
                        sum += mix[l];
                    }
                    if (sum > 0.01f) c = blend / sum;
                }
                if (trees[i] > 0f) c = Color.Lerp(c, Forest, Mathf.Clamp01(trees[i]));

                // Relief: a light from the north-west, and a contour line wherever the interval is crossed.
                float h = Height(heights, hres, u, v) * data.size.y;
                float hx = Height(heights, hres, u + metresPerPixel / data.size.x, v) * data.size.y;
                float hz = Height(heights, hres, u, v + metresPerPixel / data.size.z) * data.size.y;
                float shade = Mathf.Clamp(1f + ((hz - h) + (h - hx)) / metresPerPixel * 1.6f, 0.78f, 1.26f);
                c *= shade;
                if (Mathf.Floor(h / Contour) != Mathf.Floor(hx / Contour) || Mathf.Floor(h / Contour) != Mathf.Floor(hz / Contour))
                    c = Color.Lerp(c, ContourInk, 0.75f);
                c.a = 1f;
                pixels[i] = c;
            }

            // Texture rows run from the bottom up, and row 0 of the picture is its north edge.
            var rows = new Color[n * n];
            for (int py = 0; py < n; py++)
                System.Array.Copy(pixels, py * n, rows, (n - 1 - py) * n, n);
            var picture = new Texture2D(n, n, TextureFormat.RGBA32, false);
            picture.SetPixels(rows);
            picture.Apply();
            File.WriteAllBytes(GroundPath, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(GroundPath);
            var importer = AssetImporter.GetAtPath(GroundPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            Debug.Log($"[ModernDrone] Sector ground baked: {GroundPath} ({n} px over {2f * GroundExtent:0} m, " +
                      $"{_ground.Value.inside * 100f:0}% of the view on mapped ground)");
        }

        static float Height(float[,] heights, int res, float u, float v)
        {
            float fx = Mathf.Clamp01(u) * (res - 1), fz = Mathf.Clamp01(v) * (res - 1);
            int x0 = Mathf.FloorToInt(fx), z0 = Mathf.FloorToInt(fz);
            int x1 = Mathf.Min(x0 + 1, res - 1), z1 = Mathf.Min(z0 + 1, res - 1);
            float tx = fx - x0, tz = fz - z0;
            return Mathf.Lerp(Mathf.Lerp(heights[z0, x0], heights[z0, x1], tx),
                              Mathf.Lerp(heights[z1, x0], heights[z1, x1], tx), tz);
        }

        /// <summary>Ground cover per pixel, averaged from the splat maps (read in strips: the whole map is large).</summary>
        static void SampleCover(TerrainData data, Vector3 at, Vector3 launch, int n, float metresPerPixel, float[][] cover)
        {
            int res = data.alphamapResolution, layers = data.alphamapLayers;
            float cell = data.size.x / res;
            const int Strip = 256;
            for (int z0 = 0; z0 < res; z0 += Strip)
            {
                int rows = Mathf.Min(Strip, res - z0);
                var maps = data.GetAlphamaps(0, z0, res, rows);
                for (int z = 0; z < rows; z++)
                for (int x = 0; x < res; x++)
                {
                    float wx = at.x + (x + 0.5f) * cell, wz = at.z + (z0 + z + 0.5f) * cell;
                    int px = Mathf.FloorToInt((wx - launch.x + GroundExtent) / metresPerPixel);
                    int py = Mathf.FloorToInt((launch.z + GroundExtent - wz) / metresPerPixel);
                    if (px < 0 || px >= n || py < 0 || py >= n) continue;
                    int i = py * n + px;
                    cover[i] ??= new float[layers];
                    for (int l = 0; l < layers; l++) cover[i][l] += maps[z, x, l];
                }
            }
        }

        /// <summary>How much of each pixel the terrain's own trees cover: the belts and the woods read from this.</summary>
        static void SampleTrees(TerrainData data, Vector3 at, Vector3 launch, int n, float metresPerPixel, float[] trees)
        {
            float perTree = 24f / (metresPerPixel * metresPerPixel);   // a tree's crown, m2, as a share of one pixel
            foreach (var tree in data.treeInstances)
            {
                float wx = at.x + tree.position.x * data.size.x, wz = at.z + tree.position.z * data.size.z;
                int px = Mathf.FloorToInt((wx - launch.x + GroundExtent) / metresPerPixel);
                int py = Mathf.FloorToInt((launch.z + GroundExtent - wz) / metresPerPixel);
                if (px < 0 || px >= n || py < 0 || py >= n) continue;
                trees[py * n + px] += perTree;
            }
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

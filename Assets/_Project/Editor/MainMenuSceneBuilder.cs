using System.Collections.Generic;
using ModernDrone.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ModernDrone.Editor
{
    /// <summary>
    /// Builds the start scene: the pilot's workbench seen from above. Every section of the game lies on the table as an
    /// object with a <see cref="MenuHotspot"/> — drone (hangar), map (campaign), goggles (proving ground), transmitter
    /// (controls), wrench (settings), radio (music), log book and the power switch.
    /// </summary>
    public static class MainMenuSceneBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        const string MatDir = "Assets/_Project/Art/Materials/";

        [MenuItem("Modern Drone/Setup/Build Main Menu Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // A workshop at night, not the outdoor daylight the missions use: one lamp over the bench, dim ambient.
            WorldBuilder.ConfigurePipeline();
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.07f, 0.08f, 0.07f);
            var lamp = new GameObject("Worklight").AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.transform.rotation = Quaternion.Euler(58f, 28f, 0f);
            lamp.color = new Color(1f, 0.95f, 0.86f);
            lamp.intensity = 2.1f;
            lamp.shadows = LightShadows.Soft;
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(28f, -150f, 0f);
            fill.color = new Color(0.55f, 0.64f, 0.72f);
            fill.intensity = 0.35f;
            fill.shadows = LightShadows.None;

            // Floor far below, so the bench reads as a table in a dark room.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.position = new Vector3(0f, -1.4f, 0f);
            floor.transform.localScale = new Vector3(4f, 1f, 4f);
            floor.GetComponent<Renderer>().sharedMaterial = Mat("MenuDark", new Color(0.035f, 0.04f, 0.035f), 0.25f);

            // Models from Tools/Blender/menu_props.py, real size in metres; positions below are metres on the bench
            // (x to the right, z away from the pilot) and the whole bench is scaled by BenchScale.
            Model(null, "bench", Vector3.zero, 0f);
            Model(null, "mat", new Vector3(-0.58f, 0f, 0.04f), 3f);
            Model(null, "screwdriver", new Vector3(0.00f, 0f, -0.16f), 20f);
            Model(null, Parts + "Bat_LiPo4500.glb", new Vector3(0.38f, 0f, -0.10f), 100f);

            var drone = Group("Drone", new Vector3(-0.58f, 0f, 0.04f), 45f, MenuTarget.Hangar, "АНГАР");
            Model(drone.transform, DroneModel, new Vector3(0f, 0.0035f + 0.105f, 0f), 0f); // resting on the mat, on its legs
            Model(Group("Map", new Vector3(0.02f, 0f, 0.18f), -4f, MenuTarget.Campaign, "КАМПАНИЯ").transform, "map", Vector3.zero, 0f);
            Model(Group("Goggles", new Vector3(-0.76f, 0f, -0.42f), 8f, MenuTarget.Range, "ПОЛИГОН").transform, "goggles", Vector3.zero, 0f);
            Model(Group("Transmitter", new Vector3(-0.30f, 0f, -0.42f), -6f, MenuTarget.Controls, "УПРАВЛЕНИЕ").transform, "radio", Vector3.zero, 0f);
            Model(Group("Wrench", new Vector3(0.24f, 0f, -0.42f), 24f, MenuTarget.Settings, "НАСТРОЙКИ").transform, "wrench", Vector3.zero, 0f);
            Model(Group("Logbook", new Vector3(0.71f, 0f, 0.15f), -9f, MenuTarget.Log, "ЖУРНАЛ").transform, "logbook", Vector3.zero, 0f);
            Model(Group("Radio", new Vector3(0.43f, 0f, 0.24f), 6f, MenuTarget.Music, "РАДИО").transform, "receiver", Vector3.zero, 0f);
            Model(Group("PowerSwitch", new Vector3(0.74f, 0f, -0.43f), 0f, MenuTarget.Quit, "ВЫХОД").transform, "estop", Vector3.zero, 0f);

            // The drone's arms run diagonally, so a box hugging their tips is sqrt(2) wider than the quad looks and
            // its corners are empty air. Pulling it back by that factor leaves a box over the frame and the motors.
            foreach (var spot in Object.FindObjectsByType<MenuHotspot>()) Fit(spot, spot.name == "Drone" ? 0.707f : 1f);

            // ---- camera: straight down over the bench, orthographic so the outlines sit square on the objects
            var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 4.0f, -0.42f - 0.06f * BenchScale); // frame centred 6 cm towards the pilot
            cam.transform.rotation = Quaternion.Euler(84f, 0f, 0f);
            cam.orthographic = true;
            cam.orthographicSize = 1.95f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.05f, 0.03f);
            cam.gameObject.AddComponent<AudioListener>();

            var menu = new GameObject("MainMenu").AddComponent<MainMenu>();
            var previewRig = menu.gameObject.AddComponent<ModernDrone.Missions.HangarPreview>();
            previewRig.SetOutline(ProvingGroundBuilder.OutlineMaterial());
            menu.SetHangar(DroneModels.LoadAll(), DroneParts.LoadAll(), ProvingGroundBuilder.Warheads(), previewRig);
            menu.SetMissions(
                new[] { "Стоянка у посадки", "Прикрытие РЭБ", "Огневые позиции", "Колонна", "Позиция ЗРК", "Ложные цели", "Ночная охота", "Охота на вертолёт", "Батарея ПВО" },
                new[] { GameScenes.Mission01, GameScenes.Mission02, GameScenes.Mission03, GameScenes.Mission04, GameScenes.Mission05, GameScenes.Mission06, GameScenes.Mission07, GameScenes.Mission08, GameScenes.Mission09 },
                new[] { MissionSceneBuilder.Briefing, MissionSceneBuilder.Briefing02, MissionSceneBuilder.Briefing03, MissionSceneBuilder.Briefing04,
                        MissionSceneBuilder.Briefing05, MissionSceneBuilder.Briefing06, MissionSceneBuilder.Briefing07, MissionSceneBuilder.Briefing08,
                        MissionSceneBuilder.Briefing09 });

            EditorSceneManager.SaveScene(scene, ScenePath);
            ProvingGroundBuilder.AddToBuildSettings(ScenePath, 0);
            Debug.Log($"[ModernDrone] Main menu built: {ScenePath}");
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Real metres on the bench to scene units: the camera frames ~1.9 x 1.1 m of the 2.3 x 1.4 m top.</summary>
        const float BenchScale = 3.6f;
        const string Models = "Assets/_Project/Art/Models/Menu/";
        const string Parts = "Assets/_Project/Art/Models/Parts/";
        const string DroneModel = "Assets/_Project/Art/Models/FPV_NonStop/nonstop.glb";

        static GameObject Group(string name, Vector3 metres, float yaw, MenuTarget target, string label)
        {
            var go = new GameObject(name);
            go.transform.position = metres * BenchScale;
            go.transform.rotation = Quaternion.Euler(0f, -yaw, 0f);
            var spot = go.AddComponent<MenuHotspot>();
            spot.target = target;
            spot.label = label;
            return go;
        }

        /// <summary>
        /// Places a .glb at real size. Blender's top view (x right, y away) comes out of glTF turned half a turn about
        /// the vertical, so every model gets 180 degrees on top of its yaw (counter-clockwise from above, as in Blender).
        /// </summary>
        static GameObject Model(Transform parent, string name, Vector3 metres, float yaw)
        {
            string path = name.EndsWith(".glb") ? name : Models + name + ".glb";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                Debug.LogError($"[ModernDrone] Menu model missing: {path} (run Tools/Blender/menu_props.py)");
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = metres * BenchScale;
            go.transform.localRotation = Quaternion.Euler(0f, 180f - yaw, 0f);
            go.transform.localScale = Vector3.one * BenchScale;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Lit(mats[i]);
                r.sharedMaterials = mats;
            }
            return go;
        }

        static readonly Dictionary<Material, Material> LitCopies = new Dictionary<Material, Material>();

        /// <summary>
        /// URP Lit copy of a glTF material that has only colours (and at most a base-colour / emission map). In this
        /// scene the glTF shader graphs render such materials white: factor and base map are lost, only textured
        /// metallic-roughness materials (the drone) come through. Others are left as imported.
        /// </summary>
        static Material Lit(Material src)
        {
            if (src == null || !src.shader.name.StartsWith("Shader Graphs/glTF")) return src;
            foreach (var other in new[] { "normalTexture", "metallicRoughnessTexture", "occlusionTexture" })
                if (src.HasProperty(other) && src.GetTexture(other) != null) return src;
            if (LitCopies.TryGetValue(src, out var copy) && copy != null) return copy;

            string model = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(src));
            string dir = MatDir + "Menu";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(MatDir.TrimEnd('/'), "Menu");
            string path = $"{dir}/{model}_{src.name.Replace('/', '_')}.mat";
            copy = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (copy == null)
            {
                copy = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(copy, path);
            }
            copy.SetColor("_BaseColor", src.HasProperty("baseColorFactor") ? src.GetColor("baseColorFactor") : Color.white);
            copy.SetTexture("_BaseMap", src.HasProperty("baseColorTexture") ? src.GetTexture("baseColorTexture") : null);
            copy.SetFloat("_Metallic", src.HasProperty("metallicFactor") ? src.GetFloat("metallicFactor") : 0f);
            copy.SetFloat("_Smoothness", 1f - (src.HasProperty("roughnessFactor") ? src.GetFloat("roughnessFactor") : 1f));
            var emit = src.HasProperty("emissiveFactor") ? src.GetColor("emissiveFactor") : Color.black;
            var emitMap = src.HasProperty("emissiveTexture") ? src.GetTexture("emissiveTexture") : null;
            bool glows = emitMap != null || emit.maxColorComponent > 0.001f;
            copy.SetColor("_EmissionColor", glows ? emit : Color.black);
            copy.SetTexture("_EmissionMap", emitMap);
            if (glows) copy.EnableKeyword("_EMISSION"); else copy.DisableKeyword("_EMISSION");
            copy.globalIlluminationFlags = glows ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(copy);
            LitCopies[src] = copy;
            return copy;
        }

        /// <summary>
        /// One box collider around the whole object, so the mouse picks it up and the menu can outline it.
        /// The bounds are gathered in the hotspot's own space: every object on the bench is turned and scaled, and a
        /// world-space box would come out oversized and askew, which both misplaces the outline and makes bare bench
        /// pick up the object next to it.
        /// </summary>
        /// <summary>A propeller of the drone, by the names the drone models use (Prop_FL and the rest).</summary>
        static bool IsProp(Transform t)
        {
            for (var x = t; x != null; x = x.parent)
                if (x.name.StartsWith("Prop", System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static void Fit(MenuHotspot spot, float shrink = 1f)
        {
            var renderers = spot.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var toLocal = spot.transform.worldToLocalMatrix;
            var b = new Bounds();
            bool first = true;
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
                // Propellers sweep air, not frame: a 10" quad's props reach far past the body on every side, and a
                // box around them is mostly empty space the mouse would still pick up. The drone is clicked by its
                // frame, as it is picked up by hand.
                if (IsProp(r.transform)) continue;
                // localBounds, not bounds: the latter is already an axis-aligned world box, and boxing it a second
                // time in a turned frame inflates the result instead of tightening it.
                var w = r.localBounds;
                var m = toLocal * r.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? w.min.x : w.max.x,
                        (i & 2) == 0 ? w.min.y : w.max.y,
                        (i & 4) == 0 ? w.min.z : w.max.z);
                    var p = m.MultiplyPoint3x4(corner);
                    if (first) { b = new Bounds(p, Vector3.zero); first = false; }
                    else b.Encapsulate(p);
                }
            }
            if (first) return;
            var scale = spot.transform.lossyScale;
            // Flat things (map, mat) still need a box the mouse can hit: 12 cm of world height, expressed locally.
            float minHeight = 0.12f / Mathf.Max(0.0001f, Mathf.Abs(scale.y));
            var box = spot.gameObject.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = new Vector3(b.size.x * shrink, Mathf.Max(minHeight, b.size.y), b.size.z * shrink);
            spot.shape = box;
        }

        static Material Mat(string name, Color color, float smoothness)
        {
            string path = MatDir + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        [MenuItem("Modern Drone/Setup/Rebuild Everything")]
        public static void RebuildAll()
        {
            VideoFeedSetup.Install();
            HitMarkAssets.Build();
            WarheadAssets.CreateAll();
            VehicleBuilder.BuildTank();
            VehicleBuilder.BuildEwStation();
            VehicleCatalog.BuildAll();
            DroneRigBuilder.BuildPrefab();
            ProvingGroundBuilder.Build();
            MissionSceneBuilder.Build();
            MissionSceneBuilder.BuildMission02();
            MissionSceneBuilder.BuildMission03();
            MissionSceneBuilder.BuildMission04();
            MissionSceneBuilder.BuildMission05();
            MissionSceneBuilder.BuildMission06();
            MissionSceneBuilder.BuildMission07();
            MissionSceneBuilder.BuildMission08();
            MissionSceneBuilder.BuildMission09();
            MissionMapBuilder.BuildAll();   // the campaign map is read back out of the scenes just built
            Build();
            EditorSceneManager.OpenScene(ScenePath);
        }
    }
}

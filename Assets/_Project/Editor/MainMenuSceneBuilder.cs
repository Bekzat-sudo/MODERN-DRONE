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
    /// (controls), wrench (settings), log book and the power switch.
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

            var wood = Mat("MenuBench", new Color(0.13f, 0.14f, 0.10f), 0.10f);
            var metal = Mat("MenuMetal", new Color(0.56f, 0.58f, 0.52f), 0.55f);
            var dark = Mat("MenuDark", new Color(0.035f, 0.04f, 0.035f), 0.25f);
            var paper = Mat("MenuPaper", new Color(0.70f, 0.68f, 0.55f), 0.03f);
            var amber = Mat("MenuAmber", new Color(0.91f, 0.64f, 0.24f), 0.3f);
            var red = Mat("MenuRed", new Color(0.72f, 0.14f, 0.11f), 0.3f);
            var green = Mat("MenuGreen", new Color(0.26f, 0.46f, 0.22f), 0.2f);

            // Floor far below, so the bench reads as a table in a dark room.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.position = new Vector3(0f, -1.4f, 0f);
            floor.transform.localScale = new Vector3(4f, 1f, 4f);
            floor.GetComponent<Renderer>().sharedMaterial = dark;

            var bench = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bench.name = "Bench";
            bench.transform.position = new Vector3(0f, -0.06f, 0f);
            bench.transform.localScale = new Vector3(7.8f, 0.12f, 4.6f);
            bench.GetComponent<Renderer>().sharedMaterial = wood;

            // ---- objects on the bench

            var drone = Group("Drone", new Vector3(-2.15f, 0f, 0.35f), MenuTarget.Hangar, "АНГАР");
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + i * 90f;
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Box(drone.transform, $"Arm{i}", dir * 0.26f + Vector3.up * 0.05f, new Vector3(0.05f, 0.03f, 0.52f), metal, Quaternion.Euler(0f, a, 0f));
                Cyl(drone.transform, $"Prop{i}", dir * 0.5f + Vector3.up * 0.08f, new Vector3(0.34f, 0.004f, 0.34f), metal);
            }
            Box(drone.transform, "Body", Vector3.up * 0.09f, new Vector3(0.22f, 0.1f, 0.3f), dark);
            Box(drone.transform, "Camera", new Vector3(0f, 0.12f, 0.16f), new Vector3(0.08f, 0.08f, 0.1f), amber, Quaternion.Euler(-25f, 0f, 0f));
            Box(drone.transform, "Warhead", new Vector3(0f, 0.05f, -0.2f), new Vector3(0.16f, 0.1f, 0.22f), green);

            var map = Group("Map", new Vector3(-0.3f, 0f, 0.4f), MenuTarget.Campaign, "КАМПАНИЯ");
            map.transform.rotation = Quaternion.Euler(0f, -4f, 0f);
            Box(map.transform, "Paper", Vector3.up * 0.01f, new Vector3(1.7f, 0.01f, 1.15f), paper);
            // Roads, a river and a border, so the map reads as a map from above and not as a blank sheet.
            Box(map.transform, "Road1", new Vector3(-0.1f, 0.02f, 0.12f), new Vector3(1.6f, 0.005f, 0.03f), dark, Quaternion.Euler(0f, 7f, 0f));
            Box(map.transform, "Road2", new Vector3(0.28f, 0.02f, -0.05f), new Vector3(0.03f, 0.005f, 1.0f), dark, Quaternion.Euler(0f, -12f, 0f));
            Box(map.transform, "River", new Vector3(-0.35f, 0.02f, -0.3f), new Vector3(1.1f, 0.005f, 0.05f), metal, Quaternion.Euler(0f, 24f, 0f));
            Box(map.transform, "EdgeN", new Vector3(0f, 0.02f, 0.56f), new Vector3(1.68f, 0.005f, 0.02f), metal);
            Box(map.transform, "EdgeS", new Vector3(0f, 0.02f, -0.56f), new Vector3(1.68f, 0.005f, 0.02f), metal);
            Box(map.transform, "EdgeW", new Vector3(-0.84f, 0.02f, 0f), new Vector3(0.02f, 0.005f, 1.13f), metal);
            Box(map.transform, "EdgeE", new Vector3(0.84f, 0.02f, 0f), new Vector3(0.02f, 0.005f, 1.13f), metal);
            // Pins: the missions done are green, the next one amber.
            float[] px = { -0.6f, -0.25f, 0.1f, 0.45f, 0.72f };
            float[] pz = { -0.3f, 0.18f, -0.12f, 0.3f, -0.26f };
            for (int i = 0; i < px.Length; i++)
                Cyl(map.transform, $"Pin{i}", new Vector3(px[i], 0.03f, pz[i]), new Vector3(0.05f, 0.02f, 0.05f), i < 3 ? green : i == 3 ? amber : metal);

            var goggles = Group("Goggles", new Vector3(-1.95f, 0f, -1.05f), MenuTarget.Range, "ПОЛИГОН");
            Box(goggles.transform, "Shell", Vector3.up * 0.06f, new Vector3(0.6f, 0.12f, 0.3f), dark);
            Cyl(goggles.transform, "LensL", new Vector3(-0.14f, 0.13f, 0f), new Vector3(0.16f, 0.01f, 0.16f), metal);
            Cyl(goggles.transform, "LensR", new Vector3(0.14f, 0.13f, 0f), new Vector3(0.16f, 0.01f, 0.16f), metal);
            Box(goggles.transform, "Strap", new Vector3(0f, 0.02f, -0.24f), new Vector3(0.5f, 0.02f, 0.2f), dark);

            var radio = Group("Transmitter", new Vector3(-0.55f, 0f, -1.1f), MenuTarget.Controls, "УПРАВЛЕНИЕ");
            Box(radio.transform, "Case", Vector3.up * 0.07f, new Vector3(0.72f, 0.14f, 0.42f), dark);
            Cyl(radio.transform, "StickL", new Vector3(-0.18f, 0.16f, -0.04f), new Vector3(0.1f, 0.02f, 0.1f), metal);
            Cyl(radio.transform, "StickR", new Vector3(0.18f, 0.16f, -0.04f), new Vector3(0.1f, 0.02f, 0.1f), metal);
            Box(radio.transform, "Screen", new Vector3(0f, 0.15f, 0.1f), new Vector3(0.22f, 0.01f, 0.12f), amber);
            Box(radio.transform, "Antenna", new Vector3(0f, 0.1f, 0.3f), new Vector3(0.04f, 0.04f, 0.3f), metal, Quaternion.Euler(14f, 0f, 0f));

            var wrench = Group("Wrench", new Vector3(1.35f, 0f, -1.0f), MenuTarget.Settings, "НАСТРОЙКИ");
            wrench.transform.rotation = Quaternion.Euler(0f, 24f, 0f);
            Box(wrench.transform, "Shaft", Vector3.up * 0.02f, new Vector3(0.08f, 0.03f, 0.62f), metal);
            Box(wrench.transform, "HeadA", new Vector3(0f, 0.02f, 0.34f), new Vector3(0.2f, 0.03f, 0.1f), metal);
            Box(wrench.transform, "HeadB", new Vector3(0f, 0.02f, -0.34f), new Vector3(0.16f, 0.03f, 0.14f), metal);

            var log = Group("Logbook", new Vector3(1.95f, 0f, 0.5f), MenuTarget.Log, "ЖУРНАЛ");
            log.transform.rotation = Quaternion.Euler(0f, -9f, 0f);
            Box(log.transform, "Cover", Vector3.up * 0.02f, new Vector3(0.62f, 0.04f, 0.84f), paper);
            Box(log.transform, "Clip", new Vector3(0f, 0.05f, 0.34f), new Vector3(0.24f, 0.02f, 0.08f), metal);

            var power = Group("PowerSwitch", new Vector3(2.75f, 0f, -1.2f), MenuTarget.Quit, "ВЫХОД");
            Box(power.transform, "Plate", Vector3.up * 0.015f, new Vector3(0.26f, 0.03f, 0.26f), dark);
            Cyl(power.transform, "Button", Vector3.up * 0.05f, new Vector3(0.14f, 0.03f, 0.14f), red);

            foreach (var spot in Object.FindObjectsByType<MenuHotspot>()) Fit(spot);

            // ---- camera: straight down over the bench, orthographic so the outlines sit square on the objects
            var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 4.0f, -0.42f);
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

        static GameObject Group(string name, Vector3 position, MenuTarget target, string label)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            var spot = go.AddComponent<MenuHotspot>();
            spot.target = target;
            spot.label = label;
            return go;
        }

        static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject Cyl(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>One box collider around the whole object, so the mouse picks it up and the menu can outline it.</summary>
        static void Fit(MenuHotspot spot)
        {
            var renderers = spot.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            var box = spot.gameObject.AddComponent<BoxCollider>();
            box.center = spot.transform.InverseTransformPoint(b.center);
            box.size = new Vector3(b.size.x / spot.transform.lossyScale.x, Mathf.Max(0.12f, b.size.y), b.size.z / spot.transform.lossyScale.z);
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
            Build();
            EditorSceneManager.OpenScene(ScenePath);
        }
    }
}

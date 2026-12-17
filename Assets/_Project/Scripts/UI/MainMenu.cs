using System.Collections.Generic;
using ModernDrone.Core;
using ModernDrone.Drone;
using ModernDrone.Damage;
using ModernDrone.Missions;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ModernDrone.UI
{
    /// <summary>
    /// Main menu: the pilot's workbench seen from above. Every section of the game is an object on the table — the
    /// drone (hangar), the map (campaign), the goggles (proving ground), the transmitter (controls), the wrench
    /// (settings), the radio (music), the log book and the power switch. Each object is outlined so it reads as interactive, with its
    /// caption on hover and a status line along the bottom; picking one opens its screen over the bench.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        enum MenuScreen { Bench, Campaign, Hangar, Settings, Log, Music }

        [Header("Hangar")]
        [SerializeField] DroneConfig[] droneModels = new DroneConfig[0];
        [SerializeField] DronePart[] parts = new DronePart[0];
        [SerializeField] WarheadData[] warheads = new WarheadData[0];
        [SerializeField] HangarPreview preview;

        [Header("Campaign")]
        [SerializeField] string[] missionNames =
        {
            "Стоянка у посадки", "Прикрытие РЭБ", "Огневые позиции", "Колонна", "Позиция ЗРК",
            "Ложные цели", "Ночная охота", "Охота на вертолёт", "Батарея ПВО"
        };
        [SerializeField] string[] missionScenes =
        {
            GameScenes.Mission01, GameScenes.Mission02, GameScenes.Mission03, GameScenes.Mission04, GameScenes.Mission05,
            GameScenes.Mission06, GameScenes.Mission07, GameScenes.Mission08, GameScenes.Mission09
        };
        [SerializeField] string[] missionBriefings = new string[0];

        const int GridColumns = 3;

        readonly MenuGui _gui = new MenuGui();
        readonly List<MenuHotspot> _spots = new List<MenuHotspot>();
        SettingsMenu _settings;
        MusicMenu _music;
        GameObject _playLed;
        Hangar _hangar;
        MenuScreen _screen = MenuScreen.Bench;
        MenuSounds _sounds;
        int _spot;
        int _sounded = -1;
        int _mission = -1;

        void Awake()
        {
            _settings = new SettingsMenu(_gui);
            _music = new MusicMenu(_gui);
            _sounds = new MenuSounds(gameObject);
            CollectHotspots();
        }

        void OnEnable() => CollectHotspots();

        void CollectHotspots()
        {
            _spots.Clear();
            _spots.AddRange(FindObjectsByType<MenuHotspot>());
            // Left to right as they lie on the table, so the arrow keys walk the bench in a predictable order.
            _spots.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
        }

        public void SetHangar(DroneConfig[] models, DronePart[] options, WarheadData[] warheadOptions, HangarPreview turntable)
        {
            droneModels = models;
            parts = options;
            warheads = warheadOptions;
            preview = turntable;
        }

        public void SetMissions(string[] names, string[] scenes, string[] briefings)
        {
            missionNames = names;
            missionScenes = scenes;
            missionBriefings = briefings;
        }

        // ---- data

        MissionProgress.Entry Progress(int i) => MissionProgress.Current.entries.Find(x => x.mission == missionScenes[i]);

        bool Completed(int i) => Progress(i)?.completed ?? false;

        int DoneCount()
        {
            int done = 0;
            for (int i = 0; i < missionScenes.Length; i++) if (Completed(i)) done++;
            return done;
        }

        /// <summary>First mission not yet completed (where the campaign continues).</summary>
        int NextMission()
        {
            for (int i = 0; i < missionScenes.Length; i++)
                if (!Completed(i)) return i;
            return 0;
        }

        int Attempts()
        {
            int n = 0;
            for (int i = 0; i < missionScenes.Length; i++) n += Progress(i)?.attempts ?? 0;
            return n;
        }

        int BestScore()
        {
            int best = 0;
            for (int i = 0; i < missionScenes.Length; i++) best = Mathf.Max(best, Progress(i)?.bestScore ?? 0);
            return best;
        }

        string SavedDrone()
        {
            string saved = PlayerPrefs.GetString("loadout/drone", "");
            var model = System.Array.Find(droneModels, m => m.name == saved) ?? (droneModels.Length > 0 ? droneModels[0] : null);
            return model != null ? model.displayName : "—";
        }

        string SavedWarhead()
        {
            string saved = PlayerPrefs.GetString("loadout/warhead", "");
            var w = System.Array.Find(warheads, x => x != null && x.name == saved) ?? (warheads.Length > 0 ? warheads[0] : null);
            return w != null ? w.displayName : "—";
        }

        // ---- screens

        void Open(MenuTarget target)
        {
            _sounds?.Select(target);
            switch (target)
            {
                case MenuTarget.Campaign:
                    if (_mission < 0) _mission = NextMission();
                    _screen = MenuScreen.Campaign;
                    break;
                case MenuTarget.Hangar:
                    _hangar ??= new Hangar(droneModels, parts, warheads, preview, false) { Back = BackToBench };
                    _hangar.Open();
                    _screen = MenuScreen.Hangar;
                    break;
                case MenuTarget.Range:
                    GameScenes.Load(GameScenes.ProvingGround);
                    break;
                case MenuTarget.Controls:
                    _settings.Open(0);
                    _screen = MenuScreen.Settings;
                    break;
                case MenuTarget.Settings:
                    _settings.Open(7);
                    _screen = MenuScreen.Settings;
                    break;
                case MenuTarget.Log:
                    _screen = MenuScreen.Log;
                    break;
                case MenuTarget.Music:
                    _music.Open();
                    _screen = MenuScreen.Music;
                    break;
                case MenuTarget.Quit:
                    GameScenes.Quit();
                    break;
            }
        }

        void BackToBench()
        {
            if (_screen == MenuScreen.Hangar && _hangar != null) _hangar.Close();
            _screen = MenuScreen.Bench;
            _sounded = _spot; // back on the bench with the same object in hand: do not re-announce it
        }

        void Launch() => GameScenes.Load(missionScenes[Mathf.Clamp(_mission, 0, missionScenes.Length - 1)]);

        // ---- input

        void Update()
        {
            if (_mission < 0) _mission = NextMission();
            UpdateRadioLight();

            switch (_screen)
            {
                case MenuScreen.Music:
                    _music.Update();
                    if (_music.Closed) BackToBench();
                    return;
                case MenuScreen.Hangar:
                    _hangar.Update();
                    if (_gui.ReadNav().back) BackToBench();
                    return;
                case MenuScreen.Settings:
                    _settings.Update();
                    if (_settings.Closed) BackToBench();
                    return;
                case MenuScreen.Campaign:
                {
                    var nav = _gui.ReadNav();
                    int n = missionScenes.Length;
                    if (nav.left) _mission = (_mission + n - 1) % n;
                    if (nav.right) _mission = (_mission + 1) % n;
                    if (nav.up) _mission = (_mission - GridColumns + n) % n;
                    if (nav.down) _mission = (_mission + GridColumns) % n;
                    if (nav.confirm) Launch();
                    if (nav.back) BackToBench();
                    return;
                }
                case MenuScreen.Log:
                    if (_gui.ReadNav().back || _gui.ReadNav().confirm) BackToBench();
                    return;
            }

            if (_spots.Count == 0) CollectHotspots();
            if (_spots.Count == 0) return;

            // The mouse picks the object under the cursor; the sticks and arrows walk along the table.
            int hovered = HoveredSpot();
            if (hovered >= 0) _spot = hovered;

            var bench = _gui.ReadNav();
            if (bench.left || bench.up) _spot = (_spot + _spots.Count - 1) % _spots.Count;
            if (bench.right || bench.down) _spot = (_spot + 1) % _spots.Count;

            // The hand has moved to another object: it answers in its own material.
            if (_spot != _sounded && _spot >= 0 && _spot < _spots.Count && _spots[_spot] != null)
            {
                if (_sounded >= 0) _sounds.Hover(_spots[_spot].target);
                _sounded = _spot;
            }

            if (bench.confirm) Open(_spots[_spot].target);
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && hovered >= 0) Open(_spots[hovered].target);
        }

        /// <summary>The radio's lamp is lit while a song plays (it plays on behind the menus and into the missions).</summary>
        void UpdateRadioLight()
        {
            if (_playLed == null)
            {
                foreach (var spot in _spots)
                    if (spot != null && spot.target == MenuTarget.Music)
                        foreach (var child in spot.GetComponentsInChildren<Transform>(true))
                            if (child.name == "PlayLed") _playLed = child.gameObject;
                if (_playLed == null) return;
            }
            bool on = MusicPlayer.Running && MusicPlayer.Instance.IsPlaying;
            if (_playLed.activeSelf != on) _playLed.SetActive(on);
        }

        /// <summary>Index of the object under the mouse, or -1.</summary>
        int HoveredSpot()
        {
            var cam = Camera.main;
            var mouse = Mouse.current;
            if (cam == null || mouse == null) return -1;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (!Physics.Raycast(ray, out var hit, 100f, ~0, QueryTriggerInteraction.Collide)) return -1;
            var spot = hit.collider.GetComponentInParent<MenuHotspot>();
            return spot != null ? _spots.IndexOf(spot) : -1;
        }

        // ---- drawing

        void OnGUI()
        {
            var t = UiTheme.T;
            float w = Screen.width, h = Screen.height;

            if (_screen == MenuScreen.Hangar)
            {
                if (_hangar.Draw("АНГАР", "сборка сохраняется и используется во всех задачах",
                        ("↑↓", "слот"), ("←→", "вариант"), (ControlInput.Key("Esc", "B"), "назад")) == 2)
                    BackToBench();
                return;
            }
            if (_screen == MenuScreen.Settings)
            {
                UiTheme.Fill(new Rect(0, 0, w, h), UiTheme.Scrim);
                _settings.Draw(new Rect(0, 0, w, h));
                return;
            }
            if (_screen == MenuScreen.Music)
            {
                UiTheme.Fill(new Rect(0, 0, w, h), UiTheme.Scrim);
                _music.Draw(new Rect(0, 0, w, h));
                return;
            }

            DrawBenchOverlay();

            if (_screen == MenuScreen.Campaign) DrawCampaign();
            else if (_screen == MenuScreen.Log) DrawLog();
        }

        /// <summary>Outlines every object on the bench and draws the status line.</summary>
        void DrawBenchOverlay()
        {
            var t = UiTheme.T;
            float w = Screen.width, h = Screen.height;
            var cam = Camera.main;

            // Wordmark, small, in the corner: the bench itself carries the screen.
            UiTheme.Text(new Rect(UiTheme.Px(UiTheme.Margin), UiTheme.Px(44f), UiTheme.Px(520f), UiTheme.Px(24f)),
                "FPV · УДАРНЫЙ КОМПЛЕКС", t.caption, UiTheme.Accent);
            UiTheme.Text(new Rect(UiTheme.Px(UiTheme.Margin), UiTheme.Px(66f), UiTheme.Px(520f), UiTheme.Px(52f)),
                "MODERN DRONE", t.title, UiTheme.TextPrimary);

            bool bench = _screen == MenuScreen.Bench;
            if (cam != null)
                for (int i = 0; i < _spots.Count; i++)
                {
                    var spot = _spots[i];
                    if (spot == null) continue;
                    var r = ScreenRect(cam, spot.WorldBounds);
                    if (r.width <= 1f || r.height <= 1f) continue;
                    bool current = bench && i == _spot;
                    Brackets(r, current);
                    if (current)
                    {
                        float lw = UiTheme.Width(spot.label, t.caption) + UiTheme.Px(UiTheme.S4);
                        float ch = UiTheme.Px(24f), gap = UiTheme.Px(UiTheme.S2);
                        // Under the object by default, above it for the ones lying at the front of the bench: the
                        // status line owns the bottom of the screen, and a label dropped into it reads as two
                        // captions on top of each other.
                        float cy = r.yMax + gap;
                        if (cy + ch > h - UiTheme.Px(104f) - UiTheme.Px(UiTheme.S3)) cy = r.y - ch - gap;
                        var chip = new Rect(r.x, cy, lw, ch);
                        UiTheme.Fill(chip, UiTheme.Accent);
                        UiTheme.Text(UiTheme.Inset(chip, UiTheme.Px(UiTheme.S2), 0f), spot.label, t.caption, UiTheme.OnAccent);
                    }
                }

            // Status line: what the selected object opens, with the numbers that matter for it.
            var bar = new Rect(UiTheme.Px(UiTheme.Margin), h - UiTheme.Px(104f), w - 2f * UiTheme.Px(UiTheme.Margin), UiTheme.Px(72f));
            UiTheme.Fill(new Rect(bar.x, bar.y - UiTheme.Px(UiTheme.S3), bar.width, 1f), UiTheme.Border);
            var target = _spots.Count > 0 && _spot < _spots.Count && _spots[_spot] != null ? _spots[_spot].target : MenuTarget.Campaign;
            var (kind, name, values) = StatusFor(target);
            UiTheme.Text(new Rect(bar.x, bar.y, UiTheme.Px(360f), UiTheme.Px(22f)), kind, t.caption, UiTheme.Accent);
            UiTheme.TextFit(new Rect(bar.x, bar.y + UiTheme.Px(22f), UiTheme.Px(360f), UiTheme.Px(40f)), name, t.heading, UiTheme.TextPrimary);
            float x = bar.x + UiTheme.Px(400f), colW = UiTheme.Px(260f);
            foreach (var (label, value, good) in values)
            {
                UiTheme.Text(new Rect(x, bar.y, colW, UiTheme.Px(22f)), label, t.caption, UiTheme.TextSecondary);
                UiTheme.Text(new Rect(x, bar.y + UiTheme.Px(24f), colW, UiTheme.Px(28f)), value, t.label, good ? UiTheme.Success : UiTheme.TextPrimary);
                x += colW;
            }
            if (bench)
                UiTheme.Prompts(new Rect(bar.xMax - UiTheme.Px(520f), bar.y + UiTheme.Px(20f), UiTheme.Px(520f), UiTheme.Px(36f)), false,
                    ("←→", "предмет"), (ControlInput.Key("Enter", "A"), "открыть"));
        }

        (string kind, string name, (string label, string value, bool good)[] values) StatusFor(MenuTarget target)
        {
            int done = DoneCount(), n = missionScenes.Length;
            switch (target)
            {
                case MenuTarget.Hangar:
                    return ("АНГАР", SavedDrone(), new[]
                    {
                        ("БОЕВАЯ ЧАСТЬ", SavedWarhead(), false),
                        ("СОСТОЯНИЕ", "готов к вылету", true),
                    });
                case MenuTarget.Range:
                    return ("ПОЛИГОН", "СВОБОДНЫЙ ПОЛЁТ", new[]
                    {
                        ("МИШЕНИ", "техника и строения", false),
                        ("ОГРАНИЧЕНИЙ", "нет", true),
                    });
                case MenuTarget.Controls:
                    return ("УПРАВЛЕНИЕ", DeviceSummary(), new[]
                    {
                        ("РЕЙТЫ", $"{ControlSettings.Current.rollRates.MaxRateDeg:0} °/с", false),
                        ("РЕЖИМ", ControlSettings.Current.startMode == FlightMode.Acro ? "акро" : "угол", false),
                    });
                case MenuTarget.Settings:
                    return ("НАСТРОЙКИ", "ГРАФИКА · ЗВУК · OSD", new[]
                    {
                        ("ПРОФИЛЬ OSD", ControlSettings.Current.osd.ProfileName(ControlSettings.Current.osd.profile), false),
                        ("КАДРЫ", ControlSettings.Current.vSync ? "вертикальная синхронизация" : "без синхронизации", false),
                    });
                case MenuTarget.Log:
                    return ("ЖУРНАЛ", "ВЫЛЕТЫ И РЕКОРДЫ", new[]
                    {
                        ("ПОПЫТОК", Attempts().ToString(), false),
                        ("ЛУЧШИЙ СЧЁТ", BestScore().ToString(), BestScore() > 0),
                    });
                case MenuTarget.Music:
                {
                    var radio = MusicPlayer.Instance;
                    var track = radio.CurrentTrack;
                    int songs = radio.Tracks.Count;
                    return ("РАДИО", songs > 0 && radio.PlaylistTitle.Length > 0 ? radio.PlaylistTitle : "СВОЙ ПЛЕЙЛИСТ", new[]
                    {
                        ("ИГРАЕТ", track != null ? track.title : radio.IsActive ? "загрузка…" : "тишина", radio.IsPlaying),
                        ("ПЕСЕН", songs > 0 ? songs.ToString() : "ссылки нет", false),
                    });
                }
                case MenuTarget.Quit:
                    return ("ВЫХОД", "ЗАВЕРШИТЬ РАБОТУ", new[]
                    {
                        ("СБОРКА", "сохранена", true),
                        ("ПРОГРЕСС", "сохранён", true),
                    });
                default:
                    return ("КАМПАНИЯ", missionNames[Mathf.Clamp(_mission, 0, missionNames.Length - 1)], new[]
                    {
                        ("ЗАДАЧА", $"{Mathf.Clamp(_mission, 0, n - 1) + 1:00} из {n:00}", false),
                        ("ВЫПОЛНЕНО", $"{done} из {n}", done > 0),
                    });
            }
        }

        /// <summary>Corner brackets plus a dot: every interactive object carries them, the selected one brightly.</summary>
        static void Brackets(Rect r, bool current)
        {
            var c = current ? UiTheme.Accent : new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.42f);
            float len = Mathf.Min(UiTheme.Px(22f), Mathf.Min(r.width, r.height) * 0.4f), th = UiTheme.Hair(current ? 2f : 1f);
            UiTheme.Fill(new Rect(r.x, r.y, len, th), c);
            UiTheme.Fill(new Rect(r.x, r.y, th, len), c);
            UiTheme.Fill(new Rect(r.xMax - len, r.y, len, th), c);
            UiTheme.Fill(new Rect(r.xMax - th, r.y, th, len), c);
            UiTheme.Fill(new Rect(r.x, r.yMax - th, len, th), c);
            UiTheme.Fill(new Rect(r.x, r.yMax - len, th, len), c);
            UiTheme.Fill(new Rect(r.xMax - len, r.yMax - th, len, th), c);
            UiTheme.Fill(new Rect(r.xMax - th, r.yMax - len, th, len), c);
            if (current) UiTheme.Fill(r, new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.07f));
        }

        /// <summary>Screen-space box of a world bounds, in GUI coordinates.</summary>
        static Rect ScreenRect(Camera cam, Bounds b)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
                var p = cam.WorldToScreenPoint(corner);
                if (p.z <= 0f) continue;
                float x = p.x, y = Screen.height - p.y;
                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }
            if (minX > maxX || minY > maxY) return new Rect(0, 0, 0, 0);
            float pad = UiTheme.Px(10f);
            return new Rect(minX - pad, minY - pad, maxX - minX + 2f * pad, maxY - minY + 2f * pad);
        }

        // ---- campaign over the bench

        void DrawCampaign()
        {
            var t = UiTheme.T;
            float w = Screen.width, h = Screen.height;
            UiTheme.Fill(new Rect(0, 0, w, h), UiTheme.Scrim);

            float m = UiTheme.Px(UiTheme.Margin);
            var panel = new Rect(m, m, w - 2f * m, h - 2f * m);
            UiTheme.Panel(panel);
            var inner = UiTheme.Inset(panel, UiTheme.Px(32f), UiTheme.Px(UiTheme.S5));

            int n = missionScenes.Length, done = DoneCount();
            var header = new Rect(inner.x, inner.y, inner.width, UiTheme.Px(44f));
            UiTheme.Text(header, "КАМПАНИЯ", t.title, UiTheme.TextPrimary);
            float segW = UiTheme.Px(220f);
            UiTheme.Segments(new Rect(header.xMax - segW, header.center.y - UiTheme.Px(4f), segW, UiTheme.Px(8f)), n, done, UiTheme.Success);
            UiTheme.Text(new Rect(header.x, header.y, header.width - segW - UiTheme.Px(UiTheme.S4), header.height),
                $"выполнено {done} из {n}", t.captionRight, UiTheme.TextSecondary);

            float briefW = Mathf.Clamp(inner.width * 0.34f, UiTheme.Px(420f), UiTheme.Px(560f));
            var grid = new Rect(inner.x, header.yMax + UiTheme.Px(UiTheme.S4), inner.width - briefW - UiTheme.Px(UiTheme.S5),
                inner.yMax - header.yMax - UiTheme.Px(UiTheme.S4) - UiTheme.Px(48f));
            float gap = UiTheme.Px(UiTheme.S3);
            int rows = Mathf.CeilToInt(n / (float)GridColumns);
            float cw = (grid.width - (GridColumns - 1) * gap) / GridColumns;
            float cardH = Mathf.Min(UiTheme.Px(132f), (grid.height - (rows - 1) * gap) / rows);

            for (int i = 0; i < n; i++)
            {
                var r = new Rect(grid.x + (i % GridColumns) * (cw + gap), grid.y + (i / GridColumns) * (cardH + gap), cw, cardH);
                bool sel = i == _mission;
                var state = UiTheme.StateOf(r, sel, true);
                UiTheme.Item(r, state, raised: true, slideId: 0x6d1);
                var p = Progress(i);
                var cell = UiTheme.Inset(r, UiTheme.Px(18f), UiTheme.Px(12f));
                var top = new Rect(cell.x, cell.y, cell.width, UiTheme.Px(22f));
                UiTheme.Text(top, $"{i + 1:00}", t.caption, sel ? UiTheme.Accent : UiTheme.TextSecondary);
                bool attempted = p != null && p.attempts > 0;
                if (attempted)
                {
                    string status = Completed(i) ? "выполнена" : "не выполнена";
                    Color sc = Completed(i) ? UiTheme.Success : UiTheme.Warning;
                    float sw = UiTheme.Width(status, t.caption);
                    UiTheme.Text(top, status, t.captionRight, sc);
                    UiTheme.Marker(new Rect(top.xMax - sw - UiTheme.Px(18f), top.y, UiTheme.Px(10f), top.height), sc, Completed(i));
                }
                UiTheme.TextFit(new Rect(cell.x, cell.y + UiTheme.Px(26f), cell.width, UiTheme.Px(36f)), missionNames[i], t.heading,
                    state == UiState.Normal ? UiTheme.TextBody : UiTheme.TextPrimary);
                UiTheme.Text(new Rect(cell.x, cell.yMax - UiTheme.Px(22f), cell.width, UiTheme.Px(22f)),
                    attempted ? $"лучший {p.bestScore} · попыток {p.attempts}" : "не начата", t.caption, UiTheme.TextSecondary);

                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition))
                {
                    if (i == _mission && Event.current.clickCount > 1) Launch();
                    _mission = i;
                    Event.current.Use();
                }
            }

            DrawBriefing(new Rect(inner.xMax - briefW, grid.y, briefW, grid.height));

            if (UiTheme.Prompts(new Rect(inner.x, inner.yMax - UiTheme.Px(36f), inner.width, UiTheme.Px(36f)), false,
                    ("←→↑↓", "задача"), (ControlInput.Key("Enter", "A"), "вылет"), (ControlInput.Key("Esc", "B"), "на верстак")) == 2)
                BackToBench();
        }

        void DrawBriefing(Rect r)
        {
            var t = UiTheme.T;
            UiTheme.Fill(r, UiTheme.SurfaceRaised);
            var inner = UiTheme.Inset(r, UiTheme.Px(24f), UiTheme.Px(UiTheme.S5));
            int i = Mathf.Clamp(_mission, 0, missionNames.Length - 1);
            float y = inner.y;
            UiTheme.Text(new Rect(inner.x, y, inner.width, UiTheme.Px(24f)), $"ЗАДАЧА {i + 1:00}", t.caption, UiTheme.Accent);
            y += UiTheme.Px(28f);
            float th = t.titleWrap.CalcHeight(new GUIContent(missionNames[i]), inner.width);
            UiTheme.Text(new Rect(inner.x, y, inner.width, th), missionNames[i], t.titleWrap, UiTheme.TextPrimary);
            y += th + UiTheme.Px(UiTheme.S3);

            var button = new Rect(inner.x, inner.yMax - UiTheme.Px(56f), inner.width, UiTheme.Px(56f));
            string briefing = i < missionBriefings.Length ? missionBriefings[i] : "";
            UiTheme.TextBlockFit(new Rect(inner.x, y, inner.width, button.y - y - UiTheme.Px(UiTheme.S5)), briefing, t.body, UiTheme.TextBody);
            if (UiTheme.Button(button, "К ВЫЛЕТУ", true, true, ControlInput.Key("Enter", "A"))) Launch();
        }

        // ---- log book over the bench

        void DrawLog()
        {
            var t = UiTheme.T;
            float w = Screen.width, h = Screen.height;
            UiTheme.Fill(new Rect(0, 0, w, h), UiTheme.Scrim);
            float pw = Mathf.Min(w * 0.6f, UiTheme.Px(900f));
            var panel = new Rect((w - pw) * 0.5f, UiTheme.Px(UiTheme.Margin), pw, h - 2f * UiTheme.Px(UiTheme.Margin));
            UiTheme.Panel(panel);
            var inner = UiTheme.Inset(panel, UiTheme.Px(32f), UiTheme.Px(UiTheme.S5));

            UiTheme.Text(new Rect(inner.x, inner.y, inner.width, UiTheme.Px(44f)), "ЖУРНАЛ ВЫЛЕТОВ", t.title, UiTheme.TextPrimary);
            float y = inner.y + UiTheme.Px(60f), rowH = UiTheme.Px(40f);
            for (int i = 0; i < missionScenes.Length; i++)
            {
                var p = Progress(i);
                var row = new Rect(inner.x, y + i * rowH, inner.width, rowH);
                UiTheme.Fill(new Rect(row.x, row.yMax - 1f, row.width, 1f), UiTheme.Border);
                UiTheme.Text(new Rect(row.x, row.y, UiTheme.Px(40f), rowH), $"{i + 1:00}", t.caption, UiTheme.TextSecondary);
                UiTheme.TextFit(new Rect(row.x + UiTheme.Px(48f), row.y, row.width * 0.5f, rowH), missionNames[i], t.label, UiTheme.TextBody);
                string note = p == null || p.attempts == 0 ? "не начата" : $"лучший {p.bestScore} · попыток {p.attempts}";
                UiTheme.Text(new Rect(row.x, row.y, row.width - UiTheme.Px(120f), rowH), note, t.captionRight, UiTheme.TextSecondary);
                var sc = Completed(i) ? UiTheme.Success : p != null && p.attempts > 0 ? UiTheme.Warning : UiTheme.TextDisabled;
                UiTheme.Marker(new Rect(row.xMax - UiTheme.Px(100f), row.y, UiTheme.Px(10f), rowH), sc, Completed(i));
                UiTheme.Text(new Rect(row.xMax - UiTheme.Px(84f), row.y, UiTheme.Px(84f), rowH),
                    Completed(i) ? "готово" : p != null && p.attempts > 0 ? "в работе" : "—", t.caption, sc);
            }

            if (UiTheme.Prompts(new Rect(inner.x, inner.yMax - UiTheme.Px(36f), inner.width, UiTheme.Px(36f)), false,
                    (ControlInput.Key("Esc", "B"), "на верстак")) == 0)
                BackToBench();
        }

        static string DeviceSummary()
        {
            var js = ControlInput.PreferredJoystick;
            var gp = UnityEngine.InputSystem.Gamepad.current;
            return ControlSettings.Current.device switch
            {
                ControlDevice.Joystick => "аппаратура",
                ControlDevice.Gamepad => "геймпад",
                ControlDevice.KeyboardMouse => "клавиатура + мышь",
                _ => js != null ? $"авто · {js.displayName}" : gp != null ? $"авто · {gp.displayName}" : "авто · клавиатура"
            };
        }
    }
}

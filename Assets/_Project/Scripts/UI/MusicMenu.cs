using System.Collections.Generic;
using ModernDrone.Core;
using ModernDrone.Drone;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ModernDrone.UI
{
    /// <summary>
    /// The radio screen, laid out like the receiver it stands for: the dial and its controls on the left, the songs
    /// on the right, and everything that is set once (the link, the tools, the cache) on a second tab out of the way.
    /// Plain class hosted by the main menu and the pause menu, like <see cref="SettingsMenu"/>.
    /// </summary>
    public sealed class MusicMenu
    {
        const int MaxUrlLength = 300;
        const int ShownUrlLength = 34;

        enum Tab { Air, Setup }

        static readonly string[] TabNames = { "ЭФИР", "НАСТРОЙКА" };

        readonly MenuGui _gui;
        readonly List<MenuRow> _setup = new List<MenuRow>();
        Tab _tab;
        int _song, _setupRow, _first, _version = -1;

        public bool Closed { get; private set; }

        public MusicMenu(MenuGui gui) => _gui = gui;

        static MusicPlayer P => MusicPlayer.Instance;

        public void Open()
        {
            Closed = false;
            _tab = Tab.Air;
            _setupRow = 0;
            _song = Mathf.Max(0, P.CurrentIndex);
            _first = 0;
            BuildSetupRows();
        }

        public void Update()
        {
            if (_version != P.TracksVersion) BuildSetupRows();
            var nav = _gui.ReadNav();
            // While a text field is being typed into, keys belong to the field (Esc only ends the edit).
            if (MenuRow.Editing != null) return;
            if (nav.back)
            {
                Close();
                return;
            }
            if (nav.tabPrev || nav.tabNext)
            {
                _tab = _tab == Tab.Air ? Tab.Setup : Tab.Air;
                return;
            }
            if (_tab == Tab.Setup)
            {
                MenuGui.Navigate(_setup, ref _setupRow, nav);
                return;
            }

            int count = P.Tracks.Count;
            if (count > 0)
            {
                if (nav.up) _song = (_song + count - 1) % count;
                if (nav.down) _song = (_song + 1) % count;
                if (nav.confirm) P.Play(_song);
            }
            if (nav.left) P.Volume -= 0.05f;
            if (nav.right) P.Volume += 0.05f;
            // Space is the one key the row menus leave free, and it is where a hand looks for play/pause.
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            if ((kb != null && kb.spaceKey.wasPressedThisFrame) || (gp != null && gp.buttonNorth.wasPressedThisFrame))
                P.TogglePause();
        }

        void Close()
        {
            P.Save();
            Closed = true;
        }

        /// <summary>The second tab: what is set once and then left alone.</summary>
        void BuildSetupRows()
        {
            _version = P.TracksVersion;
            _setup.Clear();
            _setup.Add(MenuRow.Header("Список"));
            _setup.Add(MenuRow.Button("Вставить ссылку и загрузить", () =>
            {
                P.Url = GUIUtility.systemCopyBuffer.Trim();
                P.LoadPlaylist(P.Url);
                _tab = Tab.Air;
            }));
            var url = MenuRow.Text("Ссылка", () => P.Url, v => P.Url = v, MaxUrlLength, AcceptUrlChar);
            var editable = url.Value;
            url.Value = () => Tail(editable());
            _setup.Add(url);
            _setup.Add(MenuRow.Button("Загрузить", () => P.LoadPlaylist(P.Url), () => P.IsListing ? "читаю…" : ""));
            _setup.Add(MenuRow.Button("Микс от песни", P.LoadMix));

            _setup.Add(MenuRow.Header("Хранение"));
            _setup.Add(MenuRow.Toggle("Хранить песни на диске", () => P.KeepOnDisk, v => P.KeepOnDisk = v));
            _setup[_setup.Count - 1].Note = "Выключено — песня играет прямо из сети, на диске ничего не остаётся. Включено — сначала скачивается, зато потом играет без интернета.";
            _setup.Add(MenuRow.Button("Очистить кэш", P.ClearCache, () => $"{P.CacheBytes() / (1024 * 1024)} МБ"));

            _setup.Add(MenuRow.Header("Инструменты"));
            _setup.Add(MenuRow.Text("Путь к yt-dlp", () => P.YtDlpPath, v => P.YtDlpPath = v, 260, c => c));
            _setup[_setup.Count - 1].Note = "Пусто — берётся тот, что идёт с игрой (StreamingAssets/Tools).";
        }

        static char AcceptUrlChar(char c) => c > ' ' && c < 127 ? c : '\0';

        static string Tail(string text) => text.Length <= ShownUrlLength ? text : "…" + text.Substring(text.Length - ShownUrlLength);

        static string Clock(float seconds)
        {
            if (seconds <= 0f) return "0:00";
            int s = Mathf.FloorToInt(seconds);
            return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
        }

        public void Draw(Rect screen)
        {
            var t = UiTheme.T;
            float width = Mathf.Min(screen.width - 2f * UiTheme.Px(UiTheme.Margin), UiTheme.Px(1320f));
            var panel = new Rect(screen.center.x - width * 0.5f, screen.y + UiTheme.Px(UiTheme.S7), width, screen.height - 2f * UiTheme.Px(UiTheme.S7));
            UiTheme.Panel(panel);
            var inner = UiTheme.Inset(panel, UiTheme.Px(40f), UiTheme.Px(UiTheme.S6));

            var header = new Rect(inner.x, inner.y, inner.width, UiTheme.Px(56f));
            UiTheme.Text(header, "РАДИО", t.title, UiTheme.TextPrimary);
            string list = string.IsNullOrEmpty(P.PlaylistTitle) ? "список не загружен" : P.PlaylistTitle;
            UiTheme.Text(header, list, t.captionRight, UiTheme.TextSecondary);

            var tabs = new Rect(inner.x, header.yMax + UiTheme.Px(UiTheme.S3), inner.width, UiTheme.Px(40f));
            _tab = (Tab)UiTheme.Tabs(tabs, TabNames, (int)_tab, "Q", "E", 9301);

            var prompts = new Rect(inner.x, inner.yMax - UiTheme.Px(36f), inner.width, UiTheme.Px(36f));
            var body = new Rect(inner.x, tabs.yMax + UiTheme.Px(UiTheme.S5), inner.width,
                prompts.y - tabs.yMax - 2f * UiTheme.Px(UiTheme.S5));

            if (_tab == Tab.Air) DrawAir(body);
            else DrawSetup(body);

            int hit = _tab == Tab.Air
                ? UiTheme.Prompts(prompts, false, ("↑↓", "песня"), (ControlInput.Key("Enter", "A"), "играть"),
                    (ControlInput.Key("Space", "Y"), "пауза"), ("←→", "громкость"), ("Q/E", "вкладка"),
                    (ControlInput.Key("Esc", "B"), "назад"))
                : UiTheme.Prompts(prompts, false, ("↑↓", "пункт"), ("←→", "значение"),
                    (ControlInput.Key("Enter", "A"), "выбрать"), ("Ctrl+V", "вставить в поле"), ("Q/E", "вкладка"),
                    (ControlInput.Key("Esc", "B"), "назад"));
            if (hit == 5) Close();
            if (hit == 4) _tab = _tab == Tab.Air ? Tab.Setup : Tab.Air;
        }

        // ---------------------------------------------------------------- the dial and the songs

        void DrawAir(Rect body)
        {
            float deckWidth = Mathf.Max(UiTheme.Px(380f), body.width * 0.40f);
            var deck = new Rect(body.x, body.y, deckWidth, body.height);
            var list = new Rect(deck.xMax + UiTheme.Px(UiTheme.S5), body.y,
                body.width - deckWidth - UiTheme.Px(UiTheme.S5), body.height);
            DrawDeck(deck);
            DrawSongs(list);
        }

        /// <summary>Left-hand side: what is playing, how far in, and the controls that touch it.</summary>
        void DrawDeck(Rect r)
        {
            var t = UiTheme.T;
            UiTheme.Fill(r, UiTheme.Surface);
            UiTheme.Frame(r, UiTheme.Border);
            var in_ = UiTheme.Inset(r, UiTheme.Px(UiTheme.S5), UiTheme.Px(UiTheme.S5));
            var track = P.CurrentTrack;

            var caption = new Rect(in_.x, in_.y, in_.width, UiTheme.Px(22f));
            UiTheme.Text(caption, P.IsPlaying ? "В ЭФИРЕ" : P.IsActive ? "ПАУЗА" : "ЭФИР МОЛЧИТ", t.caption,
                P.IsPlaying ? UiTheme.Accent : UiTheme.TextSecondary);
            if (track != null)
                UiTheme.Text(caption, $"{P.CurrentIndex + 1:00} / {P.Tracks.Count:00}", t.captionRight, UiTheme.TextSecondary);

            var title = new Rect(in_.x, caption.yMax + UiTheme.Px(UiTheme.S2), in_.width, UiTheme.Px(84f));
            UiTheme.TextBlockFit(title, track != null ? track.title : "— — —", t.heading,
                track != null ? UiTheme.TextPrimary : UiTheme.TextDisabled);

            // the dial: the song's length as a scale, the needle where playback has got to
            var dial = new Rect(in_.x, title.yMax + UiTheme.Px(UiTheme.S4), in_.width, UiTheme.Px(34f));
            float length = track != null ? track.duration : 0f;
            float part = length > 1f ? Mathf.Clamp01(P.Elapsed / length) : 0f;
            var line = new Rect(dial.x, dial.y + dial.height - UiTheme.Hair(2f), dial.width, UiTheme.Hair(2f));
            UiTheme.Fill(line, UiTheme.Border);
            for (int i = 0; i <= 10; i++)
            {
                float x = dial.x + dial.width * i / 10f;
                float h = UiTheme.Px(i % 5 == 0 ? 14f : 8f);
                UiTheme.Fill(new Rect(x, line.y - h, UiTheme.Hair(1f), h), UiTheme.Border);
            }
            if (P.IsActive)
            {
                UiTheme.Fill(new Rect(dial.x, line.y, dial.width * part, line.height), UiTheme.Accent);
                UiTheme.Fill(new Rect(dial.x + dial.width * part - UiTheme.Hair(1.5f), dial.y + UiTheme.Px(6f),
                    UiTheme.Hair(3f), dial.height - UiTheme.Px(6f)), UiTheme.Danger);
            }
            var times = new Rect(in_.x, dial.yMax + UiTheme.Px(2f), in_.width, UiTheme.Px(22f));
            UiTheme.Text(times, P.IsActive ? Clock(P.Elapsed) : "0:00", t.caption, UiTheme.TextSecondary);
            UiTheme.Text(times, track != null ? track.DurationText : "", t.captionRight, UiTheme.TextSecondary);

            // transport, in the order the buttons sit on a set
            var bar = new Rect(in_.x, times.yMax + UiTheme.Px(UiTheme.S4), in_.width, UiTheme.Px(52f));
            float gap = UiTheme.Px(UiTheme.S3);
            float small = (bar.width - 2f * gap) * 0.22f;
            float big = bar.width - 2f * gap - 2f * small;
            var back = new Rect(bar.x, bar.y, small, bar.height);
            var play = new Rect(back.xMax + gap, bar.y, big, bar.height);
            var fwd = new Rect(play.xMax + gap, bar.y, small, bar.height);
            if (UiTheme.Button(back, "◀◀", false, false)) P.Step(-1);
            if (UiTheme.Button(play, P.IsPlaying ? "ПАУЗА" : "ИГРАТЬ", P.IsPlaying, false)) P.TogglePause();
            if (UiTheme.Button(fwd, "▶▶", false, false)) P.Step(1);

            var stop = new Rect(in_.x, bar.yMax + gap, in_.width, UiTheme.Px(40f));
            if (UiTheme.Button(stop, "СТОП", false, false)) P.Stop();

            // volume as a row of segments: click or drag anywhere on it
            var vol = new Rect(in_.x, stop.yMax + UiTheme.Px(UiTheme.S4), in_.width, UiTheme.Px(26f));
            UiTheme.Text(vol, "ГРОМКОСТЬ", t.caption, UiTheme.TextSecondary);
            UiTheme.Text(vol, $"{Mathf.RoundToInt(P.Volume * 100f)}%", t.captionRight, UiTheme.TextBody);
            var bars = new Rect(in_.x, vol.yMax + UiTheme.Px(2f), in_.width, UiTheme.Px(14f));
            UiTheme.Segments(bars, 24, Mathf.RoundToInt(P.Volume * 24f), UiTheme.Accent);
            var e = Event.current;
            if (e.type == EventType.MouseDown || (e.type == EventType.MouseDrag && e.button == 0))
                if (bars.Contains(e.mousePosition))
                {
                    P.Volume = Mathf.Clamp01((e.mousePosition.x - bars.x) / bars.width);
                    e.Use();
                }

            var shuffle = new Rect(in_.x, bars.yMax + UiTheme.Px(UiTheme.S4), in_.width, UiTheme.Px(34f));
            if (UiTheme.Button(shuffle, P.Shuffle ? "ПЕРЕМЕШАТЬ · ВКЛ" : "ПЕРЕМЕШАТЬ · ВЫКЛ", false, false))
                P.Shuffle = !P.Shuffle;

            if (!string.IsNullOrEmpty(P.Status))
            {
                var note = new Rect(in_.x, in_.yMax - UiTheme.Px(54f), in_.width, UiTheme.Px(54f));
                UiTheme.Fill(new Rect(note.x, note.y, note.width, 1f), UiTheme.Border);
                UiTheme.TextBlockFit(new Rect(note.x, note.y + UiTheme.Px(UiTheme.S2), note.width, note.height - UiTheme.Px(UiTheme.S2)),
                    P.Status, t.caption, UiTheme.TextBody);
            }
        }

        /// <summary>Right-hand side: the songs, the one playing marked, the one under the cursor ready to start.</summary>
        void DrawSongs(Rect r)
        {
            var t = UiTheme.T;
            var tracks = P.Tracks;
            UiTheme.Fill(r, UiTheme.Surface);
            UiTheme.Frame(r, UiTheme.Border);
            var in_ = UiTheme.Inset(r, UiTheme.Px(UiTheme.S4), UiTheme.Px(UiTheme.S4));

            var head = new Rect(in_.x, in_.y, in_.width, UiTheme.Px(22f));
            UiTheme.Text(head, tracks.Count > 0 ? $"ПЕСЕН: {tracks.Count}" : "СПИСОК ПУСТ", t.caption, UiTheme.TextSecondary);

            var area = new Rect(in_.x, head.yMax + UiTheme.Px(UiTheme.S3), in_.width, in_.yMax - head.yMax - UiTheme.Px(UiTheme.S3));
            if (tracks.Count == 0)
            {
                UiTheme.TextBlockFit(new Rect(area.x, area.y, area.width, UiTheme.Px(60f)),
                    "Вставьте ссылку на плейлист YouTube на вкладке НАСТРОЙКА — список соберётся сам.",
                    t.body, UiTheme.TextBody);
                if (UiTheme.Button(new Rect(area.x, area.y + UiTheme.Px(70f), UiTheme.Px(220f), UiTheme.Px(40f)),
                        "К НАСТРОЙКЕ", true, false)) _tab = Tab.Setup;
                return;
            }

            float row = UiTheme.Px(36f);
            int visible = Mathf.Max(1, Mathf.FloorToInt(area.height / row));
            var scroll = new Rect(area.xMax - UiTheme.Hair(3f), area.y, UiTheme.Hair(3f), area.height);
            var rows = new Rect(area.x, area.y, area.width - UiTheme.Px(UiTheme.S3), visible * row);

            var e = Event.current;
            if (e.type == EventType.ScrollWheel && area.Contains(e.mousePosition))
            {
                _first += (int)Mathf.Sign(e.delta.y) * 3;
                e.Use();
            }
            _song = Mathf.Clamp(_song, 0, tracks.Count - 1);
            _first = Mathf.Clamp(_first, 0, Mathf.Max(0, tracks.Count - visible));
            if (_song < _first) _first = _song;                                  // keep the chosen song on screen
            if (_song >= _first + visible) _first = _song - visible + 1;

            for (int i = 0; i < visible && _first + i < tracks.Count; i++)
            {
                int index = _first + i;
                var line = new Rect(rows.x, rows.y + i * row, rows.width, row - UiTheme.Hair(2f));
                bool playing = P.CurrentIndex == index;
                var state = UiTheme.StateOf(line, index == _song, true);
                UiTheme.Item(line, state, false, index == _song ? 9302 : 0);
                var cell = UiTheme.Inset(line, UiTheme.Px(UiTheme.S3), 0f);

                float numberWidth = UiTheme.Px(34f), timeWidth = UiTheme.Px(54f);
                UiTheme.Text(new Rect(cell.x, cell.y, numberWidth, cell.height), $"{index + 1:00}", t.caption,
                    playing ? UiTheme.Accent : UiTheme.TextDisabled);
                var name = new Rect(cell.x + numberWidth, cell.y, cell.width - numberWidth - timeWidth, cell.height);
                UiTheme.Text(name, tracks[index].title, playing ? t.labelBold : t.label,
                    playing ? UiTheme.Accent : UiTheme.LabelColor(state));
                UiTheme.Text(new Rect(cell.xMax - timeWidth, cell.y, timeWidth, cell.height),
                    playing && P.IsPlaying ? "▶" : tracks[index].DurationText, t.captionRight,
                    playing ? UiTheme.Accent : UiTheme.TextSecondary);

                if (UiTheme.Clicked(line))
                {
                    _song = index;
                    P.Play(index);
                }
            }
            UiTheme.ScrollBar(scroll, _first, visible, tracks.Count);
        }

        void DrawSetup(Rect body)
        {
            var t = UiTheme.T;
            var note = new Rect(body.x, body.yMax - UiTheme.Px(72f), body.width, UiTheme.Px(72f));
            // Rows reach into the panel padding so their text lines up with the title.
            float pad = UiTheme.Px(UiTheme.S5);
            var rows = new Rect(body.x - pad, body.y, body.width + 2f * pad, note.y - body.y - UiTheme.Px(UiTheme.S4));
            _gui.DrawRows(rows, _setup, ref _setupRow);

            UiTheme.Fill(new Rect(note.x, note.y, note.width, 1f), UiTheme.Border);
            string text = _setupRow >= 0 && _setupRow < _setup.Count && !string.IsNullOrEmpty(_setup[_setupRow].Note)
                ? _setup[_setupRow].Note
                : P.Status;
            if (!string.IsNullOrEmpty(text))
                UiTheme.TextBlockFit(new Rect(note.x, note.y + UiTheme.Px(UiTheme.S3), note.width, note.height - UiTheme.Px(UiTheme.S3)),
                    text, t.body, UiTheme.TextBody);
        }
    }
}

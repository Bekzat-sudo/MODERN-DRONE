using ModernDrone.Core;
using ModernDrone.Drone;
using UnityEngine;

namespace ModernDrone.UI
{
    /// <summary>
    /// Layout editor for the flight OSD, built like Betaflight Configurator's OSD tab: a list of elements with a
    /// checkbox on the left, a live preview of the video frame in the middle where an element is dragged onto the
    /// character grid (30 x 16, the analog PAL grid the OSD is drawn on), and the selected element's properties on the
    /// right (cell, colour, size, blinking). Three profiles, as Betaflight has
    /// (betaflight.com/docs/wiki/configurator/osd-tab, betaflight.com/docs/development/OSD-Profiles).
    /// Everything works with the mouse and from the keyboard / gamepad.
    /// </summary>
    public sealed class OsdEditor
    {
        static readonly (OsdItem item, string label, string sample)[] Items =
        {
            (OsdItem.FlightMode, "Режим полёта", "AIR"),
            (OsdItem.InputSource, "Устройство управления", "RC"),
            (OsdItem.Link, "Связь (LQ / видео)", "LQ 94  VID 88"),
            (OsdItem.Timer, "Время полёта", "02:41"),
            (OsdItem.Heading, "Курс", "NE 048"),
            (OsdItem.Voltage, "Напряжение", "22.4V 3.73"),
            (OsdItem.Current, "Ток", "38A"),
            (OsdItem.UsedMah, "Израсходовано", "780mAh"),
            (OsdItem.Throttle, "Газ", "THR 62"),
            (OsdItem.Speed, "Скорость", "84km/h"),
            (OsdItem.Altitude, "Высота", "128.0m"),
            (OsdItem.VerticalSpeed, "Вертикальная скорость", "+2.4m/s"),
            (OsdItem.HomeDistance, "До точки взлёта", "H 1240m"),
            (OsdItem.CraftName, "Позывной", ""),
        };

        readonly MenuGui _gui;
        int _sel;
        bool _move;
        bool _dragging;
        GUIStyle _glyph;
        int _glyphHeight;
        int _glyphSize;

        public bool Closed { get; private set; } = true;

        public OsdEditor(MenuGui gui) => _gui = gui;

        static OsdSettings Osd => ControlSettings.Current.osd;

        public void Open()
        {
            Closed = false;
            _move = false;
            _dragging = false;
            Osd.EnsureProfiles();
        }

        OsdEntry Selected => Osd.Entry(Items[Mathf.Clamp(_sel, 0, Items.Length - 1)].item);

        // ---------------------------------------------------------------- input

        public void Update()
        {
            if (Closed) return;
            var nav = _gui.ReadNav();
            var e = Selected;

            if (nav.tabPrev) Osd.SelectProfile((Osd.profile + Osd.ProfileCount - 1) % Osd.ProfileCount);
            if (nav.tabNext) Osd.SelectProfile((Osd.profile + 1) % Osd.ProfileCount);

            if (_move)
            {
                // Arrows nudge the element one cell at a time; Enter / Esc leave move mode.
                if (nav.left) Osd.Move(e.item, e.col - 1, e.row);
                if (nav.right) Osd.Move(e.item, e.col + 1, e.row);
                if (nav.up) Osd.Move(e.item, e.col, e.row - 1);
                if (nav.down) Osd.Move(e.item, e.col, e.row + 1);
                if (nav.confirm || nav.back) _move = false;
                if (nav.left || nav.right || nav.up || nav.down) ControlSettings.NotifyChanged();
                return;
            }

            if (nav.up) _sel = (_sel + Items.Length - 1) % Items.Length;
            if (nav.down) _sel = (_sel + 1) % Items.Length;
            if (nav.left || nav.right)
            {
                e.on = !e.on;
                ControlSettings.NotifyChanged();
            }
            if (nav.confirm)
            {
                if (!e.on) e.on = true;
                _move = true;
            }
            if (nav.back)
            {
                ControlSettings.Save();
                Closed = true;
            }
        }

        // ---------------------------------------------------------------- drawing

        public void Draw(Rect screen)
        {
            if (Closed) return;
            var t = UiTheme.T;
            var osd = Osd;
            osd.EnsureProfiles();

            float m = UiTheme.Px(UiTheme.S6);
            var panel = new Rect(screen.x + m, screen.y + m, screen.width - 2f * m, screen.height - 2f * m);
            UiTheme.Panel(panel);
            var inner = UiTheme.Inset(panel, UiTheme.Px(UiTheme.S6), UiTheme.Px(UiTheme.S5));

            // ---- header: title and the three profiles
            var header = new Rect(inner.x, inner.y, inner.width, UiTheme.Px(52f));
            UiTheme.Text(header, "РАСКЛАДКА OSD", t.title, UiTheme.TextPrimary);
            float chipW = UiTheme.Px(150f), chipH = UiTheme.Px(32f), gap = UiTheme.Px(UiTheme.S2);
            for (int i = 0; i < osd.ProfileCount; i++)
            {
                var r = new Rect(header.xMax - (osd.ProfileCount - i) * (chipW + gap) + gap, header.center.y - chipH * 0.5f, chipW, chipH);
                bool cur = i == osd.profile;
                UiTheme.Fill(r, cur ? UiTheme.AccentSurface : UiTheme.Surface);
                UiTheme.Frame(r, cur ? UiTheme.Accent : UiTheme.Border, UiTheme.Hair(cur ? 2f : 1f));
                UiTheme.Text(UiTheme.Inset(r, UiTheme.Px(UiTheme.S3), 0f), $"{i + 1} {osd.ProfileName(i)}", t.caption, cur ? UiTheme.Accent : UiTheme.TextSecondary);
                if (UiTheme.Clicked(r)) osd.SelectProfile(i);
            }

            float bodyTop = header.yMax + UiTheme.Px(UiTheme.S4);
            var prompts = new Rect(inner.x, inner.yMax - UiTheme.Px(36f), inner.width, UiTheme.Px(36f));
            float bodyH = prompts.y - UiTheme.Px(UiTheme.S5) - bodyTop;

            float listW = Mathf.Min(UiTheme.Px(380f), inner.width * 0.28f);
            float propW = Mathf.Min(UiTheme.Px(330f), inner.width * 0.24f);
            var list = new Rect(inner.x, bodyTop, listW, bodyH);
            var props = new Rect(inner.xMax - propW, bodyTop, propW, bodyH);
            var middle = new Rect(list.xMax + UiTheme.Px(UiTheme.S5), bodyTop,
                props.x - list.xMax - 2f * UiTheme.Px(UiTheme.S5), bodyH);

            DrawList(list);
            var preview = DrawPreview(middle, osd);
            DrawProps(props, osd);
            HandleDrag(preview, osd);

            string ok = ControlInput.Key("Enter", "A"), back = ControlInput.Key("Esc", "B");
            if (_move)
            {
                if (UiTheme.Prompts(prompts, false, ("←→↑↓", "двигать по ячейкам"), (ok, "поставить"), (back, "отмена")) >= 1) _move = false;
            }
            else
            {
                int clicked = UiTheme.Prompts(prompts, false, ("↑↓", "элемент"), ("←→", "вкл / выкл"), (ok, "двигать"),
                    (ControlInput.Key("Q", "LB") + " " + ControlInput.Key("E", "RB"), "профиль"), (back, "готово"));
                if (clicked == 2) _move = true;
                if (clicked == 4) { ControlSettings.Save(); Closed = true; }
            }
        }

        void DrawList(Rect r)
        {
            var t = UiTheme.T;
            UiTheme.Text(new Rect(r.x, r.y, r.width, UiTheme.Px(24f)), "ЭЛЕМЕНТЫ", t.caption, UiTheme.Accent);
            float rowH = UiTheme.Px(34f), y = r.y + UiTheme.Px(30f);
            for (int i = 0; i < Items.Length; i++)
            {
                var (item, label, _) = Items[i];
                var e = Osd.Entry(item);
                var row = new Rect(r.x, y + i * rowH, r.width, rowH);
                var state = UiTheme.StateOf(row, i == _sel, !_move);
                UiTheme.Item(row, state, slideId: 0x05d);
                var box = new Rect(row.x + UiTheme.Px(UiTheme.S3), row.center.y - UiTheme.Px(7f), UiTheme.Px(14f), UiTheme.Px(14f));
                if (e.on) UiTheme.Fill(box, UiTheme.Accent);
                else UiTheme.Frame(box, UiTheme.TextSecondary, UiTheme.Hair(1f));
                var text = new Rect(box.xMax + UiTheme.Px(UiTheme.S3), row.y, row.width - UiTheme.Px(120f), rowH);
                UiTheme.TextFit(text, label, t.label, e.on ? UiTheme.LabelColor(state) : UiTheme.TextDisabled);
                UiTheme.Text(new Rect(row.xMax - UiTheme.Px(90f), row.y, UiTheme.Px(76f), rowH),
                    e.on ? $"{e.col},{e.row}" : "—", t.captionRight, UiTheme.TextSecondary);
                if (UiTheme.Clicked(row))
                {
                    if (i == _sel) e.on = !e.on;
                    _sel = i;
                    _move = false;
                    ControlSettings.NotifyChanged();
                }
            }

            // Presets at the foot of the list.
            float by = r.yMax - UiTheme.Px(132f);
            UiTheme.Fill(new Rect(r.x, by - UiTheme.Px(UiTheme.S3), r.width, 1f), UiTheme.Border);
            UiTheme.Text(new Rect(r.x, by, r.width, UiTheme.Px(22f)), "ПРЕСЕТ", t.caption, UiTheme.Accent);
            float bw = (r.width - 2f * UiTheme.Px(UiTheme.S2)) / 3f, bh = UiTheme.Px(40f);
            string[] names = { "МИНИМУМ", "ПОЛНЫЙ", "ГОНКА" };
            for (int i = 0; i < 3; i++)
            {
                var b = new Rect(r.x + i * (bw + UiTheme.Px(UiTheme.S2)), by + UiTheme.Px(26f), bw, bh);
                if (UiTheme.Button(b, names[i], false, false))
                {
                    Osd.Apply(i == 0 ? OsdSettings.Minimal() : i == 1 ? OsdSettings.Full() : OsdSettings.Racing());
                    ControlSettings.NotifyChanged();
                }
            }
            UiTheme.Text(new Rect(r.x, by + UiTheme.Px(72f), r.width, UiTheme.Px(44f)),
                "Пресет заменяет раскладку текущего профиля.", t.caption, UiTheme.TextSecondary);
        }

        /// <summary>The video preview with the character grid; returns the frame rect so dragging can use it.</summary>
        Rect DrawPreview(Rect area, OsdSettings osd)
        {
            var t = UiTheme.T;
            // The feed is 4:3, like the analog camera the OSD is drawn on.
            float w = Mathf.Min(area.width, area.height * 4f / 3f);
            float h = w * 3f / 4f;
            var f = new Rect(area.center.x - w * 0.5f, area.y + UiTheme.Px(26f), w, h);

            UiTheme.Text(new Rect(area.x, area.y, area.width, UiTheme.Px(22f)), "КАДР · 30 x 16 ЯЧЕЕК", t.caption, UiTheme.Accent);

            // Stand-in for the video: sky, horizon, ground.
            UiTheme.Fill(new Rect(f.x, f.y, f.width, f.height * 0.56f), new Color(0.24f, 0.30f, 0.33f));
            UiTheme.Fill(new Rect(f.x, f.y + f.height * 0.56f, f.width, f.height * 0.44f), new Color(0.27f, 0.27f, 0.19f));
            UiTheme.Fill(new Rect(f.x, f.y + f.height * 0.56f, f.width, UiTheme.Hair(2f)), new Color(1f, 1f, 1f, 0.22f));
            UiTheme.Frame(f, UiTheme.Border);

            float cw = f.width / OsdSettings.Cols, ch = f.height / OsdSettings.Rows;
            if (osd.editorGrid)
            {
                var gridInk = new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.14f);
                for (int c = 1; c < OsdSettings.Cols; c++) UiTheme.Fill(new Rect(f.x + c * cw, f.y, 1f, f.height), gridInk);
                for (int rr = 1; rr < OsdSettings.Rows; rr++) UiTheme.Fill(new Rect(f.x, f.y + rr * ch, f.width, 1f), gridInk);
            }

            EnsureGlyph(ch);

            // Graphic overlays, as in flight.
            if (osd.crosshair)
                Crosshair.Draw(new Vector2(f.center.x, f.center.y + osd.crosshairOffset * 0.01f * f.height), f.height * 0.02f, osd);
            if (osd.horizon)
            {
                float half = f.width * 0.22f, dot = Mathf.Max(2f, f.height * 0.007f);
                for (int i = 0; i < 9; i++)
                {
                    float u = Mathf.Lerp(-1f, 1f, i / 8f);
                    if (Mathf.Abs(u) < 0.12f) continue;
                    UiTheme.Fill(new Rect(f.center.x + half * u - dot, f.center.y - dot * 0.5f, dot * 2f, dot), new Color(1f, 1f, 1f, 0.85f));
                }
            }

            // The elements themselves.
            for (int i = 0; i < Items.Length; i++)
            {
                var (item, _, sample) = Items[i];
                var e = Osd.Entry(item);
                if (!e.on) continue;
                string text = item == OsdItem.CraftName ? osd.craftName.ToUpperInvariant() : sample;
                var cell = CellRect(f, e, text);
                bool cur = i == _sel;
                if (cur)
                {
                    UiTheme.Fill(cell, new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, _move ? 0.30f : 0.18f));
                    UiTheme.Frame(cell, UiTheme.Accent, UiTheme.Hair(2f));
                }
                else if (cell.Contains(Event.current.mousePosition))
                {
                    UiTheme.Frame(cell, new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.7f), UiTheme.Hair(1f));
                }
                _glyph.fontSize = _glyphSize * Mathf.Clamp(e.size, 1, 2);
                DrawGlyphs(cell, text, OsdPalette.Get(e.color));
            }

            UiTheme.Text(new Rect(area.x, f.yMax + UiTheme.Px(UiTheme.S2), area.width, UiTheme.Px(22f)),
                _move ? "СТРЕЛКИ — ПО ЯЧЕЙКАМ, ENTER — ПОСТАВИТЬ" : "ТАЩИТЕ ЭЛЕМЕНТ МЫШЬЮ — ВСТАНЕТ В ЯЧЕЙКУ",
                t.caption, UiTheme.TextSecondary);
            return f;
        }

        Rect CellRect(Rect f, OsdEntry e, string text)
        {
            float cw = f.width / OsdSettings.Cols, ch = f.height / OsdSettings.Rows;
            int size = Mathf.Clamp(e.size, 1, 2);
            float width = Mathf.Max(cw, text.Length * cw * size);
            return new Rect(f.x + e.col * cw, f.y + e.row * ch, Mathf.Min(width, f.xMax - (f.x + e.col * cw)), ch * size);
        }

        void DrawGlyphs(Rect r, string text, Color color)
        {
            // Analog OSD glyphs: white (or the chosen colour) with a black outline, so they read over sky and snow.
            var prev = _glyph.normal.textColor;
            _glyph.normal.textColor = Color.black;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0)
                    GUI.Label(new Rect(r.x + dx * 1.5f, r.y + dy * 1.5f, r.width + 4f, r.height), text, _glyph);
            _glyph.normal.textColor = color;
            GUI.Label(new Rect(r.x, r.y, r.width + 4f, r.height), text, _glyph);
            _glyph.normal.textColor = prev;
        }

        void EnsureGlyph(float cellHeight)
        {
            int size = Mathf.Max(10, Mathf.RoundToInt(cellHeight * 0.95f));
            if (_glyph != null && _glyphHeight == Screen.height && _glyphSize == size) return;
            _glyphHeight = Screen.height;
            _glyphSize = size;
            _glyph = new GUIStyle(GUI.skin.label)
            {
                font = UiTheme.MonoBold,
                fontSize = size,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0),
            };
        }

        void DrawProps(Rect r, OsdSettings osd)
        {
            var t = UiTheme.T;
            var (item, label, _) = Items[Mathf.Clamp(_sel, 0, Items.Length - 1)];
            var e = Osd.Entry(item);

            UiTheme.Text(new Rect(r.x, r.y, r.width, UiTheme.Px(24f)), "ЭЛЕМЕНТ", t.caption, UiTheme.Accent);
            UiTheme.TextFit(new Rect(r.x, r.y + UiTheme.Px(26f), r.width, UiTheme.Px(34f)), label, t.heading, UiTheme.TextPrimary);
            float y = r.y + UiTheme.Px(72f);
            UiTheme.Fill(new Rect(r.x, y - UiTheme.Px(UiTheme.S3), r.width, 1f), UiTheme.Border);

            float rowH = UiTheme.Px(38f);
            // Position
            UiTheme.KeyValue(new Rect(r.x, y, r.width, rowH), "ЯЧЕЙКА", $"{e.col} , {e.row}", UiTheme.TextPrimary);
            y += rowH;
            var moveBtn = new Rect(r.x, y, r.width, UiTheme.Px(40f));
            if (UiTheme.Button(moveBtn, _move ? "ГОТОВО" : "ДВИГАТЬ", _move, _move, ControlInput.Key("Enter", "A"))) _move = !_move;
            y += UiTheme.Px(52f);

            // On / off
            if (Toggle(new Rect(r.x, y, r.width, rowH), "ПОКАЗЫВАТЬ", e.on)) { e.on = !e.on; ControlSettings.NotifyChanged(); }
            y += rowH;
            // Blink on its own warning
            if (Toggle(new Rect(r.x, y, r.width, rowH), "МИГАНИЕ ПО ТРЕВОГЕ", e.blink)) { e.blink = !e.blink; ControlSettings.NotifyChanged(); }
            y += rowH + UiTheme.Px(UiTheme.S3);

            // Size
            UiTheme.Text(new Rect(r.x, y, r.width, UiTheme.Px(22f)), "РАЗМЕР", t.caption, UiTheme.TextSecondary);
            y += UiTheme.Px(24f);
            float half = (r.width - UiTheme.Px(UiTheme.S2)) * 0.5f;
            for (int s = 1; s <= 2; s++)
            {
                var b = new Rect(r.x + (s - 1) * (half + UiTheme.Px(UiTheme.S2)), y, half, UiTheme.Px(36f));
                if (UiTheme.Button(b, s == 1 ? "1 x" : "2 x", e.size == s, false) && e.size != s)
                {
                    e.size = s;
                    ControlSettings.NotifyChanged();
                }
            }
            y += UiTheme.Px(48f);

            // Colour
            UiTheme.Text(new Rect(r.x, y, r.width, UiTheme.Px(22f)), "ЦВЕТ", t.caption, UiTheme.TextSecondary);
            y += UiTheme.Px(24f);
            float sw = (r.width - 5f * UiTheme.Px(UiTheme.S2)) / 6f, sh = UiTheme.Px(30f);
            for (int c = 0; c < OsdPalette.Colors.Length; c++)
            {
                var b = new Rect(r.x + c * (sw + UiTheme.Px(UiTheme.S2)), y, sw, sh);
                UiTheme.Fill(b, OsdPalette.Colors[c]);
                UiTheme.Frame(b, e.color == c ? UiTheme.Accent : UiTheme.Border, UiTheme.Hair(e.color == c ? 2f : 1f));
                if (UiTheme.Clicked(b))
                {
                    e.color = c;
                    ControlSettings.NotifyChanged();
                }
            }
            y += sh + UiTheme.Px(UiTheme.S4);
            UiTheme.Text(new Rect(r.x, y, r.width, UiTheme.Px(60f)),
                "Аналоговый OSD рисует белым с чёрной обводкой; цвета — для цифровой картинки.", t.body, UiTheme.TextSecondary);

            // Grid toggle at the foot.
            var gridRow = new Rect(r.x, r.yMax - UiTheme.Px(40f), r.width, UiTheme.Px(36f));
            if (Toggle(gridRow, "СЕТКА", osd.editorGrid)) osd.editorGrid = !osd.editorGrid;
        }

        static bool Toggle(Rect r, string label, bool on)
        {
            var t = UiTheme.T;
            bool hover = r.Contains(Event.current.mousePosition);
            UiTheme.Text(r, label, t.caption, hover ? UiTheme.TextPrimary : UiTheme.TextSecondary);
            float w = UiTheme.Px(46f), h = UiTheme.Px(20f);
            var box = new Rect(r.xMax - w, r.center.y - h * 0.5f, w, h);
            UiTheme.Fill(box, on ? UiTheme.AccentSurface : UiTheme.Surface);
            UiTheme.Frame(box, on ? UiTheme.Accent : UiTheme.Border, UiTheme.Hair(1f));
            var knob = new Rect(on ? box.xMax - h : box.x, box.y, h, h);
            UiTheme.Fill(UiTheme.Inset(knob, 2f, 2f), on ? UiTheme.Accent : UiTheme.TextSecondary);
            return UiTheme.Clicked(r);
        }

        /// <summary>Mouse dragging: picking an element up and dropping it on a cell.</summary>
        void HandleDrag(Rect frame, OsdSettings osd)
        {
            var ev = Event.current;
            float cw = frame.width / OsdSettings.Cols, ch = frame.height / OsdSettings.Rows;

            if (ev.type == EventType.MouseDown && ev.button == 0 && frame.Contains(ev.mousePosition))
            {
                for (int i = Items.Length - 1; i >= 0; i--)
                {
                    var (item, _, sample) = Items[i];
                    var e = Osd.Entry(item);
                    if (!e.on) continue;
                    string text = item == OsdItem.CraftName ? osd.craftName.ToUpperInvariant() : sample;
                    if (!CellRect(frame, e, text).Contains(ev.mousePosition)) continue;
                    _sel = i;
                    _move = false;
                    _dragging = true;
                    ev.Use();
                    return;
                }
            }
            if (_dragging && (ev.type == EventType.MouseDrag || ev.type == EventType.MouseUp))
            {
                var e = Selected;
                int col = Mathf.FloorToInt((ev.mousePosition.x - frame.x) / cw);
                int row = Mathf.FloorToInt((ev.mousePosition.y - frame.y) / ch);
                Osd.Move(e.item, col, row);
                if (ev.type == EventType.MouseUp)
                {
                    _dragging = false;
                    ControlSettings.NotifyChanged();
                }
                ev.Use();
            }
            else if (_dragging && ev.type == EventType.MouseLeaveWindow)
            {
                _dragging = false;
            }
        }
    }
}

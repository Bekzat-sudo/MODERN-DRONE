using System;
using System.Collections.Generic;
using UnityEngine;

namespace ModernDrone.Drone
{
    /// <summary>
    /// Where an OSD text element sits on the video frame (Betaflight-style fixed slots). Kept for saved files written
    /// before the character grid: <see cref="OsdSettings.MigrateSlots"/> turns a slot into a cell.
    /// </summary>
    public enum OsdSlot
    {
        Off,
        TopLeft,
        TopCenter,
        TopRight,
        MiddleLeft,
        MiddleRight,
        BottomLeft,
        BottomCenter,
        BottomRight
    }

    public enum OsdItem
    {
        FlightMode,
        InputSource,
        Link,
        Timer,
        Heading,
        Voltage,
        Current,
        UsedMah,
        Throttle,
        Speed,
        Altitude,
        VerticalSpeed,
        HomeDistance,
        CraftName
    }

    /// <summary>
    /// Colours an OSD element can take. Analog OSD hardware draws white glyphs with a black outline; the extra colours
    /// are a digital-system / simulator convenience (Walksnail and HDZero fonts are single-colour per element too).
    /// Shared with the aiming mark (see UI.Crosshair) so both menus list the same names.
    /// </summary>
    public static class OsdPalette
    {
        public static readonly string[] Names = { "Белый", "Зелёный", "Жёлтый", "Голубой", "Красный", "Чёрный" };

        public static readonly Color[] Colors =
        {
            Color.white,
            new Color(0.53f, 0.71f, 0.44f),
            new Color(0.91f, 0.64f, 0.24f),
            new Color(0.35f, 0.66f, 0.90f),
            new Color(1f, 0.39f, 0.33f),
            Color.black
        };

        public static Color Get(int index) => Colors[Mathf.Clamp(index, 0, Colors.Length - 1)];
    }

    /// <summary>
    /// One OSD element: which value it shows and where it sits on the character grid. Betaflight's OSD tab works the
    /// same way — a checkbox enables the element, then it is dragged around the preview, which is a character grid
    /// (betaflight.com/docs/wiki/configurator/osd-tab).
    /// </summary>
    [Serializable]
    public sealed class OsdEntry
    {
        public OsdItem item;
        /// <summary>Legacy nine-slot position; only read when a saved file is migrated to cells.</summary>
        public OsdSlot slot;
        public bool on = true;
        /// <summary>Character cell, 0 .. <see cref="OsdSettings.Cols"/> - 1 / <see cref="OsdSettings.Rows"/> - 1.</summary>
        public int col, row;
        /// <summary>Index into <see cref="OsdPalette"/>.</summary>
        public int color;
        /// <summary>Character size: 1x or 2x (Betaflight has no element scaling; this is a simulator aid).</summary>
        public int size = 1;
        /// <summary>Blink while this element's own warning is up (low battery, bad link, spool nearly out).</summary>
        public bool blink = true;

        public OsdEntry() { }

        public OsdEntry(OsdItem item, OsdSlot slot)
        {
            this.item = item;
            this.slot = slot;
            on = slot != OsdSlot.Off;
            var cell = OsdSettings.CellOf(slot);
            col = cell.x;
            row = cell.y;
        }

        public OsdEntry(OsdItem item, int col, int row, bool on = true, int color = 0, int size = 1)
        {
            this.item = item;
            this.col = col;
            this.row = row;
            this.on = on;
            this.color = color;
            this.size = size;
        }

        public OsdEntry Copy() => new OsdEntry
        {
            item = item, slot = slot, on = on, col = col, row = row, color = color, size = size, blink = blink
        };
    }

    /// <summary>A named layout the pilot can switch between in flight, as Betaflight's three OSD profiles do.</summary>
    [Serializable]
    public sealed class OsdProfile
    {
        public string name = "ПРОФИЛЬ";
        public List<OsdEntry> entries = new List<OsdEntry>();

        public OsdProfile() { }

        public OsdProfile(string name, List<OsdEntry> entries)
        {
            this.name = name;
            this.entries = entries;
        }
    }

    /// <summary>Shape of the aiming mark (see UI.Crosshair).</summary>
    public enum CrosshairStyle { Classic, Cross, Dot, Circle, CircleDot, Chevron, Brackets }

    /// <summary>
    /// Pilot-configurable OSD: a character grid of text elements (position, colour, size, blinking) in up to three
    /// profiles, plus the graphic overlays (aiming mark, horizon, sidebars). The grid is the analog PAL layout
    /// Betaflight draws on: 30 columns by 16 rows over the 4:3 frame.
    /// </summary>
    [Serializable]
    public sealed class OsdSettings
    {
        /// <summary>Columns and rows of the character grid (Betaflight PAL: 30 x 16).</summary>
        public const int Cols = 30, Rows = 16;

        /// <summary>Layout written before profiles existed; migrated into <see cref="profiles"/>.</summary>
        public List<OsdEntry> entries = new List<OsdEntry>();
        public List<OsdProfile> profiles = new List<OsdProfile>();
        /// <summary>Index of the layout in use.</summary>
        public int profile;

        public bool crosshair = true;
        public CrosshairStyle crosshairStyle = CrosshairStyle.Classic;
        [Tooltip("Size, line weight and centre gap: multiples of the default mark.")]
        public float crosshairSize = 1f, crosshairThickness = 1f, crosshairGap = 1f;
        [Tooltip("Index into OsdPalette: white, green, yellow, cyan, red, black.")]
        public int crosshairColor;
        public bool crosshairOutline = true;
        public float crosshairOpacity = 1f;
        [Tooltip("Vertical shift of the mark, % of the screen height (down is positive): aim where the charge goes on a tilted camera.")]
        public float crosshairOffset;

        public bool horizon = true;
        [Tooltip("Betaflight horizon sidebars: short vertical scales left and right of the centre.")]
        public bool sidebars;
        [Tooltip("Game aid, not a Betaflight element: where the shaped-charge jet goes (off by default).")]
        public bool chargeAxis;
        public bool warnings = true;
        public string craftName = "MODERN DRONE";
        [Tooltip("Show the character grid over the video while the OSD editor is open.")]
        public bool editorGrid = true;

        /// <summary>Back to the stock mark (style, size, colour, offset).</summary>
        public void ResetCrosshair()
        {
            crosshairStyle = CrosshairStyle.Classic;
            crosshairSize = crosshairThickness = crosshairGap = crosshairOpacity = 1f;
            crosshairColor = 0;
            crosshairOutline = true;
            crosshairOffset = 0f;
        }

        // ---------------------------------------------------------------- profiles

        public int ProfileCount => Mathf.Max(1, profiles.Count);

        /// <summary>The layout in use. Always holds one entry per <see cref="OsdItem"/>.</summary>
        public List<OsdEntry> Active
        {
            get
            {
                EnsureProfiles();
                return profiles[Mathf.Clamp(profile, 0, profiles.Count - 1)].entries;
            }
        }

        public string ProfileName(int index) =>
            index >= 0 && index < profiles.Count ? profiles[index].name : $"ПРОФИЛЬ {index + 1}";

        public void SelectProfile(int index)
        {
            EnsureProfiles();
            profile = Mathf.Clamp(index, 0, profiles.Count - 1);
        }

        /// <summary>Builds the three stock profiles and migrates a pre-grid saved layout into the first one.</summary>
        public void EnsureProfiles()
        {
            if (profiles.Count == 0)
            {
                profiles.Add(new OsdProfile("УДАР", entries.Count > 0 ? Migrated(entries) : Minimal()));
                profiles.Add(new OsdProfile("РАЗВЕДКА", Full()));
                profiles.Add(new OsdProfile("ГОНКА", Racing()));
            }
            foreach (var p in profiles) Complete(p.entries);
            profile = Mathf.Clamp(profile, 0, profiles.Count - 1);
        }

        /// <summary>Turns a saved nine-slot layout into cells (called from the settings migration).</summary>
        public void MigrateSlots() => EnsureProfiles();

        static List<OsdEntry> Migrated(List<OsdEntry> old)
        {
            // Several items could share a slot; they were stacked in list order, so stack their rows the same way.
            var used = new Dictionary<OsdSlot, int>();
            var list = new List<OsdEntry>();
            foreach (var e in old)
            {
                var copy = e.Copy();
                if (e.col == 0 && e.row == 0)
                {
                    used.TryGetValue(e.slot, out int n);
                    used[e.slot] = n + 1;
                    var cell = CellOf(e.slot);
                    copy.col = cell.x;
                    copy.row = Mathf.Clamp(cell.y + n * (e.slot == OsdSlot.BottomLeft || e.slot == OsdSlot.BottomCenter || e.slot == OsdSlot.BottomRight ? -1 : 1), 0, Rows - 1);
                }
                copy.on = e.on && e.slot != OsdSlot.Off;
                list.Add(copy);
            }
            return list;
        }

        /// <summary>Adds a switched-off entry for every item the layout does not mention yet.</summary>
        static void Complete(List<OsdEntry> list)
        {
            foreach (OsdItem item in Enum.GetValues(typeof(OsdItem)))
            {
                bool found = false;
                foreach (var e in list)
                    if (e.item == item) { found = true; break; }
                if (!found) list.Add(new OsdEntry(item, 1, 1, false));
            }
            foreach (var e in list)
            {
                e.col = Mathf.Clamp(e.col, 0, Cols - 1);
                e.row = Mathf.Clamp(e.row, 0, Rows - 1);
                e.size = Mathf.Clamp(e.size, 1, 2);
                e.color = Mathf.Clamp(e.color, 0, OsdPalette.Colors.Length - 1);
            }
        }

        public OsdEntry Entry(OsdItem item)
        {
            foreach (var e in Active)
                if (e.item == item) return e;
            var added = new OsdEntry(item, 1, 1, false);
            Active.Add(added);
            return added;
        }

        public bool IsOn(OsdItem item) => Entry(item).on;

        public void Move(OsdItem item, int col, int row)
        {
            var e = Entry(item);
            e.col = Mathf.Clamp(col, 0, Cols - 1);
            e.row = Mathf.Clamp(row, 0, Rows - 1);
        }

        /// <summary>Replaces the layout in use with a stock one.</summary>
        public void Apply(List<OsdEntry> preset)
        {
            Complete(preset);
            var list = Active;
            list.Clear();
            list.AddRange(preset);
        }

        /// <summary>Cell a legacy slot maps to on the 30 x 16 grid.</summary>
        public static Vector2Int CellOf(OsdSlot slot) => slot switch
        {
            OsdSlot.TopLeft => new Vector2Int(1, 1),
            OsdSlot.TopCenter => new Vector2Int(12, 1),
            OsdSlot.TopRight => new Vector2Int(22, 1),
            OsdSlot.MiddleLeft => new Vector2Int(2, 7),
            OsdSlot.MiddleRight => new Vector2Int(23, 7),
            OsdSlot.BottomLeft => new Vector2Int(1, 14),
            OsdSlot.BottomCenter => new Vector2Int(10, 14),
            OsdSlot.BottomRight => new Vector2Int(22, 14),
            _ => new Vector2Int(1, 1)
        };

        // ---------------------------------------------------------------- stock layouts

        /// <summary>As seen on strike-drone feeds: mode, throttle, call sign, nothing else.</summary>
        public static List<OsdEntry> Minimal() => new List<OsdEntry>
        {
            new OsdEntry(OsdItem.FlightMode, 13, 1),
            new OsdEntry(OsdItem.Throttle, 23, 8),
            new OsdEntry(OsdItem.CraftName, 9, 15),
            new OsdEntry(OsdItem.Link, 1, 1, false),
            new OsdEntry(OsdItem.Voltage, 23, 14, false),
        };

        /// <summary>Everything, laid out as Betaflight's default profile.</summary>
        public static List<OsdEntry> Full() => new List<OsdEntry>
        {
            new OsdEntry(OsdItem.FlightMode, 1, 1),
            new OsdEntry(OsdItem.InputSource, 1, 2),
            new OsdEntry(OsdItem.Link, 1, 3),
            new OsdEntry(OsdItem.Heading, 13, 1),
            new OsdEntry(OsdItem.Timer, 23, 1),
            new OsdEntry(OsdItem.Speed, 1, 12),
            new OsdEntry(OsdItem.Altitude, 1, 13),
            new OsdEntry(OsdItem.VerticalSpeed, 1, 14),
            new OsdEntry(OsdItem.HomeDistance, 12, 14),
            new OsdEntry(OsdItem.Throttle, 23, 8),
            new OsdEntry(OsdItem.Voltage, 23, 13, true, 2),
            new OsdEntry(OsdItem.Current, 23, 14),
            new OsdEntry(OsdItem.UsedMah, 23, 15),
            new OsdEntry(OsdItem.CraftName, 9, 0),
        };

        /// <summary>Racing: the numbers a pilot reads mid-run, large and out of the way of the gates.</summary>
        public static List<OsdEntry> Racing() => new List<OsdEntry>
        {
            new OsdEntry(OsdItem.Timer, 12, 0, true, 0, 2),
            new OsdEntry(OsdItem.Speed, 1, 14, true, 3),
            new OsdEntry(OsdItem.Throttle, 23, 8),
            new OsdEntry(OsdItem.Voltage, 23, 14, true, 2),
            new OsdEntry(OsdItem.Link, 1, 1),
            new OsdEntry(OsdItem.CraftName, 9, 15, false),
        };
    }
}

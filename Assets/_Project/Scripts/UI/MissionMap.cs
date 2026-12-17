using System;
using System.Collections.Generic;
using UnityEngine;

namespace ModernDrone.UI
{
    /// <summary>One thing worth drawing on the campaign map, in metres east and north of that mission's launch point.</summary>
    [Serializable]
    public sealed class MissionMark
    {
        public float east;
        public float north;
        public string label = "";
        /// <summary>A mission objective; otherwise something that gets in the way (EW, interceptors, a fire group).</summary>
        public bool objective;
    }

    /// <summary>What one mission looks like from above.</summary>
    [Serializable]
    public sealed class MissionMapEntry
    {
        public string scene = "";
        public List<MissionMark> marks = new List<MissionMark>();

        /// <summary>Distance to the objectives, m (the far edge of the group, which is what the briefings quote).</summary>
        public float Range
        {
            get
            {
                float far = 0f;
                foreach (var m in marks)
                    if (m.objective) far = Mathf.Max(far, Mathf.Sqrt(m.east * m.east + m.north * m.north));
                return far;
            }
        }

        /// <summary>The middle of the objectives, which is where the map puts the mission's pin.</summary>
        public Vector2 Centre
        {
            get
            {
                Vector2 sum = Vector2.zero;
                int n = 0;
                foreach (var m in marks)
                    if (m.objective) { sum += new Vector2(m.east, m.north); n++; }
                return n > 0 ? sum / n : Vector2.zero;
            }
        }

        /// <summary>What stands in the way, each kind once, in the order it was placed.</summary>
        public List<string> Threats
        {
            get
            {
                var list = new List<string>();
                foreach (var m in marks)
                    if (!m.objective && !string.IsNullOrEmpty(m.label) && !list.Contains(m.label)) list.Add(m.label);
                return list;
            }
        }
    }

    [Serializable]
    public sealed class MissionMapBook
    {
        public List<MissionMapEntry> missions = new List<MissionMapEntry>();

        /// <summary>Metres from the launch point to each edge of the baked ground picture; 0 when there is none.</summary>
        public float groundExtent;

        public MissionMapEntry Find(string scene)
        {
            foreach (var m in missions)
                if (m.scene == scene) return m;
            return null;
        }
    }

    /// <summary>
    /// The campaign map's data: where each mission's targets actually stand, read out of the built scenes by
    /// Editor/MissionMapBuilder.cs so the map cannot drift from them, and saved as Resources/MissionMaps.json.
    /// </summary>
    public static class MissionMaps
    {
        public const string ResourceName = "MissionMaps";
        static MissionMapBook _book;

        public static MissionMapBook Book
        {
            get
            {
                if (_book != null) return _book;
                var text = Resources.Load<TextAsset>(ResourceName);
                if (text != null)
                {
                    try { _book = JsonUtility.FromJson<MissionMapBook>(text.text); }
                    catch (Exception e) { Debug.LogWarning($"[ModernDrone] Mission maps unreadable: {e.Message}"); }
                }
                return _book ??= new MissionMapBook();
            }
        }

        public static MissionMapEntry Of(string scene) => Book.Find(scene);

        /// <summary>
        /// The sector seen from above, baked out of the mission terrain by the editor: fields, dirt tracks, the
        /// tree belts and the lie of the land. Null when it has not been built yet, and the map then draws bare.
        /// </summary>
        public static Texture2D Ground => _ground != null ? _ground : _ground = Resources.Load<Texture2D>(GroundName);

        public const string GroundName = "MissionMapGround";
        static Texture2D _ground;
    }
}

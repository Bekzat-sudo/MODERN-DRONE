using System.Collections.Generic;
using UnityEngine;

namespace ModernDrone.UI
{
    /// <summary>
    /// Where a point on the ground lands on the campaign map, and which mission the sticks walk to next. Plain C# so
    /// it can be unit-tested: the map is the one place in the menu where being wrong by a few metres is visible.
    ///
    /// The map looks north, like the paper sheet on the bench: the launch point sits near the bottom edge, north runs
    /// up the screen, east to the right, and both use the same scale, so the picture is not stretched.
    /// </summary>
    public readonly struct CampaignMapView
    {
        readonly Rect _rect;
        readonly float _pixelsPerMetre;
        readonly Vector2 _launch;

        /// <summary>Share of the map's height kept below the launch point and above the farthest objective.</summary>
        public const float MarginShare = 0.08f;

        /// <param name="rect">The map area on screen.</param>
        /// <param name="farthestNorth">Distance of the farthest objective, m; the map is scaled to fit it.</param>
        public CampaignMapView(Rect rect, float farthestNorth)
        {
            _rect = rect;
            float margin = rect.height * MarginShare;
            float usable = Mathf.Max(1f, rect.height - 2f * margin);
            _pixelsPerMetre = usable / Mathf.Max(1f, farthestNorth);
            _launch = new Vector2(rect.center.x, rect.yMax - margin);
        }

        public Rect Rect => _rect;
        public Vector2 Launch => _launch;
        public float PixelsPerMetre => _pixelsPerMetre;

        /// <summary>Screen point of a place given in metres east and north of the launch point.</summary>
        public Vector2 Place(float east, float north) =>
            new Vector2(_launch.x + east * _pixelsPerMetre, _launch.y - north * _pixelsPerMetre);

        public Vector2 Place(Vector2 offset) => Place(offset.x, offset.y);

        /// <summary>Screen y of the line marking this distance from the launch point.</summary>
        public float Ring(float metres) => _launch.y - metres * _pixelsPerMetre;

        /// <summary>The distance each ring is drawn at: round numbers, about four of them.</summary>
        public static float RingStep(float farthestNorth)
        {
            float raw = farthestNorth / 4f;
            foreach (float step in new[] { 100f, 200f, 250f, 500f, 1000f, 2000f })
                if (raw <= step) return step;
            return 5000f;
        }
    }

    public static class CampaignMapPins
    {
        /// <summary>
        /// Pushes pins apart until none is closer to another than <paramref name="minDistance"/>, keeping each as
        /// near its true place as it can. Several tasks are fought over the same ground - four of them along the
        /// same tree line about 330 m out - so drawn at their real positions their pins would sit on top of one
        /// another and could not be picked. The panel still quotes each task's own distance.
        /// </summary>
        public static Vector2[] Spread(Vector2[] places, float minDistance, int passes = 24)
        {
            if (places == null || places.Length < 2) return places;
            var spread = (Vector2[])places.Clone();
            for (int pass = 0; pass < passes; pass++)
            {
                bool moved = false;
                for (int i = 0; i < spread.Length; i++)
                for (int j = i + 1; j < spread.Length; j++)
                {
                    var delta = spread[j] - spread[i];
                    float d = delta.magnitude;
                    if (d >= minDistance) continue;
                    // Two pins in exactly the same spot have no direction to part along: send them sideways.
                    var push = d > 0.001f ? delta / d : new Vector2(i % 2 == 0 ? 1f : -1f, 0f);
                    float half = (minDistance - d) * 0.5f;
                    spread[i] -= push * half;
                    spread[j] += push * half;
                    moved = true;
                }
                if (!moved) break;
            }
            return spread;
        }

        /// <summary>Keeps every pin inside the map, so pushing them apart cannot send one over the edge.</summary>
        public static Vector2[] Clamp(Vector2[] places, Rect map, float radius)
        {
            if (places == null) return null;
            var held = (Vector2[])places.Clone();
            for (int i = 0; i < held.Length; i++)
                held[i] = new Vector2(
                    Mathf.Clamp(held[i].x, map.x + radius, map.xMax - radius),
                    Mathf.Clamp(held[i].y, map.y + radius, map.yMax - radius));
            return held;
        }
    }

    public static class CampaignMapLabels
    {
        /// <summary>
        /// Labels sit under their pins and would cross wherever two tasks are near each other. Each is pushed down
        /// a line at a time until it clears the ones already placed, nearest the top first, so the order is the
        /// same on every frame. Returns how far down each label goes.
        /// </summary>
        public static float[] Stack(Rect[] labels, float lineHeight)
        {
            var offset = new float[labels.Length];
            var order = new int[labels.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            System.Array.Sort(order, (a, b) =>
            {
                int byY = labels[a].y.CompareTo(labels[b].y);
                return byY != 0 ? byY : labels[a].x.CompareTo(labels[b].x);
            });

            var placed = new List<Rect>(labels.Length);
            foreach (int i in order)
            {
                var r = labels[i];
                for (int guard = 0; guard < labels.Length; guard++)
                {
                    bool clear = true;
                    foreach (var other in placed)
                        if (r.Overlaps(other)) { clear = false; break; }
                    if (clear) break;
                    r.y += lineHeight;
                    offset[i] += lineHeight;
                }
                placed.Add(r);
            }
            return offset;
        }
    }

    public static class CampaignMapNav
    {
        /// <summary>
        /// The mission a stick press moves to: the nearest one that actually lies that way. Walking the list in index
        /// order would jump across the map, since the missions are numbered by order of battle, not by position.
        /// Nothing in that direction means the choice stays where it is.
        /// </summary>
        public static int Step(Vector2[] places, int current, Vector2 direction)
        {
            if (places == null || places.Length == 0) return current;
            current = Mathf.Clamp(current, 0, places.Length - 1);
            if (direction == Vector2.zero) return current;

            var from = places[current];
            var dir = direction.normalized;
            int best = current;
            float bestCost = float.MaxValue;
            for (int i = 0; i < places.Length; i++)
            {
                if (i == current) continue;
                var delta = places[i] - from;
                float along = Vector2.Dot(delta, dir);
                if (along <= 0.001f) continue;               // behind, or square across: not that way
                float across = Mathf.Abs(delta.x * dir.y - delta.y * dir.x);
                if (across > along * 2f) continue;           // more sideways than onward
                float cost = along + across * 2f;            // prefer straight ahead over far off to the side
                if (cost >= bestCost) continue;
                bestCost = cost;
                best = i;
            }
            return best;
        }
    }
}

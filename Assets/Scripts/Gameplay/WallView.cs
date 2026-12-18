using System.Collections.Generic;
using UnityEngine;

namespace StopConvoy
{
    // The borders of the field: neon strips with lamps down the left and right edges, with a gap and a pair of
    // warning beacons wherever a road crosses them. Purely visual, rebuilt with the level.
    public static class WallView
    {
        const float InnerX = 5.25f;     // just outside the road (road half-width ~0.8 at x = ±3.4)
        const float Width = 1.3f;                              // 2 m of wall
        const float FrameWidth = 2.4f * Art.UnitsPerMetre;     // props.py WALL_W: wall + 0.2 m margins
        const float PostWidth = 3.0f * Art.UnitsPerMetre;      // props.py gate_post frame
        const float PostHalfDepth = 0.4f * Art.ViewSin * Art.UnitsPerMetre;
        const float Top = 30f, Bottom = -13f;
        const float GateHalf = 1.6f;
        const float LampStep = 3.2f;
        static readonly Color LampCyan = new Color(0.3f, 0.85f, 1f);
        static readonly Color LampAmber = new Color(1f, 0.6f, 0.25f);
        static readonly Color NeonStrip = new Color(0.35f, 1.9f, 2.6f);

        public static void Build(Transform parent, IReadOnlyList<RoadPath> roads, float viewScale)
        {
            Sprite left = null, right = null, post = null, legacy = null;
            var root = new GameObject("Walls").transform;
            root.SetParent(parent, false);
            var flicker = root.gameObject.AddComponent<LampFlicker>();
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * InnerX * viewScale;
                var gates = new List<float>();
                foreach (var road in roads) gates.AddRange(Crossings(road, x));
                gates.Sort();
                float y = Bottom * viewScale;
                foreach (float g in gates)
                {
                    Segment(root, side < 0 ? left : right, legacy, side, y, g - GateHalf, flicker, x);
                    {
                        Post(root, post, side, g - GateHalf - PostHalfDepth, flicker, x);
                        Post(root, post, side, g + GateHalf + PostHalfDepth, flicker, x);
                    }
                    y = g + GateHalf;
                }
                Segment(root, side < 0 ? left : right, legacy, side, y, Top * viewScale, flicker, x);
            }
        }

        // Y of every point where the road polyline crosses the vertical line at x.
        static List<float> Crossings(RoadPath road, float x)
        {
            var ys = new List<float>();
            var p = road.Points;
            for (int i = 1; i < p.Count; i++)
            {
                Vector2 a = p[i - 1], b = p[i];
                if ((a.x - x) * (b.x - x) > 0 || Mathf.Approximately(a.x, b.x)) continue;
                ys.Add(Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x)));
            }
            // the road may start beyond the wall without crossing it inside the polyline (spawn is extrapolated)
            if (Mathf.Sign(p[0].x) == Mathf.Sign(x) && Mathf.Abs(p[0].x) > Mathf.Abs(x) && ys.Count == 0) ys.Add(p[0].y);
            ys.Sort();
            return ys;
        }

        // A gate in the border: an amber warning beacon on each side of the road.
        static void Post(Transform root, Sprite sprite, int side, float y, LampFlicker flicker, float innerX)
        {
            flicker.AddBeacon(SceneLights.Point(root, "Beacon", new Vector2(innerX, y), LampAmber, 2.4f, 0.9f));
        }

        // A stretch of the field's border: a neon strip laid into the deck with lamps along it.
        static void Segment(Transform root, Sprite sprite, Sprite legacy, int side, float y0, float y1, LampFlicker flicker, float innerX)
        {
            if (y1 - y0 < 0.3f) return;
            float cy = (y0 + y1) * 0.5f;
            Strip(root, innerX, cy, 0.07f, y1 - y0, new Color(NeonStrip.r, NeonStrip.g, NeonStrip.b, 1f), -19);
            Strip(root, innerX, cy, 0.5f, y1 - y0, new Color(NeonStrip.r, NeonStrip.g, NeonStrip.b, 0.08f), -20);

            // Lamps along the border, alternating cyan / amber, every LampStep units.
            for (float ly = y0 + LampStep * 0.5f; ly < y1 - 0.4f; ly += LampStep)
            {
                int n = Mathf.RoundToInt((ly + 50f) / LampStep);
                var color = (n & 1) == 0 ? LampCyan : LampAmber;
                flicker.Add(SceneLights.Point(root, "Lamp", new Vector2(innerX - side * 0.1f, ly), color, 2.6f, 0.5f));
            }
        }

        static void Strip(Transform root, float x, float y, float width, float length, Color color, int order)
        {
            var sr = new GameObject("NeonStrip").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root, false);
            sr.transform.position = new Vector3(x - width * 0.5f, y, 0);   // BarFill's pivot is on its left edge
            sr.transform.localScale = new Vector3(width, length, 1);
            sr.sprite = Art.BarFill();
            sr.sharedMaterial = Art.UnlitMat;
            sr.color = color;
            sr.sortingOrder = order;
        }
    }
}

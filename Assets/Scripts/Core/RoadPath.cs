using System.Collections.Generic;
using UnityEngine;

namespace StopConvoy
{
    // Polyline road with rounded corners, sampled by arc length. Eval() is allocation-free.
    public sealed class RoadPath
    {
        readonly List<Vector2> pts = new List<Vector2>();
        readonly List<float> cum = new List<float>();

        public IReadOnlyList<Vector2> Points => pts;
        public float Length { get; }

        const int CornerSteps = 28;   // segments per rounded corner: fine enough that a long hull turns without visible steps

        public RoadPath(IReadOnlyList<Vector2> raw, float cornerRadius)
        {
            pts.Add(raw[0]);
            for (int i = 1; i < raw.Count - 1; i++)
            {
                Vector2 a = raw[i - 1], b = raw[i], c = raw[i + 1];
                float rr = Mathf.Min(cornerRadius, Mathf.Min((b - a).magnitude, (c - b).magnitude) * 0.5f);
                Vector2 p0 = b + (a - b).normalized * rr, p2 = b + (c - b).normalized * rr;
                for (int k = 0; k <= CornerSteps; k++)
                {
                    float t = k / (float)CornerSteps;
                    pts.Add((1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * b + t * t * p2);
                }
            }
            pts.Add(raw[raw.Count - 1]);
            cum.Add(0);
            for (int i = 1; i < pts.Count; i++) cum.Add(cum[i - 1] + (pts[i] - pts[i - 1]).magnitude);
            Length = cum[cum.Count - 1];
        }

        // Position at arc length s (s < 0 extrapolates backwards from the start, used for off-screen spawning).
        public Vector2 Eval(float s, out Vector2 dir)
        {
            if (s <= 0) { dir = (pts[1] - pts[0]).normalized; return pts[0] + dir * s; }
            if (s >= Length) { dir = (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized; return pts[pts.Count - 1]; }
            int lo = 0, hi = cum.Count - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (cum[m] <= s) lo = m; else hi = m; }
            float seg = cum[hi] - cum[lo];
            float t = seg > 0 ? (s - cum[lo]) / seg : 0;
            dir = seg > 0 ? (pts[hi] - pts[lo]) / seg : Vector2.right;
            return Vector2.Lerp(pts[lo], pts[hi], t);
        }
    }
}

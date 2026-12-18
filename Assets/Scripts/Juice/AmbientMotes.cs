using UnityEngine;

namespace StopConvoy
{
    // Dust and energy motes drifting through the arena air: slow, twinkling, wrapping around the field.
    // Fixed set of sprites built once; Tick only moves and tints them (no allocations).
    public sealed class AmbientMotes
    {
        const int Count = 34;
        const float HalfW = 6.2f, HalfH = 12f;
        readonly Transform[] t = new Transform[Count];
        readonly SpriteRenderer[] sr = new SpriteRenderer[Count];
        readonly Vector2[] pos = new Vector2[Count], vel = new Vector2[Count];
        readonly float[] seed = new float[Count], size = new float[Count];

        public AmbientMotes(Transform root)
        {
            var parent = new GameObject("Motes").transform;
            parent.SetParent(root, false);
            for (int i = 0; i < Count; i++)
            {
                var r = new GameObject("Mote").AddComponent<SpriteRenderer>();
                r.transform.SetParent(parent, false);
                r.sprite = Art.Glow();
                r.sharedMaterial = Art.UnlitMat;
                r.sortingLayerID = SortLayers.Fx;
                r.sortingOrder = 0;
                t[i] = r.transform;
                sr[i] = r;
                pos[i] = new Vector2(Random.Range(-HalfW, HalfW), Random.Range(-HalfH, HalfH));
                vel[i] = new Vector2(Random.Range(-0.12f, 0.12f), Random.Range(0.05f, 0.25f));
                seed[i] = Random.value * 100f;
                size[i] = Random.Range(0.05f, 0.13f);
            }
        }

        public void Tick(float dt)
        {
            float time = Time.time;
            for (int i = 0; i < Count; i++)
            {
                float s = seed[i];
                Vector2 p = pos[i] + (vel[i] + new Vector2(Mathf.Sin(time * 0.7f + s) * 0.15f, 0)) * dt;
                if (p.y > HalfH) p.y -= HalfH * 2;
                if (p.x > HalfW) p.x -= HalfW * 2; else if (p.x < -HalfW) p.x += HalfW * 2;
                pos[i] = p;
                t[i].localPosition = p;
                float tw = 0.5f + 0.5f * Mathf.Sin(time * (1.5f + (s % 1f) * 2f) + s);
                t[i].localScale = Vector3.one * size[i] * (0.8f + 0.4f * tw);
                // every 5th mote is an amber ember, the rest pale cyan dust
                sr[i].color = (i % 5 == 0) ? new Color(2.2f, 1.2f, 0.4f, 0.55f * tw) : new Color(0.8f, 1.4f, 1.7f, 0.35f * tw);
            }
        }
    }
}

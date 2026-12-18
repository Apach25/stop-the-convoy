using UnityEngine;

namespace StopConvoy
{
    // Chunks of a blown-up vehicle: dark metal 3D pieces thrown up and out, tumbling, bouncing on the deck and
    // lying there for a while. Same idea as CasingFx: a fixed ring of pre-built objects and a tiny hand-written
    // simulation (gravity pulls towards the deck, +Z) - no physics, no pooling logic, no GC.
    public sealed class DebrisFx
    {
        const int Count = 72;
        const float Gravity = 20f, Bounce = 0.32f, Friction = 0.5f, Life = 3.2f, FadeTime = 0.5f;

        struct Chunk
        {
            public Transform t;
            public Vector3 v, spin, size;
            public float life, half;
            public bool resting;
        }

        readonly Chunk[] items = new Chunk[Count];
        int next;

        public DebrisFx(Transform root)
        {
            var parent = new GameObject("Debris").transform;
            parent.SetParent(root, false);
            var brass = Resources.Load<Material>("Materials/Brass");
            Material dark = null, hot = null;
            if (brass != null)
            {
                dark = new Material(brass);
                dark.SetColor("_BaseColor", new Color(0.09f, 0.09f, 0.1f));
                dark.SetFloat("_Metallic", 0.8f);
                dark.SetFloat("_Smoothness", 0.35f);
                hot = new Material(dark);   // some pieces still glow
                hot.EnableKeyword("_EMISSION");
                hot.SetColor("_EmissionColor", new Color(3.2f, 0.9f, 0.15f));
            }
            for (int i = 0; i < Count; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(go.GetComponent<Collider>());
                go.name = "Chunk";
                go.transform.SetParent(parent, false);
                var mr = go.GetComponent<MeshRenderer>();
                var m = i % 4 == 0 ? hot : dark;
                if (m != null) mr.sharedMaterial = m;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                items[i].t = go.transform;
            }
        }

        public void Burst(Vector2 p, int count, float power)
        {
            for (int k = 0; k < count; k++)
            {
                ref var c = ref items[next];
                next = (next + 1) % Count;
                // plates and bars rather than dice
                c.size = new Vector3(Random.Range(0.12f, 0.42f), Random.Range(0.08f, 0.26f), Random.Range(0.03f, 0.1f)) * Mathf.Sqrt(power);
                c.half = Mathf.Min(c.size.x, Mathf.Min(c.size.y, c.size.z)) * 0.5f;
                Vector2 flat = Random.insideUnitCircle.normalized * Random.Range(1.5f, 6f) * power;
                c.v = new Vector3(flat.x, flat.y, -Random.Range(4f, 11f) * power);   // up is -Z
                c.spin = Random.insideUnitSphere * Random.Range(300f, 900f);
                c.life = Life * Random.Range(0.75f, 1f);
                c.resting = false;
                Vector2 o = p + Random.insideUnitCircle * 0.4f;
                c.t.SetPositionAndRotation(new Vector3(o.x, o.y, -Random.Range(0.3f, 0.8f)), Random.rotation);
                c.t.localScale = c.size;
                c.t.gameObject.SetActive(true);
            }
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < Count; i++)
            {
                ref var c = ref items[i];
                if (c.life <= 0) continue;
                c.life -= dt;
                if (c.life <= 0) { c.t.gameObject.SetActive(false); continue; }
                if (c.life < FadeTime) c.t.localScale = c.size * (c.life / FadeTime);   // shrink away instead of popping
                if (c.resting) continue;

                c.v.z += Gravity * dt;
                Vector3 p = c.t.position + c.v * dt;
                if (p.z > -c.half && c.v.z > 0)
                {
                    p.z = -c.half;
                    c.v = new Vector3(c.v.x * Friction, c.v.y * Friction, -c.v.z * Bounce);
                    c.spin *= 0.45f;
                    if (-c.v.z < 0.8f)
                    {
                        c.resting = true;
                        c.t.SetPositionAndRotation(p, Quaternion.Euler(0, 0, Random.Range(0f, 360f)));   // flat on the deck
                        continue;
                    }
                }
                c.t.position = p;
                c.t.Rotate(c.spin * dt, Space.Self);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < Count; i++)
            {
                items[i].life = 0;
                items[i].t.gameObject.SetActive(false);
            }
        }
    }
}

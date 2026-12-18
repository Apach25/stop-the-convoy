using UnityEngine;

namespace StopConvoy
{
    // Spent brass: small 3D shell casings that jump out of the gun's ejection port, arc over, hit the deck,
    // bounce and roll to a stop, then vanish. A fixed ring of pre-built objects with a tiny hand-written
    // simulation (gravity pulls towards the deck, +Z), so there is no physics cost, no pooling logic and no GC.
    public sealed class CasingFx
    {
        const int Count = 48;
        const float Gravity = 22f, Bounce = 0.38f, Friction = 0.55f, Life = 2.6f, FadeTime = 0.4f;
        const float Radius = 0.035f, Length = 0.13f, PortHeight = 0.9f;

        struct Casing
        {
            public Transform t;
            public Vector3 v, spin;
            public float life;
            public bool resting;
        }

        readonly Casing[] items = new Casing[Count];
        readonly Vector3 size = new Vector3(Radius * 2f, Length * 0.5f, Radius * 2f);   // Unity's cylinder is 2 units tall
        int next;

        public CasingFx(Transform root)
        {
            var parent = new GameObject("Casings").transform;
            parent.SetParent(root, false);
            var mat = Resources.Load<Material>("Materials/Brass");
            for (int i = 0; i < Count; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(go.GetComponent<Collider>());
                go.name = "Casing";
                go.transform.SetParent(parent, false);
                go.transform.localScale = size;
                var mr = go.GetComponent<MeshRenderer>();
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                items[i].t = go.transform;
            }
        }

        // `side` = the direction on the deck the port throws them (unit vector).
        public void Eject(Vector2 port, Vector2 side)
        {
            ref var c = ref items[next];
            next = (next + 1) % Count;
            Vector2 flat = side * Random.Range(1.6f, 2.6f) + Random.insideUnitCircle * 0.5f;
            c.v = new Vector3(flat.x, flat.y, -Random.Range(3.2f, 4.6f));   // up is -Z
            c.spin = Random.insideUnitSphere * Random.Range(500f, 1100f);
            c.life = Life;
            c.resting = false;
            c.t.SetPositionAndRotation(new Vector3(port.x, port.y, -PortHeight), Random.rotation);
            c.t.localScale = size;
            c.t.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < Count; i++)
            {
                ref var c = ref items[i];
                if (c.life <= 0) continue;
                c.life -= dt;
                if (c.life <= 0) { c.t.gameObject.SetActive(false); continue; }
                if (c.life < FadeTime) c.t.localScale = size * (c.life / FadeTime);   // shrink away instead of popping
                if (c.resting) continue;

                c.v.z += Gravity * dt;
                Vector3 p = c.t.position + c.v * dt;
                if (p.z > -Radius && c.v.z > 0)
                {
                    // hit the deck: lose most of the speed; a slow one lies down flat and stays
                    p.z = -Radius;
                    c.v = new Vector3(c.v.x * Friction, c.v.y * Friction, -c.v.z * Bounce);
                    c.spin *= 0.4f;
                    if (-c.v.z < 0.6f)
                    {
                        c.resting = true;
                        c.t.SetPositionAndRotation(p, Quaternion.Euler(0, 0, Random.Range(0f, 360f)));   // the cylinder's axis (its Y) along the deck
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

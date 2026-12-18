using UnityEngine;

namespace StopConvoy
{
    // The reactor the convoy drives at. Purely a view: the rule "a module has reached the reactor" lives in
    // ConvoyChain (arc length along the road), so it is testable without physics.
    //
    // Look (Tools/blender/props.py): pre-rendered 3/4 housing with the orb, an animated sheet of gyroscope rings
    // spinning around it, a pulsing glow + a light on the orb, energy pulses rolling out across the floor and
    // sparks orbiting the orb. Everything is built once per level; Update only moves/tints (no allocations).
    public sealed class CoreReactor : MonoBehaviour
    {
        const float Scale = 1.5f;                            // drawn a bit larger than the model: it is the objective
        const float FrameWidth = 4.0f * Art.UnitsPerMetre;    // props.py CORE_ORTHO
        const float RingFps = 14f, PulseEvery = 1.5f, PulseLife = 1.6f, PulseMax = 4.8f;
        const int PulseCount = 3, MoteCount = 7;

        static readonly Color CoreLightColor = new Color(1f, 0.72f, 0.3f);
        static readonly Color DamageLightColor = new Color(1f, 0.2f, 0.15f);
        static readonly Color PulseColor = new Color(0.4f, 1.6f, 2.2f);
        static readonly Color PulseDamage = new Color(2.6f, 0.5f, 0.35f);

        SpriteRenderer body, ring, glow;
        Sprite[] ringFrames;
        Sprite deadSprite;
        Light light;
        Transform model;
        readonly System.Collections.Generic.List<Renderer> modelRenderers = new System.Collections.Generic.List<Renderer>();
        Vector2 orb;                         // orb centre, local
        readonly SpriteRenderer[] pulses = new SpriteRenderer[PulseCount];
        readonly float[] pulseAge = new float[PulseCount];
        readonly Color[] pulseTint = new Color[PulseCount];
        readonly SpriteRenderer[] motes = new SpriteRenderer[MoteCount];
        float alarm, flash, ringClock, pulseTimer, spin = 1f;
        int nextPulse;
        bool destroyed;

        public Vector2 OrbPosition => (Vector2)transform.position + orb * Scale;

        public static CoreReactor Build(Transform parent, Vector2 position)
        {
            var go = new GameObject("Reactor") { layer = Layers.Core };
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * Scale;

            var r = go.AddComponent<CoreReactor>();

            var bodySprite = Art.LoadProp("core_body", FrameWidth);
            r.deadSprite = Art.LoadProp("core_dead", FrameWidth);
            r.ringFrames = Art.LoadSheet("Props/core_ring", null, 4, 4, FrameWidth);
            r.orb = bodySprite != null ? Art.Project(0, 0, 1.2f) : Vector2.zero;
            if (bodySprite == null) bodySprite = Art.Load("core", 2.1f) ?? Art.Circle(0.85f, 0.07f, Palette.Amber, Palette.AmberLight);

            r.glow = Child(go.transform, "Glow", Art.Glow(), Art.UnlitMat, SortLayers.Fx, 1);
            r.glow.transform.localPosition = r.orb;
            r.glow.color = new Color(Palette.Amber.r * 1.3f, Palette.Amber.g * 1.2f, Palette.Amber.b, 0.5f);
            // The core is the main light source of the arena: it lights the road, walls and trucks around it.
            r.light = SceneLights.Point(go.transform, "CoreLight", position + r.orb * Scale, CoreLightColor, 3.6f, 0.6f);

            var shadow = Child(go.transform, "Shadow", Art.Glow(), Art.UnlitMat, SortLayers.Default, -6);
            shadow.color = new Color(0, 0, 0.02f, 0.6f);
            shadow.transform.localScale = new Vector3(2.5f, 2.5f * Art.ViewSin, 1);
            r.body = Child(go.transform, "Body", bodySprite, Art.SpriteMat, SortLayers.Units, 10);
            if (r.ringFrames != null)
                r.ring = Child(go.transform, "Rings", r.ringFrames[0], Art.SpriteMat, SortLayers.Units, 11);

            // 3D reactor (Resources/Models/tripo_reactor) instead of the pre-rendered body, rings and painted shadow.
            r.model = Models.Spawn("tripo_reactor", go.transform, 1.9f);
            if (r.model != null)
            {
                r.body.enabled = false;
                shadow.enabled = false;
                if (r.ring != null) r.ring.enabled = false;
                r.model.GetComponentsInChildren(r.modelRenderers);
                r.orb = Vector2.zero;
                r.glow.transform.localPosition = new Vector3(0, 0, -0.75f);   // above the base, in the energy sphere
                r.glow.transform.rotation = CameraRig.Rotation;
                r.light.transform.position = new Vector3(position.x, position.y, -1.6f);
            }

            for (int i = 0; i < PulseCount; i++)
            {
                r.pulses[i] = Child(go.transform, "Pulse", Art.Ring(), Art.UnlitMat, SortLayers.Default, -5);
                r.pulses[i].color = Color.clear;
                r.pulseAge[i] = PulseLife;
            }
            for (int i = 0; i < MoteCount; i++)
                r.motes[i] = Child(go.transform, "Mote", Art.Glow(), Art.UnlitMat, SortLayers.Units, 12);
            return r;
        }

        static SpriteRenderer Child(Transform parent, string name, Sprite s, Material m, int layer, int order)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.sprite = s;
            sr.sharedMaterial = m;
            sr.sortingLayerID = layer;
            sr.sortingOrder = order;
            return sr;
        }

        // 0..1: how close the convoy is. The rings spin up, the glow turns red and red pulses roll out.
        public void SetAlarm(float value) => alarm = Mathf.Clamp01(value);

        public void SetDestroyed()
        {
            destroyed = true;
            if (model != null)
            {
                // burnt out: the hull goes dark
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.15f));
                foreach (var mr in modelRenderers) mr.SetPropertyBlock(block);
            }
            light.enabled = false;
            glow.enabled = false;
            if (deadSprite != null) body.sprite = deadSprite;
            else body.color = new Color(0.3f, 0.3f, 0.3f);
            body.color = deadSprite != null ? Color.white : body.color;
            if (ring != null) ring.enabled = false;
            for (int i = 0; i < MoteCount; i++) motes[i].enabled = false;
        }

        void Pulse(Color c)
        {
            int i = nextPulse;
            nextPulse = (nextPulse + 1) % PulseCount;
            pulseAge[i] = 0;
            pulseTint[i] = c;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < PulseCount; i++) TickPulse(i, dt);
            if (destroyed) return;

            float t = Time.time;
            float s = Mathf.Sin(t * 4f);
            flash = Mathf.MoveTowards(flash, alarm * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(t * 7f))), dt * 3f);
            spin = Mathf.MoveTowards(spin, 1f + alarm * 2.5f, dt * 1.5f);

            if (ring != null)
            {
                ringClock += dt * RingFps * spin;
                ring.sprite = ringFrames[(int)ringClock % ringFrames.Length];
                ring.color = Color.Lerp(Color.white, new Color(1f, 0.5f, 0.45f), flash);
            }
            body.color = Color.Lerp(Color.white, new Color(1f, 0.55f, 0.5f), flash);
            glow.transform.localScale = Vector3.one * (2.6f + s * 0.25f + flash * 1.2f);
            var gc = Color.Lerp(new Color(2.2f, 1.4f, 0.3f, 0.75f), new Color(2.4f, 0.35f, 0.2f, 0.85f), flash);
            glow.color = gc;
            light.color = Color.Lerp(CoreLightColor, DamageLightColor, flash);
            light.intensity = (0.6f + s * 0.15f + flash * 1.4f) * SceneLights.IntensityMul;

            pulseTimer += dt;
            if (pulseTimer > Mathf.Lerp(PulseEvery, PulseEvery * 0.4f, alarm)) { pulseTimer = 0; Pulse(alarm > 0.3f ? PulseDamage : PulseColor); }

            // Sparks orbiting the orb on a tilted ellipse; the ones behind it are drawn under the housing.
            for (int i = 0; i < MoteCount; i++)
            {
                float a = t * (1.1f + i * 0.17f) + i * 2.4f;
                float rad = 0.42f + 0.08f * Mathf.Sin(t * 1.3f + i);
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                var m = motes[i];
                m.transform.localPosition = orb + new Vector2(ca * rad, sa * rad * 0.35f + 0.12f * Mathf.Sin(a * 0.5f + i));
                m.sortingOrder = sa > 0 ? 9 : 12;
                float tw = 0.6f + 0.4f * Mathf.Sin(t * 9f + i * 3f);
                m.transform.localScale = Vector3.one * (0.13f + 0.05f * tw);
                m.color = i % 2 == 0 ? new Color(0.5f * tw + 0.3f, 2.2f * tw, 3f * tw, 0.9f) : new Color(3f * tw, 1.8f * tw, 0.5f, 0.9f);
            }
        }

        // Energy pulse: a ring rolling out across the floor, squashed like the ground in the 3/4 view.
        void TickPulse(int i, float dt)
        {
            if (pulseAge[i] >= PulseLife) { if (pulses[i].color.a != 0) pulses[i].color = Color.clear; return; }
            pulseAge[i] += dt;
            float k = Mathf.Clamp01(pulseAge[i] / PulseLife);
            float d = Mathf.Lerp(1.2f, PulseMax, 1f - (1f - k) * (1f - k));
            pulses[i].transform.localScale = new Vector3(d, d * Art.ViewSin, 1);
            var c = pulseTint[i];
            c.a = (1f - k) * (1f - k) * 0.8f;
            pulses[i].color = c;
        }
    }
}

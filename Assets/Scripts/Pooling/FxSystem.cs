using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace StopConvoy
{
    // Pooled sprite FX (muzzle flash, hit sparks, shell casings, debris, wrecks) and floating damage numbers.
    // One Tick() animates everything; no per-object MonoBehaviour, no allocations after prewarm.
    // Explosions and smoke are particle systems (Juice/ExplosionFx).
    public sealed class FxSystem
    {
        sealed class Fx
        {
            public Transform t;
            public SpriteRenderer sr;
            public TextMesh text, shadow;
            public Vector2 v;
            public float life, maxLife, s0, s1, drag, spin, angle;
            public bool fadeLate, pop;
            public float lift;      // > 0: floats this far above the deck and faces the camera; 0: lies on the deck
            public Color c;
        }

        // How a sprite FX is drawn: material, sorting layer/order, and whether it fades only at the very end.
        public struct Style
        {
            public Material material;
            public int layer, order;
            public bool fadeLate;
            public float lift;
            public Style(Material m, int layer, int order, bool fadeLate = false, float lift = 0f)
            { material = m; this.layer = layer; this.order = order; this.fadeLate = fadeLate; this.lift = lift; }
        }

        readonly Transform root;
        readonly Font font;
        readonly ObjectPool<Fx> sprites, texts;
        readonly List<Fx> active = new List<Fx>(256);
        readonly Sprite glow, casing, wreck;
        readonly Sprite[] debris;
        readonly Style glowStyle, casingStyle, debrisStyle, wreckStyle;

        public int ActiveCount => active.Count;

        public FxSystem(Transform root)
        {
            this.root = root;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            glow = Art.Glow();
            casing = Art.Load("casing", 0.2f);
            wreck = Art.Load("truck_wreck", 1f);
            debris = new[] { Art.Load("debris_0", 0.45f), Art.Load("debris_1", 0.4f), Art.Load("debris_2", 0.5f), Art.Load("debris_3", 0.35f) };

            glowStyle = new Style(Art.UnlitMat, SortLayers.Fx, 46, false, 0.7f);
            casingStyle = new Style(Art.SpriteMat, SortLayers.Default, 41, true);   // over the turret base, under the gun
            debrisStyle = new Style(Art.SpriteMat, SortLayers.Units, 14, true, 0.35f);
            wreckStyle = new Style(Art.SpriteMat, SortLayers.Units, 5, true);       // under live vehicles

            sprites = new ObjectPool<Fx>(CreateSprite, null, f => f.t.gameObject.SetActive(false), null, false, 200, 500);
            texts = new ObjectPool<Fx>(CreateText, null, f => f.t.gameObject.SetActive(false), null, false, 24, 100);
            Prewarm(sprites, 200);
            Prewarm(texts, 24);
        }

        static void Prewarm(ObjectPool<Fx> pool, int n)
        {
            var tmp = new List<Fx>(n);
            for (int i = 0; i < n; i++) tmp.Add(pool.Get());
            foreach (var f in tmp) pool.Release(f);
        }

        Fx CreateSprite()
        {
            var go = new GameObject("Fx");
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = Art.UnlitMat;
            sr.sortingLayerID = SortLayers.Fx;
            go.SetActive(false);
            return new Fx { t = go.transform, sr = sr };
        }

        Fx CreateText()
        {
            var go = new GameObject("DamageText");
            go.transform.SetParent(root, false);
            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(go.transform, false);
            shadowGo.transform.localPosition = new Vector3(0.04f, -0.04f, 0);
            var f = new Fx { t = go.transform, shadow = MakeText(shadowGo, 59), text = MakeText(go, 60) };
            go.SetActive(false);
            return f;
        }

        TextMesh MakeText(GameObject go, int order)
        {
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 64;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingLayerID = SortLayers.Fx;
            mr.sortingOrder = order;
            return tm;
        }

        const float NumberLift = 1.7f;   // damage numbers pop above the hulls

        static Quaternion Facing(Fx f) =>
            f.lift > 0 ? CameraRig.Rotation * Quaternion.Euler(0, 0, f.angle) : Quaternion.Euler(0, 0, f.angle);

        public void Emit(Sprite s, in Style style, Vector2 pos, Vector2 vel, float life, float s0, float s1, Color c,
                         float drag, float angle = 0, float spin = 0)
        {
            if (s == null) return;
            var f = sprites.Get();
            f.sr.sprite = s;
            f.sr.sharedMaterial = style.material;
            f.sr.sortingLayerID = style.layer;
            f.sr.sortingOrder = style.order;
            f.sr.color = c;
            f.fadeLate = style.fadeLate;
            f.pop = false;
            f.angle = angle;
            f.spin = spin;
            f.lift = style.lift;
            f.t.rotation = Facing(f);
            Launch(f, pos, vel, life, s0, s1, c, drag);
        }

        // Crits are bigger and "pop" harder.
        public void Number(Vector2 pos, string text, Color c, float size)
        {
            var f = texts.Get();
            f.text.text = text;
            f.shadow.text = text;
            f.text.characterSize = f.shadow.characterSize = 0.06f * size;
            f.text.color = c;
            f.fadeLate = true;
            f.pop = true;
            f.spin = 0;
            f.angle = 0;
            f.lift = NumberLift;
            f.t.rotation = Facing(f);
            Launch(f, pos, new Vector2(Random.Range(-0.4f, 0.4f), 1.8f), 0.8f, 1f, 0.85f, c, 2.5f);
        }

        void Launch(Fx f, Vector2 pos, Vector2 vel, float life, float s0, float s1, Color c, float drag)
        {
            f.t.position = new Vector3(pos.x, pos.y, -f.lift);
            f.t.localScale = Vector3.one * s0;
            f.v = vel; f.life = f.maxLife = life; f.s0 = s0; f.s1 = s1; f.c = c; f.drag = drag;
            f.t.gameObject.SetActive(true);
            active.Add(f);
        }

        public void MuzzleFlash(Vector2 p) =>
            Emit(glow, glowStyle, p, Vector2.zero, 0.07f, 0.9f, 0.4f, new Color(2.6f, 2.0f, 0.9f, 0.9f), 0);

        public void Sparks(Vector2 p)
        {
            for (int k = 0; k < 4; k++)
                Emit(glow, glowStyle, p, Random.insideUnitCircle * 3f, 0.25f, 0.25f, 0.05f, new Color(2.4f, 1.7f, 0.7f), 4f);
        }

        // Spent shell kicked out of the turret's side, spinning, sliding to a stop on the floor.
        public void Casing(Vector2 port, Vector2 side)
        {
            Vector2 v = side * Random.Range(2.2f, 3.2f) + Random.insideUnitCircle * 0.6f;
            Emit(casing, casingStyle, port, v, Random.Range(0.5f, 0.8f), 0.4f, 0.4f, new Color(0.8f, 0.7f, 0.45f), 4.5f,
                 Random.Range(0f, 360f), Random.Range(-900f, 900f));
        }

        // Burnt-out hull left where the vehicle died, plus chunks flying off it.
        // `burnt` = pre-rendered 3/4 hull already facing the right way; otherwise the top-down wreck is rotated.
        public void Wreck(Vector2 p, Sprite burnt, float angle, float width, int debrisCount)
        {
            if (burnt != null) Emit(burnt, wreckStyle, p, Vector2.zero, 2.6f, 1f, 0.97f, Color.white, 0);
            else Emit(wreck, wreckStyle, p, Vector2.zero, 2.6f, width, width * 0.97f, new Color(0.8f, 0.8f, 0.8f), 0, angle);
            for (int i = 0; i < debrisCount; i++)
            {
                var s = debris[Random.Range(0, debris.Length)];
                Emit(s, debrisStyle, p, Random.insideUnitCircle.normalized * Random.Range(2.5f, 5.5f), Random.Range(0.9f, 1.4f),
                     Random.Range(0.8f, 1.2f), 1f, Color.white, 3.5f, Random.Range(0f, 360f), Random.Range(-720f, 720f));
            }
        }

        public void Tick(float dt)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var f = active[i];
                f.life -= dt;
                if (f.life <= 0) { RemoveAt(i); continue; }
                float k = 1 - f.life / f.maxLife;
                f.v *= Mathf.Max(0, 1 - f.drag * dt);
                f.t.position += (Vector3)(f.v * dt);
                if (f.spin != 0)
                {
                    f.spin *= Mathf.Max(0, 1 - f.drag * dt);
                    f.angle += f.spin * dt;
                    f.t.rotation = Facing(f);
                }
                float scale = Mathf.Lerp(f.s0, f.s1, k);
                if (f.pop) scale *= 1f + 0.7f * Mathf.Sin(Mathf.Min(k * 7f, 1f) * Mathf.PI);   // quick overshoot
                f.t.localScale = Vector3.one * scale;
                float a = f.fadeLate ? 1 - Mathf.Pow(k, 6) : 1 - k * k;
                var c = f.c; c.a *= a;
                if (f.sr != null) f.sr.color = c;
                else
                {
                    f.text.color = c;
                    f.shadow.color = new Color(0, 0, 0, 0.8f * a);
                }
            }
        }

        public void ReleaseAll()
        {
            for (int i = active.Count - 1; i >= 0; i--) RemoveAt(i);
        }

        void RemoveAt(int i)
        {
            var f = active[i];
            int last = active.Count - 1;
            active[i] = active[last];      // swap-remove: O(1)
            active.RemoveAt(last);
            (f.sr != null ? sprites : texts).Release(f);
        }
    }
}

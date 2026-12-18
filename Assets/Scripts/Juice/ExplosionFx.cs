using UnityEngine;

namespace StopConvoy
{
    // Explosions and damage smoke on ParticleSystems. One system per layer of the effect (flash, fireball, fire,
    // smoke, sparks, shockwave ring); each effect is a burst of ParticleSystem.Emit(EmitParams) calls at a
    // position, so there is nothing to pool or instantiate and no GC. Simulated in scaled time: slow-mo
    // slows the fire down too.
    public sealed class ExplosionFx
    {
        readonly ParticleSystem flash, fireball, fire, smoke, sparks, ring, blast, embers;
        // where the burst sits in a flipbook frame, below the frame centre, as a fraction of the frame (Tools/blender/explosion_sim.py)
        const float BlastBase = 0.26f;
        static readonly Vector3 CamUp = CameraRig.Rotation * Vector3.up;
        ParticleSystem.EmitParams ep;

        public ExplosionFx(Transform root)
        {
            var parent = new GameObject("Explosions").transform;
            parent.SetParent(root, false);

            var glow = Art.Glow().texture;
            var puff = Art.Puff().texture;
            // photographic fire and smoke (Tools/concepts/b/fireball.jpg, smoke.jpg); the fireball is drawn additively
            var realBoom = Art.LoadTex("explosion_b", false);
            var boom = realBoom != null ? realBoom : Art.LoadTex("explosion", false);
            var realSmoke = Art.LoadTex("smoke_b", false);
            if (realSmoke != null) puff = realSmoke;

            // order inside the Fx layer: smoke under fire, fire under sparks
            smoke = Make(parent, "Smoke", puff, additive: false, intensity: 1f, order: 4, max: 360,
                         size: Curve(0.55f, 1f), color: Fade(new Color(0.6f, 0.6f, 0.62f), 0.1f, 0.65f));
            fireball = Make(parent, "Fireball", boom != null ? boom : glow, additive: realBoom != null, intensity: realBoom != null ? 2.6f : 1.35f, order: 48, max: 48,
                            size: Curve(0.35f, 1f), color: Fade(Color.white, 0.02f, 0.45f));
            fire = Make(parent, "Fire", glow, additive: true, intensity: 2.2f, order: 49, max: 160,
                        size: Curve(1f, 0.25f), color: Gradient2(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.3f, 0.08f)));
            flash = Make(parent, "Flash", glow, additive: true, intensity: 1.5f, order: 50, max: 16,
                         size: Curve(0.6f, 1.2f), color: Fade(Color.white, 0f, 0.1f));
            ring = Make(parent, "Shockwave", Art.Ring().texture, additive: true, intensity: 1.1f, order: 51, max: 16,
                        size: Curve(0.15f, 1f), color: Fade(new Color(1f, 0.85f, 0.6f), 0f, 0.15f));
            sparks = Make(parent, "Sparks", glow, additive: true, intensity: 3f, order: 52, max: 320,
                          size: Curve(1f, 0.2f), color: Gradient2(new Color(1f, 0.95f, 0.7f), new Color(1f, 0.45f, 0.1f)));
            // Simulated fire and smoke (Mantaflow, Tools/blender/explosion_sim.py): an 8x8 flipbook, premultiplied alpha.
            var sheet = Art.LoadTex("explosion_fb", false);
            if (sheet != null)
            {
                blast = Make(parent, "Blast", sheet, additive: false, intensity: 1.55f, order: 47, max: 48,
                             size: new ParticleSystem.MinMaxCurve(1f), color: Fade(Color.white, 0f, 0.8f));
                var bm = blast.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                bm.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                bm.SetFloat("_Premul", 1f);
                var tsa = blast.textureSheetAnimation;
                tsa.enabled = true;
                tsa.mode = ParticleSystemAnimationMode.Grid;
                tsa.numTilesX = 8;
                tsa.numTilesY = 8;
                tsa.animation = ParticleSystemAnimationType.WholeSheet;
                tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.5f, 0.36f), new Keyframe(1, 1)));   // the fire third of the sheet gets half of the time
                tsa.cycleCount = 1;
                blast.GetComponent<ParticleSystemRenderer>().flip = new Vector3(0.5f, 0, 0);   // half of them mirrored
            }
            // glowing bits of metal that arc out and fall back
            embers = Make(parent, "Embers", glow, additive: true, intensity: 3.2f, order: 53, max: 256,
                          size: Curve(1f, 0.3f), color: Gradient2(new Color(1f, 0.8f, 0.4f), new Color(1f, 0.25f, 0.05f)));
            var eg = embers.forceOverLifetime;
            eg.enabled = true;
            eg.space = ParticleSystemSimulationSpace.World;
            eg.z = 14f;   // gravity: down is +Z
            var er = embers.GetComponent<ParticleSystemRenderer>();
            er.renderMode = ParticleSystemRenderMode.Stretch;
            er.velocityScale = 0.03f;
            er.lengthScale = 1.2f;

            var sr = sparks.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Stretch;   // streaks along the velocity
            sr.velocityScale = 0.06f;
            sr.lengthScale = 1.5f;
            var drag = sparks.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 4f;
            var smokeDrag = smoke.limitVelocityOverLifetime;
            smokeDrag.enabled = true;
            smokeDrag.drag = 2f;
        }

        public void Play(Vector2 p, float size)
        {
            Emit(flash, p, Vector2.zero, 1.7f * size, 0.09f, new Color(1f, 0.9f, 0.7f, 0.9f), 0);
            Emit(ring, p, Vector2.zero, 2.4f * size, 0.28f, new Color(1f, 1f, 1f, 0.45f), 0);
            if (blast != null)
            {
                // the simulated burst: its base stands on the deck at p, the frame grows up the screen
                EmitBlast(p, 2.3f * size, Random.Range(1.25f, 1.5f), Random.Range(-10f, 10f));
                if (size > 3.5f)   // big ones: a second, delayed-looking lobe to the side
                    EmitBlast(p + Random.insideUnitCircle * 0.3f * size, 1.6f * size, Random.Range(1.3f, 1.6f), Random.Range(-25f, 25f));
            }
            else
            {
                Emit(fireball, p, Vector2.zero, 2.6f * size, 0.55f, Color.white, Random.Range(0f, 360f));
                for (int i = 0; i < 7; i++)
                    Emit(fire, p + Random.insideUnitCircle * 0.25f * size, Random.insideUnitCircle * 1.6f * size,
                         Random.Range(0.6f, 1.1f) * size, Random.Range(0.25f, 0.45f), Color.white, 0);
            }
            // dark smoke that keeps rising from the wreck after the fire is gone
            for (int i = 0; i < 6; i++)
                Emit(smoke, p + Random.insideUnitCircle * 0.2f * size, Random.insideUnitCircle * 0.3f * size,
                     Random.Range(0.7f, 1.1f) * size, Random.Range(1.6f, 2.6f), new Color(0.2f, 0.19f, 0.19f, 0.3f), Random.Range(0f, 360f));
            int n = Mathf.RoundToInt(7 * size);
            for (int i = 0; i < n; i++)
                Emit(sparks, p, Random.insideUnitCircle.normalized * Random.Range(4f, 9f) * size,
                     Random.Range(0.08f, 0.14f), Random.Range(0.25f, 0.5f), Color.white, 0);
            n = Mathf.RoundToInt(6 * size);
            for (int i = 0; i < n; i++)
            {
                Vector2 dir = Random.insideUnitCircle * Random.Range(1.5f, 3f) * size;
                ep.position = new Vector3(p.x, p.y, -0.5f);
                ep.velocity = new Vector3(dir.x, dir.y, -Random.Range(5f, 10f));
                ep.startSize = Random.Range(0.07f, 0.13f);
                ep.startLifetime = Random.Range(0.7f, 1.2f);
                ep.startColor = Color.white;
                ep.rotation = 0;
                embers.Emit(ep, 1);
            }
        }

        void EmitBlast(Vector2 p, float size, float life, float rotation)
        {
            ep.position = new Vector3(p.x, p.y, -0.15f) + CamUp * (BlastBase * size);
            ep.velocity = Vector3.zero;
            ep.startSize = size;
            ep.startLifetime = life;
            ep.startColor = Color.white;
            ep.rotation = rotation;
            blast.Emit(ep, 1);
        }

        // Black smoke from a damaged vehicle; `burning` adds licks of fire (HP almost gone).
        public void Smoke(Vector2 p, Vector2 drift, bool burning)
        {
            Emit(smoke, p + Random.insideUnitCircle * 0.1f, drift + Random.insideUnitCircle * 0.3f,
                 Random.Range(0.35f, 0.55f), Random.Range(0.6f, 0.9f), new Color(0.12f, 0.12f, 0.13f, 0.7f), Random.Range(0f, 360f));
            if (burning)
                Emit(fire, p + Random.insideUnitCircle * 0.12f, drift * 0.5f, Random.Range(0.25f, 0.4f), 0.22f, Color.white, 0);
        }

        // Light exhaust puff from a driving vehicle.
        public void Exhaust(Vector2 p, Vector2 drift)
        {
            Emit(smoke, p, drift + Random.insideUnitCircle * 0.15f, Random.Range(0.14f, 0.24f), Random.Range(0.45f, 0.7f),
                 new Color(0.5f, 0.52f, 0.58f, 0.35f), Random.Range(0f, 360f));
        }

        // Thin heat haze curling off hot barrels.
        public void Wisp(Vector2 p)
        {
            Emit(smoke, p, new Vector2(Random.Range(-0.15f, 0.15f), Random.Range(0.4f, 0.7f)), Random.Range(0.12f, 0.2f),
                 Random.Range(0.5f, 0.8f), new Color(0.75f, 0.75f, 0.8f, 0.3f), Random.Range(0f, 360f));
        }

        public void Clear()
        {
            flash.Clear(); fireball.Clear(); fire.Clear(); smoke.Clear(); sparks.Clear(); ring.Clear(); embers.Clear();
            if (blast != null) blast.Clear();
        }

        void Emit(ParticleSystem ps, Vector2 pos, Vector2 vel, float size, float life, Color color, float rotation)
        {
            // Particles are camera-facing billboards: lift them off the deck (up = -Z) by about their own radius so the
            // deck does not cut them in half, and let fire and smoke rise.
            bool rises = ps == smoke || ps == fire || ps == fireball;
            ep.position = new Vector3(pos.x, pos.y, -(0.25f + size * 0.3f));
            ep.velocity = new Vector3(vel.x, vel.y, rises ? -(0.6f + size * 0.5f) : 0f);
            ep.startSize = size;
            ep.startLifetime = life;
            ep.startColor = color;
            ep.rotation = rotation;
            ps.Emit(ep, 1);
        }

        static ParticleSystem Make(Transform parent, string name, Texture2D tex, bool additive, float intensity, int order,
                                   int max, ParticleSystem.MinMaxCurve size, Gradient color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission;
            emission.enabled = false;   // only scripted bursts
            var shape = ps.shape;
            shape.enabled = false;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = size;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = color;

            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Resources.Load<Material>(additive ? "Materials/ParticleAdd" : "Materials/ParticleAlpha"));
            mat.mainTexture = tex;
            mat.SetFloat("_Intensity", intensity);
            r.sharedMaterial = mat;
            r.sortingLayerID = SortLayers.Fx;
            r.sortingOrder = order;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.alignment = ParticleSystemRenderSpace.View;
            ps.Play();
            return ps;
        }

        static ParticleSystem.MinMaxCurve Curve(float from, float to) =>
            new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, from, 0, 0), new Keyframe(0.25f, Mathf.Lerp(from, to, 0.75f)), new Keyframe(1, to)));

        // Fades in by `inEnd` (fraction of life) and out from `outStart`.
        static Gradient Fade(Color c, float inEnd, float outStart)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c, 1) },
                      inEnd > 0
                          ? new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, inEnd), new GradientAlphaKey(1, outStart), new GradientAlphaKey(0, 1) }
                          : new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, outStart), new GradientAlphaKey(0, 1) });
            return g;
        }

        static Gradient Gradient2(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.5f), new GradientAlphaKey(0, 1) });
            return g;
        }
    }
}

using UnityEngine;

namespace StopConvoy
{
    // View of one convoy module: sprite (pre-rendered 3/4 direction sheet), HP bar, hit feedback and the collider
    // bullets hit. Kinematic Rigidbody2D moved by Convoy every physics step; all rules live in ConvoyChain.
    // A weak-spot module also wears a pulsing glow, a ring on the road and a label, so it is the obvious first target.
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class ConvoyModule : MonoBehaviour, IDamageable
    {
        const float HittableFrom = 0.2f;      // arc length; before that the module is still off-screen
        const float TurnSpeed = 540f;
        const float AxleSpread = 0.32f;       // the axles sit this share of the module's length either side of its centre
        static readonly Vector2 BarOffset = new Vector2(0, 0.85f);
        static readonly Vector2 LabelOffset = new Vector2(0, 1.28f);
        // With a 3D model the bar and the label float above the hull (up = -Z) and face the camera.
        const float BarHeight = 1.15f, LabelHeight = 1.6f;   // x the model's length
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock flashBlock;
        // Blender renders 4 m across a frame; 0.65 world units per metre makes a 2.4 m truck ~1.56 units long.
        public const float UnitFrameWidth = 2.6f;
        const float BarWidth = 0.74f;
        const float FlashTime = 0.06f, SquashTime = 0.14f;
        static readonly Color FlashColor = new Color(3.5f, 3.5f, 3.5f);   // unlit HDR: blown-out white + bloom
        const float SmokeBelow = 0.35f, BurnBelow = 0.18f;
        const float BeamStart = 0.6f, ExhaustEvery = 0.16f;
        const string WeakLabel = "WEAK SPOT";

        // Sprites per config, loaded once (Art.Load builds a string key).
        static readonly System.Collections.Generic.Dictionary<ModuleConfig, Sprite> sprites =
            new System.Collections.Generic.Dictionary<ModuleConfig, Sprite>();
        // 3/4-view direction sheets per config (null = no sheet, fall back to the rotating top-down sprite).
        static readonly System.Collections.Generic.Dictionary<ModuleConfig, Sprite[]> sheets =
            new System.Collections.Generic.Dictionary<ModuleConfig, Sprite[]>();
        static readonly System.Collections.Generic.Dictionary<ModuleConfig, Sprite[]> burntSheets =
            new System.Collections.Generic.Dictionary<ModuleConfig, Sprite[]>();

        Rigidbody2D rb;
        CircleCollider2D col;
        SpriteRenderer body, shadow, barFillSr, weakGlow, weakRing;
        TextMesh label, labelShadow;
        Sprite[] frames, burntFrames;
        int frame = -1;
        Transform bar, barFill, beamRoot, beam, labelRoot;
        float bob, exhaustTimer;

        Convoy convoy;
        RoadPath path;
        // 3D model (when the config names one): the pivot stands on the deck under the root and turns with it.
        Transform model;
        Light headlight;
        ModuleConfig modelFor;
        Vector3 modelScale;
        readonly System.Collections.Generic.List<Renderer> modelRenderers = new System.Collections.Generic.List<Renderer>();
        float hpFraction, angle, flash, squash, smokeTimer;
        bool frozen;

        public ModuleConfig Config { get; private set; }
        public int Index { get; private set; }
        public float Progress { get; private set; }   // arc length along the road
        public float Speed { get; private set; }      // current speed along the road (the tail is faster while catching up)
        public bool IsAlive { get; private set; }
        public bool IsWeakSpot => Config.weakSpot;
        public float MaxHp => convoy.Chain.MaxHp(Index);
        // Road left before this module reaches the reactor, world units.
        public float Remaining => convoy.Chain.Goal - Progress;
        // Where the module will be in `seconds` (for leading a shot).
        public Vector2 PositionIn(float seconds) => path.Eval(Progress + Speed * seconds, out _);

        // Pool factory: builds the GameObject once; Spawn() re-skins and re-arms it.
        public static ConvoyModule Create(Transform parent)
        {
            var go = new GameObject("Module") { layer = Layers.Enemy };
            go.transform.SetParent(parent, false);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

            var e = go.AddComponent<ConvoyModule>();
            e.rb = rb;
            e.col = go.GetComponent<CircleCollider2D>();

            e.body = Child(go.transform, "Body", null, Art.SpriteMat, SortLayers.Units, 10);
            // soft contact shadow, drawn under every module (order 9)
            e.shadow = Child(go.transform, "Shadow", Art.Glow(), Art.UnlitMat, SortLayers.Units, 9);
            e.shadow.color = new Color(0, 0, 0.02f, 0.55f);

            // Headlight beams on the road ahead. The root squashes Y like the 3/4 ground; the beam inside it turns
            // by the ground angle, so the cone lies flat on the road whichever way the module drives.
            e.beamRoot = new GameObject("Beams").transform;
            e.beamRoot.SetParent(go.transform, false);
            e.beamRoot.localScale = new Vector3(1, Art.ViewSin, 1);
            var beamSr = Child(e.beamRoot, "Beam", Art.Cone(), Art.UnlitMat, SortLayers.Default, -4);   // on the road
            e.beam = beamSr.transform;
            beamSr.color = new Color(1.5f, 1.3f, 0.85f, 0.22f);

            // Weak-spot marker: a hot glow around the hull and a ring on the road (squashed like the ground).
            e.weakRing = Child(go.transform, "WeakRing", Art.Ring(), Art.UnlitMat, SortLayers.Default, -3);
            e.weakGlow = Child(go.transform, "WeakGlow", Art.Glow(), Art.UnlitMat, SortLayers.Units, 8);

            e.bar = new GameObject("HpBar").transform;
            e.bar.SetParent(go.transform, false);
            var bg = Child(e.bar, "Bg", Art.Panel(0.8f, 0.14f, 0.05f, 0.025f, new Color(0.05f, 0.05f, 0.06f), Color.black),
                           Art.UnlitMat, SortLayers.Fx, 20);   // unlit: HP bars stay readable in any light
            e.barFillSr = Child(e.bar, "Fill", Art.BarFill(), Art.UnlitMat, SortLayers.Fx, 21);
            e.barFill = e.barFillSr.transform;
            e.barFill.localPosition = new Vector3(-0.37f, 0, 0);

            e.labelRoot = new GameObject("Label").transform;
            e.labelRoot.SetParent(go.transform, false);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            e.labelShadow = Text(e.labelRoot, "Shadow", font, 22, new Vector3(0.035f, -0.035f, 0));
            e.label = Text(e.labelRoot, "Text", font, 23, Vector3.zero);

            // Real headlights for the 3D model: a warm pool of light on the road just ahead of the nose.
            e.headlight = SceneLights.Point(go.transform, "Headlight", Vector2.zero, new Color(1f, 0.82f, 0.55f), 2.2f, 0.55f);

            go.SetActive(false);
            return e;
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

        static TextMesh Text(Transform parent, string name, Font font, int order, Vector3 offset)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 64;
            tm.fontStyle = FontStyle.Bold;
            tm.characterSize = 0.052f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.text = WeakLabel;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingLayerID = SortLayers.Fx;
            mr.sortingOrder = order;
            return tm;
        }

        public void Spawn(Convoy owner, int index, ModuleConfig cfg, RoadPath road, float startProgress)
        {
            convoy = owner;
            Index = index;
            Config = cfg;
            path = road;
            Progress = startProgress;
            Speed = 0;
            hpFraction = 1f;
            flash = squash = smokeTimer = 0;
            bob = Random.value * 10f;
            exhaustTimer = Random.value * 0.2f;
            beamRoot.gameObject.SetActive(true);
            frozen = false;
            IsAlive = true;

            if (!sprites.TryGetValue(cfg, out var sprite))
            {
                sprite = Art.Load(cfg.spriteName, cfg.spriteWidth)
                         ?? Art.Panel(0.95f, 0.52f, 0.12f, 0.045f, cfg.fallbackColor, Palette.EnemyDark);
                sprites[cfg] = sprite;
            }
            if (!sheets.TryGetValue(cfg, out frames))
            {
                frames = Art.LoadUnitSheet(cfg.spriteName, UnitFrameWidth);
                sheets[cfg] = frames;
                burntSheets[cfg] = Art.LoadUnitSheet(cfg.spriteName + "_burnt", UnitFrameWidth);
            }
            burntFrames = burntSheets[cfg];
            frame = -1;
            body.sprite = frames != null ? frames[0] : sprite;
            body.color = cfg.tint;
            body.sharedMaterial = Art.SpriteMat;
            body.transform.localScale = Vector3.one;
            SetupModel(cfg);
            float shadowSize = cfg.colliderRadius * 3.4f;
            shadow.transform.localScale = new Vector3(shadowSize, shadowSize * 0.7f, 1);
            col.radius = cfg.colliderRadius;
            col.enabled = false;
            UpdateBar();

            bool weak = cfg.weakSpot;
            weakGlow.enabled = weakRing.enabled = weak;
            labelRoot.gameObject.SetActive(weak);

            Vector2 p = Pose(out angle);
            transform.SetPositionAndRotation(p, Quaternion.Euler(0, 0, angle));
            UpdateFacing();
            gameObject.SetActive(true);
            // An inactive body ignores MovePosition, so place it explicitly once it is live.
            rb.position = p;
            rb.rotation = angle;
        }

        public void Freeze()
        {
            frozen = true;
            headlight.enabled = false;
            beamRoot.gameObject.SetActive(false);
        }

        // Called by Convoy in the physics step with the module's new arc length.
        public void MoveTo(float progress, float dt)
        {
            if (!IsAlive || frozen) return;
            Speed = dt > 0 ? (progress - Progress) / dt : 0;
            Progress = progress;
            Vector2 p = Pose(out float target);
            angle = Mathf.MoveTowardsAngle(angle, target, TurnSpeed * dt);
            rb.MovePosition(p);
            rb.MoveRotation(angle);
            if (!col.enabled && Progress >= HittableFrom) col.enabled = true;
        }

        // Where the hull is and where it points: its front and rear axles both ride the road, so a long module swings
        // through a bend like a real vehicle instead of spinning about its centre.
        Vector2 Pose(out float heading)
        {
            float half = Config.length * AxleSpread;
            Vector2 front = path.Eval(Progress + half, out _);
            Vector2 rear = path.Eval(Progress - half, out _);
            Vector2 d = front - rear;
            heading = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            return (front + rear) * 0.5f;
        }

        void LateUpdate()
        {
            // HP bar and label stay upright above the (rotating, interpolated) module.
            Vector2 pos = transform.position;
            if (model != null) bar.SetPositionAndRotation(new Vector3(pos.x, pos.y, -BarHeight * Config.modelLength * 0.55f), CameraRig.Rotation);
            else bar.SetPositionAndRotation(pos + BarOffset, Quaternion.identity);
            UpdateFacing();
            if (!frozen)
            {
                // suspension: a small bounce that speeds up with the module
                bob += Time.deltaTime * Speed * 7f;
                float lift = Mathf.Abs(Mathf.Sin(bob)) * 0.025f;
                if (model != null) model.localPosition = new Vector3(0, 0, -lift);
                else body.transform.localPosition = new Vector3(0, lift, 0);
            }
            if (flash > 0)
            {
                // Hit flash: blown-out white for a frame or three (HDR, so it blooms).
                flash -= Time.deltaTime;
                bool on = flash > 0;
                if (model != null) FlashModel(on);
                else
                {
                    body.sharedMaterial = on ? Art.UnlitMat : Art.SpriteMat;
                    body.color = on ? FlashColor : Config.tint;
                }
            }
            if (squash > 0)
            {
                // Squash along the driving axis, then spring back.
                squash = Mathf.Max(0, squash - Time.deltaTime);
                float k = squash / SquashTime;
                // the model's length runs along its own X, its width along Z
                if (model != null) model.localScale = Vector3.Scale(modelScale, new Vector3(1f - 0.16f * k, 1f, 1f + 0.12f * k));
                else body.transform.localScale = new Vector3(1f - 0.16f * k, 1f + 0.12f * k, 1f);
            }
            if (Config.weakSpot) UpdateWeakMarker(pos);
        }

        // Heartbeat pulse (unscaled time, so it keeps beating through hit-stop): glow, ground ring, bobbing label.
        void UpdateWeakMarker(Vector2 pos)
        {
            float t = Time.unscaledTime;
            float beat = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 6f), 3f);
            float size = Config.colliderRadius * (4.2f + 0.9f * beat);
            weakGlow.transform.SetPositionAndRotation(pos + new Vector2(0, 0.12f), Quaternion.identity);
            weakGlow.transform.localScale = new Vector3(size, size * 0.8f, 1);
            weakGlow.color = new Color(2.6f, 1.1f + 0.5f * beat, 0.25f, 0.45f + 0.3f * beat);

            float ring = Mathf.Repeat(t * 0.9f, 1f);
            float d = Mathf.Lerp(1.2f, 3.1f, ring);
            weakRing.transform.SetPositionAndRotation(pos, Quaternion.identity);
            weakRing.transform.localScale = new Vector3(d, model != null ? d : d * Art.ViewSin, 1);
            weakRing.color = new Color(3f, 1.3f, 0.3f, (1f - ring) * 0.85f);

            if (model != null) labelRoot.SetPositionAndRotation(new Vector3(pos.x, pos.y, -LabelHeight * Config.modelLength * 0.55f - 0.06f * Mathf.Sin(t * 5f)), CameraRig.Rotation);
            else labelRoot.SetPositionAndRotation(pos + LabelOffset + new Vector2(0, 0.06f * Mathf.Sin(t * 5f)), Quaternion.identity);
            label.color = Color.Lerp(new Color(1f, 0.72f, 0.2f), new Color(1f, 0.96f, 0.7f), beat);
            labelShadow.color = new Color(0, 0, 0, 0.75f);
        }

        // A bullet hit: the rules decide what it does (ConvoyChain), then call back ShowDamage / MarkDestroyed.
        public void TakeDamage(in DamageInfo info)
        {
            if (IsAlive) convoy.Hit(this, info);
        }

        public void ShowDamage(float newHpFraction)
        {
            hpFraction = newHpFraction;
            flash = FlashTime;
            squash = SquashTime;
            UpdateBar();
        }

        public void MarkDestroyed() => IsAlive = false;

        // Damaged modules smoke (and burn when nearly dead). Returns true when a puff is due; the game emits it.
        public bool TickSmoke(float dt, out bool burning)
        {
            burning = false;
            if (!IsAlive || frozen) return false;
            if (hpFraction > SmokeBelow) return false;
            smokeTimer -= dt;
            if (smokeTimer > 0) return false;
            burning = hpFraction < BurnBelow;
            smokeTimer = burning ? 0.06f : 0.11f;
            return true;
        }

        // Exhaust puff from the tail pipe every ExhaustEvery seconds while driving; the game emits it.
        public bool TickExhaust(float dt)
        {
            if (!IsAlive || frozen || Progress < 0) return false;
            exhaustTimer -= dt;
            if (exhaustTimer > 0) return false;
            exhaustTimer = ExhaustEvery * Random.Range(0.8f, 1.3f);
            return true;
        }

        // Pooled views are re-skinned on spawn: the model is rebuilt only when the module kind changes.
        void SetupModel(ModuleConfig cfg)
        {
            if (modelFor != cfg)
            {
                if (model != null) Destroy(model.gameObject);
                modelFor = cfg;
                model = Models.Spawn(cfg.modelName, transform, cfg.modelLength, cfg.modelYaw);
                modelRenderers.Clear();
                if (model != null)
                {
                    modelScale = model.localScale;
                    model.GetComponentsInChildren(modelRenderers);
                }
            }
            bool is3D = model != null;
            headlight.enabled = is3D;
            headlight.transform.localPosition = new Vector3(cfg.modelLength * 0.5f + 0.7f, 0, -0.45f);
            body.enabled = !is3D;
            shadow.enabled = !is3D;   // a model casts a real shadow
            if (!is3D) return;
            model.localScale = modelScale;
            FlashModel(false);
            bar.localScale = labelRoot.localScale = Vector3.one * Mathf.Max(1f, cfg.modelLength * 0.6f);
            // the headlight cone lies on the deck ahead of the nose and turns with the root
            beamRoot.localScale = Vector3.one;
            beamRoot.localRotation = Quaternion.identity;
            beam.localPosition = new Vector3(cfg.modelLength * 0.5f + 0.1f, 0, 0);
            beam.localRotation = Quaternion.identity;
        }

        void FlashModel(bool on)
        {
            if (on)
            {
                flashBlock ??= new MaterialPropertyBlock();
                flashBlock.SetColor(BaseColorId, FlashColor);
            }
            for (int i = 0; i < modelRenderers.Count; i++) modelRenderers[i].SetPropertyBlock(on ? flashBlock : null);
        }

        // 3/4 view: the sprite never rotates (that would tilt the perspective); the physics body does, and we show
        // the pre-rendered frame closest to its heading. The shadow stays upright too.
        void UpdateFacing()
        {
            if (frames == null || model != null) return;
            body.transform.rotation = Quaternion.identity;
            shadow.transform.rotation = Quaternion.identity;
            beamRoot.rotation = Quaternion.identity;
            float z = transform.eulerAngles.z * Mathf.Deg2Rad;
            float g = Mathf.Atan2(Mathf.Sin(z) / Art.ViewSin, Mathf.Cos(z));
            beam.localPosition = new Vector3(Mathf.Cos(g), Mathf.Sin(g), 0) * BeamStart;
            beam.localRotation = Quaternion.Euler(0, 0, g * Mathf.Rad2Deg);
            int f = Art.UnitFrame(transform.eulerAngles.z);
            if (f == frame) return;
            frame = f;
            body.sprite = frames[f];
        }

        // Burnt hull for the wreck, facing the way the module died (null without a sheet).
        public Sprite WreckSprite => burntFrames != null ? burntFrames[Art.UnitFrame(transform.eulerAngles.z)] : null;

        void UpdateBar()
        {
            float f = Mathf.Clamp01(hpFraction);
            barFill.localScale = new Vector3(BarWidth * f, 0.08f, 1);
            barFillSr.color = Color.Lerp(Palette.Danger, Palette.HpFull, f);
        }
    }
}

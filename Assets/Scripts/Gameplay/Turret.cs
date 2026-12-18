using System;
using UnityEngine;

namespace StopConvoy
{
    // Rotates toward the aim point and fires while aiming. Knows nothing about bullets or pools:
    // it raises Fired(muzzle, velocity) and the game spawns the projectile.
    //
    // 3/4 view (Tools/blender/props.py): the base is one sprite, the head is a sheet of 32 pre-rendered directions.
    // Aim is kept as a screen angle; the frame is picked by the matching ground angle (the camera squashes depth),
    // and the twin barrels fire alternately from their projected muzzle points.
    public sealed class Turret : MonoBehaviour
    {
        const int HeadDirs = 32;
        const float Scale = 1.6f;                                    // the hero piece reads bigger than the convoy
        const float FrameWidth = 4.8f * Art.UnitsPerMetre;         // props.py TURRET_ORTHO
        const float MuzzleX = 1.95f, MuzzleZ = 1.0f, BarrelY = 0.24f; // props.py, metres
        const float IdleAfter = 1.2f, IdleSweep = 38f, IdleSpeed = 0.7f;
        const float HeatPerShot = 0.055f, HeatDecay = 0.4f;
        static readonly Color HeatColor = new Color(3f, 0.9f, 0.25f);

        // 3D turret (Resources/Models/tripo_turret): the whole gun turns about the deck normal; barrels are 1 unit ahead.
        const string ModelName = "tripo_turret";
        const float ModelLength = 2.1f, BarrelReach = 1.2f, BarrelSide = 0.22f;   // in the turret's own (unscaled) units
        Transform model;
        Quaternion modelRest;

        TurretConfig cfg;
        TurretStats stats;
        SpriteRenderer headSr;
        Sprite[] headFrames;
        Sprite fallbackHead;
        readonly SpriteRenderer[] heatGlow = new SpriteRenderer[2];
        SpriteRenderer neonRing, neonGlow;
        float aim = 90f;            // screen angle, degrees, 0 = +X, counter-clockwise
        float fireCooldown, recoil, idleTime, idleClock, sinceShot = 9f;
        int barrel, frame;

        public event Action<Vector2, Vector2> Fired;

        public float Heat { get; private set; }
        public float SinceShot => sinceShot;
        public Vector2 AimDir => new Vector2(Mathf.Cos(aim * Mathf.Deg2Rad), Mathf.Sin(aim * Mathf.Deg2Rad));
        public Vector2 LastMuzzle { get; private set; }
        public bool IsAiming { get; private set; }

        // The gun's pivot on screen (the head sits MuzzleZ metres above the base). Aiming is measured from here,
        // so a bullet leaving a muzzle along AimDir passes through the aim point, and so does the laser sight.
        public Vector2 AimOrigin => model != null ? (Vector2)transform.position : (Vector2)transform.position + Art.Project(0, 0, MuzzleZ) * Scale;
        // Where the laser sight starts: between the two muzzles.
        public Vector2 SightStart => model != null ? AimOrigin + AimDir * (BarrelReach * Scale)
                                                   : AimOrigin + AimDir * (MuzzleX * Art.UnitsPerMetre * Scale * SightScale());

        // Shell ejection port on the right side of the head, and the direction casings fly.
        public Vector2 EjectPort => (Vector2)transform.position + ((model != null ? Vector2.zero : Art.Project(0, 0, 1.0f)) + Right * 0.35f) * Scale;
        public Vector2 EjectDir => (Right - AimDir * 0.35f).normalized;
        Vector2 Right => new Vector2(AimDir.y, -AimDir.x);

        public static Turret Build(Transform parent, Vector2 position, TurretConfig cfg, in TurretStats stats)
        {
            var go = new GameObject("Turret");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * Scale;
            var t = go.AddComponent<Turret>();
            t.cfg = cfg;
            t.stats = stats;

            var baseSprite = Art.LoadProp("turret_base", FrameWidth) ?? Art.Load("turret_base", 2.3f);
            t.headFrames = Art.LoadSheet("Props/turret_head", "Props/Normals/turret_head_n", 8, 4, FrameWidth);
            if (t.headFrames == null) t.fallbackHead = Art.Load("turret_head", 1.3f, new Vector2(0.5f, 0.36f));
            var shadow = Sprite(go.transform, "Shadow", Art.Glow(), Art.UnlitMat, SortLayers.Default, -6);
            shadow.color = new Color(0, 0, 0.02f, 0.6f);
            shadow.transform.localScale = new Vector3(2.6f, 2.6f * Art.ViewSin, 1);
            // neon pad under the turret: a bright cyan ring + soft glow that breathe (and flare on each shot)
            t.neonGlow = Sprite(go.transform, "NeonGlow", Art.Glow(), Art.UnlitMat, SortLayers.Default, -5);
            t.neonGlow.transform.localScale = new Vector3(3.4f, 3.4f * Art.ViewSin, 1);
            t.neonRing = Sprite(go.transform, "NeonRing", Art.Ring(), Art.UnlitMat, SortLayers.Default, -4);
            t.neonRing.transform.localScale = new Vector3(2.75f, 2.75f * Art.ViewSin, 1);
            Sprite(go.transform, "Base", baseSprite, Art.SpriteMat, SortLayers.Units, 10);
            t.headSr = Sprite(go.transform, "Head", t.headFrames != null ? t.headFrames[8] : t.fallbackHead, Art.SpriteMat, SortLayers.Units, 11);
            for (int i = 0; i < 2; i++)
            {
                t.heatGlow[i] = Sprite(go.transform, "Heat", Art.Glow(), Art.UnlitMat, SortLayers.Fx, 30);
                t.heatGlow[i].transform.localScale = Vector3.one * 0.55f;
                t.heatGlow[i].color = Color.clear;
            }
            t.model = Models.Spawn(ModelName, go.transform, ModelLength);
            if (t.model != null)
            {
                // the model replaces the pre-rendered base, head and painted shadow (it casts a real one)
                t.modelRest = t.model.localRotation;
                t.headSr.enabled = false;
                shadow.enabled = false;
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>()) if (sr.name == "Base") sr.enabled = false;
            }
            t.frame = -1;
            t.UpdateView();
            return t;
        }

        static SpriteRenderer Sprite(Transform parent, string name, Sprite s, Material m, int layer, int order)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.sprite = s;
            sr.sharedMaterial = m;
            sr.sortingLayerID = layer;
            sr.sortingOrder = order;
            return sr;
        }

        // The barrel's ground length shrinks on screen when it points up or down (3/4 view).
        float SightScale()
        {
            float g = GroundAngle(aim) * Mathf.Deg2Rad;
            float c = Mathf.Cos(g), s = Mathf.Sin(g) * Art.ViewSin;
            return Mathf.Sqrt(c * c + s * s);
        }

        public void Tick(float dt, bool hasAim, Vector2 aimPoint)
        {
            sinceShot += dt;
            IsAiming = hasAim;
            if (hasAim)
            {
                idleTime = 0;
                Vector2 d = aimPoint - AimOrigin;
                float target = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                aim = Mathf.MoveTowardsAngle(aim, target, cfg.turnSpeed * dt);
                fireCooldown -= dt;
                if (fireCooldown <= 0 && Mathf.Abs(Mathf.DeltaAngle(aim, target)) < cfg.aimTolerance)
                {
                    fireCooldown = 1f / stats.FireRate;
                    Fire();
                }
            }
            else
            {
                // Idle: after a moment without a target the head slowly sweeps the field.
                idleTime += dt;
                if (idleTime > IdleAfter)
                {
                    idleClock += dt * IdleSpeed;
                    float target = 90f + Mathf.Sin(idleClock) * IdleSweep;
                    aim = Mathf.MoveTowardsAngle(aim, target, cfg.turnSpeed * 0.2f * dt);
                }
            }
            recoil = Mathf.MoveTowards(recoil, 0, dt * 1.6f);
            Heat = Mathf.Max(0, Heat - HeatDecay * dt * (sinceShot > 0.25f ? 1.6f : 1f));
            UpdateView();
        }

        // Ground angle (what the model faces) for a screen angle: undo the camera's depth squash.
        static float GroundAngle(float screenDeg)
        {
            float r = screenDeg * Mathf.Deg2Rad;
            return Mathf.Atan2(Mathf.Sin(r) / Art.ViewSin, Mathf.Cos(r)) * Mathf.Rad2Deg;
        }

        float FrameAngle(out int f)
        {
            float g = GroundAngle(aim);
            f = Mathf.RoundToInt(g / (360f / HeadDirs)) % HeadDirs;
            if (f < 0) f += HeadDirs;
            return f * (360f / HeadDirs);
        }

        Vector2 MuzzleOffset(int side)
        {
            if (model != null) return AimDir * BarrelReach + Right * (side * BarrelSide);
            float a = FrameAngle(out _) * Mathf.Deg2Rad;
            float c = Mathf.Cos(a), s = Mathf.Sin(a), y = side * BarrelY;
            return Art.Project(c * MuzzleX - s * y, s * MuzzleX + c * y, MuzzleZ);
        }

        void UpdateView()
        {
            Vector2 dir = AimDir;
            if (model != null)
            {
                // turn the gun about the deck normal (Models.Spawn leaves the barrels pointing along +X, i.e. aim = 0)
                model.localRotation = Quaternion.Euler(0, 0, aim) * modelRest;
                model.localPosition = -(Vector3)dir * (recoil * 0.9f);
            }
            else if (headFrames != null)
            {
                FrameAngle(out int f);
                if (f != frame) { frame = f; headSr.sprite = headFrames[f]; }
                headSr.transform.localPosition = -dir * (recoil * 0.9f);
            }
            else
            {
                headSr.transform.localRotation = Quaternion.Euler(0, 0, aim - 90f);
                headSr.transform.localPosition = -dir * recoil;
            }
            float breathe = 0.75f + 0.25f * Mathf.Sin(Time.time * 3f) + Mathf.Max(0, 0.4f - sinceShot) * 1.2f;
            neonRing.color = new Color(0.5f * breathe, 2.4f * breathe, 3.2f * breathe, 0.9f);
            neonGlow.color = new Color(0.2f, 0.8f, 1.2f, 0.35f * breathe);
            // Barrels glow from the muzzle back as they heat up.
            float h = Mathf.Clamp01((Heat - 0.25f) / 0.75f);
            for (int i = 0; i < 2; i++)
            {
                heatGlow[i].transform.localPosition = (Vector3)(MuzzleOffset(i == 0 ? -1 : 1) - dir * (0.12f + recoil));
                var c = HeatColor;
                c.a = h * h * 0.9f;
                heatGlow[i].color = c;
            }
        }

        void Fire()
        {
            Vector2 dir = AimDir;
            barrel ^= 1;
            Vector2 muzzle = (Vector2)transform.position + (headFrames != null || model != null ? MuzzleOffset(barrel == 0 ? -1 : 1) : dir * 1.25f) * Scale;
            Vector2 v = Quaternion.Euler(0, 0, UnityEngine.Random.Range(-cfg.spread, cfg.spread)) * dir * cfg.bulletSpeed;
            recoil = 0.13f;
            Heat = Mathf.Min(1f, Heat + HeatPerShot);
            sinceShot = 0;
            LastMuzzle = muzzle;
            Fired?.Invoke(muzzle, v);
        }

        // Damage roll: the weapon config scaled by the player's upgrades (TurretStats).
        public DamageInfo RollDamage(Vector2 point)
        {
            bool crit = UnityEngine.Random.value < stats.CritChance;
            float dmg = Mathf.Round(UnityEngine.Random.Range(stats.DamageMin, stats.DamageMax) * (crit ? stats.CritMultiplier : 1f));
            return new DamageInfo(dmg, point, crit);
        }
    }
}

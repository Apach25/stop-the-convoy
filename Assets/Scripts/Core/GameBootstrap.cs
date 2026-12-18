using System;
using UnityEngine;

namespace StopConvoy
{
    // Composition root and level loop. Owns the long-lived services (camera, pools, FX, input, HUD)
    // and rebuilds only the per-level view (road, reactor, turret) on restart.
    //
    // The level: a convoy of modules drives nose to tail at the reactor. Hold and drag to aim and fire.
    // Win = every module destroyed, lose = any module reaches the reactor, one tap restarts.
    //
    // Around the level: destroyed modules pay coins, coins buy turret upgrades on the end screen (PlayerProgress,
    // saved by ProgressStore), a win unlocks the next, tougher convoy.
    public sealed class GameBootstrap : MonoBehaviour, IConvoyListener, IProjectileListener
    {
        const float HeadStart = -0.5f;         // the head starts just before the road, off-screen
        const float AutoAdvanceDelay = 2.5f;
        const float DangerFrom = 0.6f;         // threat level where the alarm, red vignette and hot music start

        [SerializeField] GameConfig config;

        readonly LevelState level = new LevelState();
        readonly RunResult result = new RunResult();
        readonly GameStateMachine fsm = new GameStateMachine();
        readonly TimeFx timeFx = new TimeFx();

        CameraRig cameraRig;
        const int MaxRoutes = 3;
        readonly Convoy[] convoys = new Convoy[MaxRoutes];   // one per route, pooled views inside; the level uses the first `routeCount`
        readonly System.Collections.Generic.List<RoadPath> roads = new System.Collections.Generic.List<RoadPath>(MaxRoutes);
        readonly System.Collections.Generic.List<Material> roadMats = new System.Collections.Generic.List<Material>(MaxRoutes);
        int routeCount;
        ComponentPool<Projectile> projectiles;
        FxSystem fx;
        FxSystem.Style blastRingStyle;
        LightFx flashes;
        PostFx post;
        ExplosionFx explosions;
        CasingFx casings;
        DebrisFx debris;
        DecalLayer decals;
        ComboView combo;
        AmbientMotes motes;
        AimLaser laser;
        float wispTimer, coreSmokeTimer;
        HudGui hud;
        AudioService audio;   // null when GameConfig has no SoundBank
        SoundBank sfx;
        IAimInput input;
        AutoAimInput autoAim;

        Transform levelRoot;
        LevelConfig levelCfg;
        Turret turret;
        CoreReactor reactor;
        bool autoplay, botIdle;
        PlayerProgress progress;
        int levelIndex;
        float blastRadiusMul = 1f;

        void Awake()
        {
            if (config == null || config.levels.Length == 0) { Debug.LogError("[StopConvoy] GameConfig / level is not assigned"); enabled = false; return; }
            Application.targetFrameRate = 60;
            autoplay = HasArg("-autoplay") || PlayerPrefs.GetInt("autoplay", 0) == 1;
            botIdle = HasArg("-bot-idle");   // soak test of the lose path: the bot never shoots
            if (autoplay) Application.runInBackground = true;   // unattended runs must not pause when the window loses focus
            // The bot always starts a fresh career (a soak run then also measures the economy); `-wipe` does it for a human.
            if (autoplay || HasArg("-wipe")) ProgressStore.Wipe();
            progress = ProgressStore.Load();
            levelIndex = progress.Level;
            if (int.TryParse(ArgValue("-level"), out int startLevel)) levelIndex = Mathf.Max(0, startLevel - 1);   // debug: jump to a level

            cameraRig = new CameraRig();
            post = new PostFx();
            // Art direction: a dark gunmetal deck under a dim key light, so the convoy, the neon road edges, the tracers
            // and the fire are the brightest things on screen.
            SceneLights.Setup(transform);
            BuildFloor();

            var poolRoot = new GameObject("Pools").transform;
            for (int i = 0; i < MaxRoutes; i++) convoys[i] = new Convoy(poolRoot, this);
            projectiles = new ComponentPool<Projectile>(Projectile.Create, poolRoot, prewarm: 24, maxSize: 96);
            fx = new FxSystem(poolRoot);
            blastRingStyle = new FxSystem.Style(Art.UnlitMat, SortLayers.Fx, 26);
            flashes = new LightFx(poolRoot, 12);
            explosions = new ExplosionFx(poolRoot);
            casings = new CasingFx(poolRoot);
            debris = new DebrisFx(poolRoot);
            decals = new DecalLayer(poolRoot, 32);
            combo = new ComboView(poolRoot, Vector2.zero);
            motes = new AmbientMotes(poolRoot);
            laser = new AimLaser(poolRoot);
            NumberStrings.Plain(0);   // build the damage-number string table now, not on the first hit

            if (autoplay) input = autoAim = new AutoAimInput();
            else input = new PointerAimInput(cameraRig.Camera);

            fsm.StateChanged += OnStateChanged;
            if (config.sound != null) { sfx = config.sound; audio = new AudioService(transform, sfx); }

            hud = gameObject.AddComponent<HudGui>();
            hud.Bind(level, fsm, progress, result);
            hud.SetInput(input);
            hud.StartOnboardingIfFirstRun(autoplay, HasArg("-onboarding") || HasArg("-wipe"));   // debug: show the card again
            hud.ContinueRequested += Continue;
            hud.UpgradeRequested += BuyUpgrade;

            if (autoplay || HasArg("-perf"))
            {
                gameObject.AddComponent<PerfProbe>();
                PerfProbe.Context = () => $"modules={level.Alive} bullets={projectiles.Active.Count}/{projectiles.CountAll} fx={fx.ActiveCount} state={fsm.Current}";
            }
            string shots = ArgValue("-shots");
            if (shots != null)
            {
                var probe = gameObject.AddComponent<ShotProbe>();
                probe.Dir = shots;
                if (float.TryParse(ArgValue("-shotEvery"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float every)) probe.Every = every;
                // -shotFrom/-shotTo <seconds>: only this window of the run (a dense series around one explosion)
                if (float.TryParse(ArgValue("-shotFrom"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float from)) probe.From = from;
                if (float.TryParse(ArgValue("-shotTo"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float to)) probe.To = to;
            }

            StartLevel();
        }

        void OnDestroy()
        {
            (input as IDisposable)?.Dispose();
            timeFx.Reset();   // never leave the app in slow motion
        }

        static bool HasArg(string a) => Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0;

        static string ArgValue(string a)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, a);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        // The deck: one big lit quad just behind the play plane (z = 0), tiled with the plating texture and its
        // normal map, so the key light, the lamps and every muzzle flash and explosion really light it.
        void BuildFloor()
        {
            const float Width = 90f, Height = 150f, Tile = 20f;   // the texture is a mirrored 2x2 of 10-unit plate groups
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);   // faces -Z, towards the camera
            Destroy(go.GetComponent<Collider>());
            go.name = "Deck";
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0, 40f, 0.05f);
            go.transform.localScale = new Vector3(Width, Height, 1);
            // scratched gunmetal plating (Tools/concepts/b/deck.jpg -> Resources/Models/deck_c/_n, material by ModelSetup)
            var mat = Resources.Load<Material>("Models/Materials/deck") ?? Resources.Load<Material>("Materials/DeckLit");
            if (mat == null) { Debug.LogError("[StopConvoy] Missing the deck material"); return; }
            mat.SetTextureScale("_BaseMap", new Vector2(Width / Tile, Height / Tile));
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- level lifecycle

        // Start and restart are the same call: everything per-run goes back to its pool or is rebuilt,
        // the services survive. LevelState.Reset + ConvoyChain.Reset are the whole of the run's state.
        void StartLevel()
        {
            for (int i = 0; i < MaxRoutes; i++) convoys[i].Clear();
            projectiles.ReleaseAll();
            fx.ReleaseAll();
            flashes.ReleaseAll();
            explosions.Clear();
            casings.Clear();
            debris.Clear();
            decals.Clear();
            combo.Reset();
            timeFx.Reset();
            cameraRig.Reset();
            laser.Hide();
            audio?.ResetLevel();
            if (levelRoot != null) Destroy(levelRoot.gameObject);
            foreach (var mat in roadMats) if (mat != null) Destroy(mat);
            roadMats.Clear();
            roads.Clear();

            levelCfg = config.LevelAt(levelIndex, out float hpMul);
            levelRoot = new GameObject("Level").transform;
            routeCount = Mathf.Min(MaxRoutes, levelCfg.routes.Length);
            for (int i = 0; i < routeCount; i++)
            {
                var path = new RoadPath(levelCfg.routes[i].road, levelCfg.cornerRadius);
                roads.Add(path);
                roadMats.Add(RoadView.Build(levelRoot, path));
                // every convoy drives out of its own hangar at the far end of its road
                Vector2 mouth = path.Eval(0, out var outward);
                BaseGate.Build(levelRoot, mouth, outward);
            }
            WallView.Build(levelRoot, roads, levelCfg.viewScale);
            cameraRig.SetScale(levelCfg.viewScale);
            laser.SetScale(levelCfg.viewScale);
            reactor = CoreReactor.Build(levelRoot, levelCfg.corePosition);
            turret = Turret.Build(levelRoot, levelCfg.turretPosition, config.turret, new TurretStats(config.turret, progress));
            combo.MoveTo(levelCfg.turretPosition + new Vector2(0, 2.5f));
            turret.Fired += FireProjectile;
            autoAim?.SetLevel(turret.AimOrigin, config.turret.bulletSpeed);

            int blast = progress.UpgradeLevel(UpgradeId.Blast);
            blastRadiusMul = Upgrades.BlastRadiusMul(blast);
            int modules = 0;
            for (int i = 0; i < routeCount; i++)
            {
                var route = levelCfg.routes[i];
                // a delayed convoy simply starts further back along its (extrapolated) road
                convoys[i].Begin(levelCfg, route, roads[i], HeadStart - route.startDelay * levelCfg.speed, hpMul, Upgrades.BlastDamageMul(blast), blastRadiusMul);
                modules += convoys[i].Chain.Count;
            }
            level.Reset(modules);
            result.Begin(levelIndex);
            audio?.Play(sfx.waveHorn, Vector2.zero);
            fsm.TryTransition(GameState.Playing);
        }

        // The end screen's one big button: the next level after a win, the same one again after a loss.
        void Continue()
        {
            if (!fsm.IsFinished) return;
            audio?.PlayUi(sfx.click);
            levelIndex = progress.Level;
            StartLevel();
        }

        void BuyUpgrade(UpgradeId id)
        {
            if (!fsm.IsFinished || !progress.TryBuy(id)) return;
            ProgressStore.Save(progress);
            audio?.PlayUi(sfx.click);
            Haptics.Play(Haptics.Kind.Medium);
        }

        // The run is over: bank what it earned. Coins for destroyed modules are kept after a loss too,
        // so every attempt moves the player towards the next upgrade.
        void FinishRun(bool won)
        {
            int stars = 0, bonus = 0;
            bool first = false;
            if (won)
            {
                stars = Rewards.Stars(level.Threat);
                first = progress.CompleteLevel(levelIndex, stars);
                bonus = Rewards.ForWin(stars, first);
            }
            result.Finish(won, stars, bonus, first);
            progress.AddCoins(result.Total);
            ProgressStore.Save(progress);
        }

        // Unattended runs spend their coins too (cheapest upgrade first), so a soak run exercises the whole loop.
        void BotShop()
        {
            for (;;)
            {
                int best = -1, bestCost = int.MaxValue;
                for (int i = 0; i < Upgrades.Count; i++)
                {
                    int cost = Upgrades.Cost((UpgradeId)i, progress.UpgradeLevel((UpgradeId)i));
                    if (cost >= 0 && cost <= progress.Coins && cost < bestCost) { best = i; bestCost = cost; }
                }
                if (best < 0) break;
                progress.TryBuy((UpgradeId)best);
            }
            ProgressStore.Save(progress);
        }

        void OnStateChanged(GameState from, GameState to)
        {
            if (to == GameState.Won || to == GameState.Lost) FinishRun(to == GameState.Won);
            if (Debug.isDebugBuild) Debug.Log($"[StopConvoy] {from} -> {to}  level={levelIndex + 1} t={level.Elapsed:0.0}s destroyed={level.Destroyed}/{level.Total} threat={level.Threat:0.00} routes={routeCount} road={roads[0].Length:0.0} earned={result.Total} coins={progress.Coins} up={progress.UpgradeLevel(UpgradeId.Damage)}/{progress.UpgradeLevel(UpgradeId.FireRate)}/{progress.UpgradeLevel(UpgradeId.Crit)}/{progress.UpgradeLevel(UpgradeId.Blast)}");
            if (to == GameState.Won || to == GameState.Lost) audio?.SetEnded(true);
            if (to == GameState.Won) audio?.PlayUi(sfx.win);
            if (to == GameState.Lost)
            {
                Boom(levelCfg.corePosition, 3f);
                flashes.Flash(levelCfg.corePosition, new Color(1f, 0.45f, 0.2f), 7f, 4f, 0.8f);
                cameraRig.Shake(1f);
                cameraRig.Focus(levelCfg.corePosition, 0.8f, 0.9f);
                timeFx.HitStop(0.1f);
                timeFx.SlowMo(1.4f, 0.25f);
                post.Kick(1f);
                Haptics.Play(Haptics.Kind.Heavy);
                reactor.SetDestroyed();
                audio?.PlayUi(sfx.lose);
                audio?.Play(sfx.explosion, levelCfg.corePosition, 1f, 0.8f);
                for (int i = 0; i < routeCount; i++) convoys[i].Freeze();
            }
        }

        // ---------------------------------------------------------------- loop

        // The convoy moves in the physics step (kinematic bodies, interpolated for rendering).
        void FixedUpdate()
        {
            if (!fsm.IsPlaying) return;
            for (int i = 0; i < routeCount; i++) convoys[i].FixedTick(Time.fixedDeltaTime);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float realDt = Time.unscaledDeltaTime;
            if (hud.Blocking && autoplay && hud.OnboardTime > 4f) hud.DismissOnboarding();   // demo runs: the bot reads the card and presses START
            if (hud.Blocking) { Time.timeScale = 0f; return; }   // the "how to play" card holds the level
            timeFx.Tick(realDt);
            fsm.Tick(realDt);

            bool aiming = false;
            if (fsm.IsPlaying)
            {
                aiming = input.TryGetAim(out var aim) && !botIdle;
                turret.Tick(dt, aiming, aim);
                UpdateThreat(dt);
                EmitDamageSmoke(dt);
                EmitExhaust(dt);

                // The two rules of the level.
                if (level.Breached) fsm.TryTransition(GameState.Lost);
                else if (level.IsCleared) fsm.TryTransition(GameState.Won);
            }
            else
            {
                turret.Tick(dt, false, default);
                // The end screen's button calls Continue(); the bot shops and presses it by itself.
                if (autoplay && fsm.IsFinished && fsm.TimeInState > AutoAdvanceDelay) { BotShop(); Continue(); }
            }

            laser.Tick(realDt, aiming, turret.SightStart, turret.AimDir);
            EmitTurretWisps(dt);
            EmitCoreSmoke(dt);
            motes.Tick(dt);
            fx.Tick(dt);
            casings.Tick(dt);
            debris.Tick(dt);
            flashes.Tick(dt);
            combo.Tick(dt);

            // The closer the convoy, the louder the game: red pulsing vignette, alarm, hot music layer, reactor on alert.
            float danger = fsm.Current == GameState.Lost ? 1f
                         : fsm.IsPlaying ? Mathf.Clamp01((level.Threat - DangerFrom) / (1f - DangerFrom)) : 0f;
            post.SetDanger(danger);
            post.Tick(realDt);
            reactor.SetAlarm(fsm.IsPlaying ? danger : 0f);
            if (audio != null)
            {
                audio.SetAlarm(fsm.IsPlaying && danger > 0 ? Mathf.Lerp(0.45f, 1f, danger) : 0f);
                audio.SetIntensity(danger > 0 ? 1f : 0f);
                audio.SetTempo(danger > 0 ? sfx.lastWaveTempo : 1f);
                audio.Tick(realDt);
            }
            cameraRig.Tick(realDt);
        }

        // Threat = how far the most advanced module (of any convoy) has got, 0 (entering its road) .. 1 (at the reactor).
        void UpdateThreat(float dt)
        {
            float threat = -1f, minLeft = float.MaxValue;
            for (int i = 0; i < routeCount; i++)
            {
                var chain = convoys[i].Chain;
                int lead = chain.LeadIndex;
                if (lead < 0) continue;
                float left = Mathf.Max(0, chain.Goal - chain.Progress(lead));
                threat = Mathf.Max(threat, Mathf.Clamp01(1f - left / chain.Goal));
                minLeft = Mathf.Min(minLeft, left);
            }
            if (threat < 0) { level.Tick(dt, level.Threat, level.MetresLeft); return; }   // all convoys gone: keep the last reading
            level.Tick(dt, threat, Mathf.CeilToInt(minLeft / Art.UnitsPerMetre));
        }

        // ---------------------------------------------------------------- combat

        void FireProjectile(Vector2 muzzle, Vector2 velocity)
        {
            projectiles.Get().Launch(muzzle, velocity, config.turret.bulletLifetime * levelCfg.viewScale, this);
            fx.MuzzleFlash(muzzle);
            casings.Eject(turret.EjectPort, turret.EjectDir);
            audio?.Play(sfx.shot, muzzle);
            audio?.Play(sfx.casing, turret.EjectPort);
            cameraRig.Shake(0.04f);
            Haptics.Play(Haptics.Kind.Light);
            flashes.Flash(muzzle, new Color(1f, 0.78f, 0.4f), 2.6f, 1.8f, 0.07f);
        }

        public bool OnProjectileHit(Projectile p, IDamageable target, Vector2 point)
        {
            if (!fsm.IsPlaying) return false;   // after the end bullets fly through
            var dmg = turret.RollDamage(point);
            fx.Sparks(point);
            flashes.Flash(point, new Color(1f, 0.7f, 0.35f), 1.3f, 1.2f, 0.08f);
            int n = (int)dmg.Amount;
            fx.Number(point + new Vector2(UnityEngine.Random.Range(-0.3f, 0.3f), 0.3f),
                      dmg.IsCrit ? NumberStrings.Crit(n) : NumberStrings.Plain(n),
                      dmg.IsCrit ? new Color(1f, 0.85f, 0.2f) : Color.white, dmg.IsCrit ? 1.35f : 1f);
            audio?.Play(sfx.hit, point, dmg.IsCrit ? 1.4f : 1f, dmg.IsCrit ? 0.82f : 1f);
            combo.Hit();
            projectiles.Release(p);
            target.TakeDamage(dmg);   // last: it may destroy the module and end the level
            return true;
        }

        public void OnProjectileExpired(Projectile p)
        {
            if (fsm.IsPlaying) combo.Miss();   // a bullet that hit nothing breaks the streak
            projectiles.Release(p);
        }

        // ---------------------------------------------------------------- convoy events

        // Bullet hits are answered in OnProjectileHit (it knows about crits); here only the blast wave arriving.
        public void OnModuleDamaged(ConvoyModule m, float amount, DamageSource source)
        {
            if (source != DamageSource.Blast) return;
            Vector2 pos = m.transform.position;
            fx.Sparks(pos);
            explosions.Play(pos, 0.7f);
            flashes.Flash(pos, new Color(1f, 0.55f, 0.2f), 2.2f, 2.2f, 0.2f);
            fx.Number(pos + new Vector2(0, 0.5f), NumberStrings.Minus((int)amount), new Color(1f, 0.6f, 0.15f), 1.6f);
            audio?.Play(sfx.hit, pos, 1.4f, 0.7f);
        }

        public void OnModuleDestroyed(ConvoyModule m, DamageSource source)
        {
            var cfg = m.Config;
            Vector2 pos = m.transform.position;
            Boom(pos, cfg.explosionSize);
            // Bigger modules: louder and deeper (on top of the bank's random pitch and 4 variations).
            audio?.Play(sfx.explosion, pos, Mathf.Lerp(0.75f, 1f, cfg.explosionSize - 0.6f), 1f / Mathf.Sqrt(Mathf.Max(0.5f, cfg.explosionSize)));
            debris.Burst(pos, cfg.debrisCount + 3, Mathf.Clamp(cfg.explosionSize, 0.8f, 1.5f));
            flashes.Flash(pos, new Color(1f, 0.55f, 0.22f), 3.2f * cfg.explosionSize, 3f, 0.4f);
            cameraRig.Shake(cfg.screenShake * 1.4f);
            post.Kick(cfg.screenShake * 0.8f);
            if (cfg.hitStop > 0) timeFx.HitStop(cfg.hitStop);
            Haptics.Play(cfg.hitStop > 0 ? Haptics.Kind.Heavy : Haptics.Kind.Medium);
            // Coins pop out of the wreck; a module taken out by the weak spot's blast pays double.
            bool byBlast = source == DamageSource.Blast;
            int coins = Rewards.ForModule(m.MaxHp, byBlast);
            result.AddKill(coins);
            fx.Number(pos + new Vector2(0, 0.9f), NumberStrings.Coins(coins), new Color(1f, 0.84f, 0.25f), byBlast ? 1.7f : 1.3f);
            level.RegisterDestroyed();   // after the coins: the HUD refreshes on this

            // Final kill cam: the last module goes out in slow motion with a zoom.
            if (level.IsCleared)
            {
                timeFx.SlowMo(1.1f, 0.2f);
                cameraRig.Focus(pos, 0.78f, 0.7f);
                post.Kick(0.6f);
            }
        }

        // The weak spot went off: the moment of the level. A ring shows how far the blast reaches; the damage
        // itself arrives at each neighbour a beat later (ConvoyChain delays it by distance).
        public void OnWeakSpotBlast(ConvoyModule m)
        {
            var cfg = m.Config;
            Vector2 pos = m.transform.position;
            float radius = cfg.blastRadius * blastRadiusMul;
            float reach = radius * 2f;   // ring sprite is 1 unit across
            float travel = radius * levelCfg.blastDelayPerUnit + 0.12f;
            fx.Emit(Art.Ring(), blastRingStyle, pos, Vector2.zero, travel, 0.8f, reach, new Color(3.4f, 1.6f, 0.4f, 0.95f), 0);
            fx.Emit(Art.Glow(), blastRingStyle, pos, Vector2.zero, 0.22f, reach * 0.35f, reach * 0.75f, new Color(3f, 2f, 0.9f, 0.8f), 0);
            fx.Number(pos + new Vector2(0, 1.1f), "CHAIN BLAST!", new Color(1f, 0.8f, 0.25f), 1.9f);
            flashes.Flash(pos, new Color(1f, 0.6f, 0.2f), radius * 1.8f, 5f, 0.5f);
            audio?.Play(sfx.explosion, pos, 1f, 0.62f);
            cameraRig.Shake(0.75f);
            post.Kick(1f);
            timeFx.HitStop(0.09f);
            Haptics.Play(Haptics.Kind.Heavy);
        }

        public void OnModuleReachedReactor(ConvoyModule m)
        {
            level.RegisterBreach();   // Update() turns it into the Lost state
            audio?.Play(sfx.coreHit, levelCfg.corePosition);
        }

        // ---------------------------------------------------------------- effects

        void Boom(Vector2 p, float size)
        {
            explosions.Play(p, size * 1.5f);   // big, volumetric: the fireball towers over the hulls
            decals.Scorch(p, size);
        }

        void EmitExhaust(float dt)
        {
            for (int c = 0; c < routeCount; c++)
            {
                var list = convoys[c].Active;
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    if (!e.TickExhaust(dt)) continue;
                    Vector2 back = -(Vector2)e.transform.right;
                    explosions.Exhaust((Vector2)e.transform.position + back * (e.Config.colliderRadius + 0.25f) + new Vector2(0, 0.12f),
                                       back * 0.5f + new Vector2(0, 0.25f));
                }
            }
        }

        // Hot barrels smoke for a moment after a long burst.
        void EmitTurretWisps(float dt)
        {
            if (turret.Heat < 0.45f || turret.SinceShot < 0.2f) return;
            wispTimer -= dt;
            if (wispTimer > 0) return;
            wispTimer = Mathf.Lerp(0.18f, 0.06f, turret.Heat);
            explosions.Wisp(turret.LastMuzzle - turret.AimDir * 0.2f);
        }

        // A destroyed reactor keeps burning on the end screen.
        void EmitCoreSmoke(float dt)
        {
            if (fsm.Current != GameState.Lost) return;
            coreSmokeTimer -= dt;
            if (coreSmokeTimer > 0) return;
            coreSmokeTimer = 0.05f;
            Vector2 p = reactor.OrbPosition + UnityEngine.Random.insideUnitCircle * 0.35f;
            explosions.Smoke(p, new Vector2(UnityEngine.Random.Range(-0.2f, 0.2f), 0.9f), true);
        }

        void EmitDamageSmoke(float dt)
        {
            for (int c = 0; c < routeCount; c++)
            {
                var list = convoys[c].Active;
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    if (!e.TickSmoke(dt, out bool burning)) continue;
                    Vector2 back = -(Vector2)e.transform.right;
                    explosions.Smoke((Vector2)e.transform.position + back * 0.35f, back * 0.6f, burning);
                }
            }
        }
    }
}

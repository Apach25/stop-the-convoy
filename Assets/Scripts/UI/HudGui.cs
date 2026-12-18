using System;
using UnityEngine;

namespace StopConvoy
{
    // Temporary IMGUI HUD (to be replaced with uGUI + TextMeshPro):
    // header with the goal (modules destroyed), the pressure (how far the convoy is from the reactor) and the
    // clock, the level and the wallet; an opening banner that names the weak spot; an end panel with stars,
    // the coins earned, the upgrade shop and one big button (next level / try again).
    // Reads LevelState / GameStateMachine; strings are rebuilt only when LevelState.Changed fires.
    public sealed class HudGui : MonoBehaviour
    {
        const float RefWidth = 1080f, HeaderH = 168f, EndH = 1150f;
        static readonly Color Ink = new Color(0.02f, 0.05f, 0.08f);
        static readonly Color Label = new Color(0.55f, 0.82f, 0.92f);

        LevelState level;
        GameStateMachine fsm;
        IAimInput input;
        PlayerProgress progress;
        RunResult result;

        // The end screen's big button (next level / try again) and a tap on an upgrade card.
        public event Action ContinueRequested;
        public event Action<UpgradeId> UpgradeRequested;

        string levelText, coinsText, earnedText = "+0";
        int earnedShown = -1;
        readonly string[] cardLevel = new string[Upgrades.Count], cardValue = new string[Upgrades.Count], cardPrice = new string[Upgrades.Count];
        readonly int[] cardCost = new int[Upgrades.Count], shownLevel = new int[Upgrades.Count];
        readonly float[] cardPop = new float[Upgrades.Count];
        float shownEarned, earnPop, buyPop;
        Texture2D coin;
        GUIStyle sPlate, sPrice, sWallet;

        string killedText, killedShadow, coreText, timeText, resultText;
        const string BannerText = "STOP THE CONVOY", BannerSub = "HIT THE WEAK SPOT: ITS BLAST DAMAGES THE NEIGHBOURS";
        int lastKilled = -1;
        float shownSafe = 1, killPop, banner = 99f;

        Texture2D white, panel, pill, glow, star, starEmpty;
        Texture2D enemyIcon, coreIcon, tankerIcon;

        // First launch: a "how to play" card over the paused game (GameBootstrap holds time while Blocking).
        const string OnboardedKey = "sc_onboarded", HapticsKey = "sc_haptics";
        public bool Blocking { get; private set; }
        float onboardTime;

        public void StartOnboardingIfFirstRun(bool skip, bool force)
        {
            Haptics.Enabled = PlayerPrefs.GetInt(HapticsKey, 1) == 1;
            Blocking = force || (!skip && PlayerPrefs.GetInt(OnboardedKey, 0) == 0);
            onboardTime = 0;
        }

        void ToggleHaptics()
        {
            Haptics.Enabled = !Haptics.Enabled;
            PlayerPrefs.SetInt(HapticsKey, Haptics.Enabled ? 1 : 0);
            PlayerPrefs.Save();
            Haptics.Play(Haptics.Kind.Medium);   // feel it switch on
        }
        GUIStyle sLabel, sLabelRight, sCount, sCountRight, sBarText, sTitle, sBody, sButton, sHint, sBanner, sBannerSub, sPanel, sPill;

        public void Bind(LevelState level, GameStateMachine fsm, PlayerProgress progress, RunResult result)
        {
            this.level = level;
            this.fsm = fsm;
            this.progress = progress;
            this.result = result;
            for (int i = 0; i < Upgrades.Count; i++) shownLevel[i] = progress.UpgradeLevel((UpgradeId)i);
            level.Changed += Refresh;
            progress.Changed += Refresh;
            fsm.StateChanged += (_, to) =>
            {
                if (to == GameState.Playing) { banner = 0; shownSafe = 1; lastKilled = 0; killPop = 0; }
                else if (to == GameState.Won || to == GameState.Lost) { shownEarned = 0; earnPop = 0; }
                Refresh();
            };
            Refresh();
        }

        public void SetInput(IAimInput aimInput) => input = aimInput;

        void OnDestroy()
        {
            if (level != null) level.Changed -= Refresh;
            if (progress != null) progress.Changed -= Refresh;
        }

        void Refresh()
        {
            killedText = $"{level.Destroyed}<size=34><color=#7fb8c8> / {level.Total}</color></size>";
            killedShadow = $"{level.Destroyed}<size=34> / {level.Total}</size>";
            coreText = level.Breached ? "BREACHED" : level.MetresLeft >= 0 ? $"{level.MetresLeft} m" : "";
            timeText = $"{level.Seconds}<size=34><color=#7fb8c8> s</color></size>";
            resultText = fsm.Current == GameState.Won
                ? $"LEVEL {result.LevelIndex + 1} CLEARED IN {level.Elapsed:0.0} S"
                : $"LEVEL {result.LevelIndex + 1}: DESTROYED {level.Destroyed} OF {level.Total}";
            levelText = $"LEVEL {result.LevelIndex + 1}";
            // while playing the wallet already shows what the run has earned so far (it is banked when the run ends)
            coinsText = (progress.Coins + (fsm.IsPlaying ? result.KillCoins : 0)).ToString();
            for (int i = 0; i < Upgrades.Count; i++)
            {
                var id = (UpgradeId)i;
                int lv = progress.UpgradeLevel(id);
                if (lv > shownLevel[i]) { cardPop[i] = 1f; buyPop = 1f; }
                shownLevel[i] = lv;
                cardCost[i] = Upgrades.Cost(id, lv);
                cardLevel[i] = $"LV {lv}";
                cardPrice[i] = cardCost[i].ToString();
                cardValue[i] = cardCost[i] < 0
                    ? $"+{Upgrades.Percent(id, lv)}%"
                    : $"+{Upgrades.Percent(id, lv)}%<size=34><color=#6fe08a>  > +{Upgrades.Percent(id, lv + 1)}%</color></size>";
            }
            if (level.Destroyed > lastKilled) killPop = 1f;
            lastKilled = level.Destroyed;
        }

        // ---------------------------------------------------------------- textures & styles (built once)

        static Texture2D Tex(int w, int h, Func<float, float, Color> f)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f(x + 0.5f, y + 0.5f);
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        // Rounded panel for 9-slicing: dark gradient body, bright 2 px rim, soft inner top highlight.
        static Texture2D RoundedPanel(int size, float radius, Color top, Color bottom, Color rim)
        {
            float h = size * 0.5f;
            return Tex(size, size, (x, y) =>
            {
                float sd = Art.SdRound(x - h, y - h, h - 1, h - 1, radius);
                float a = Mathf.Clamp01(0.5f - sd);
                Color c = Color.Lerp(bottom, top, y / size);
                c = Color.Lerp(c, rim, Mathf.Clamp01(1f - Mathf.Abs(sd + 1.5f) / 1.5f));
                c.a *= a;
                return c;
            });
        }

        // Five-pointed star (straight edges), point up.
        static Texture2D Star(int size, Color fill, Color edge)
        {
            float h = size * 0.5f, R = h * 0.95f, r = R * 0.45f;
            float seg = 2f * Mathf.PI / 5f;
            var O = new Vector2(R, 0);
            var I = new Vector2(r * Mathf.Cos(seg / 2), r * Mathf.Sin(seg / 2));
            var e = I - O;
            var n = new Vector2(e.y, -e.x).normalized;
            return Tex(size, size, (x, y) =>
            {
                float px = x - h, py = y - h;
                float ang = Mathf.Repeat(Mathf.Atan2(py, px) - Mathf.PI / 2, seg);
                if (ang > seg / 2) ang = seg - ang;
                float rad = Mathf.Sqrt(px * px + py * py);
                var p = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
                float sd = Vector2.Dot(p - O, n);
                Color c = Color.Lerp(fill, edge, Mathf.Clamp01((sd + 7f) / 4f));
                c.a = Mathf.Clamp01(0.5f - sd);
                return c;
            });
        }

        void InitStyles()
        {
            if (white != null) return;
            white = Texture2D.whiteTexture;
            panel = RoundedPanel(64, 18, new Color(0.08f, 0.15f, 0.2f, 0.96f), new Color(0.03f, 0.06f, 0.09f, 0.96f), new Color(0.3f, 0.85f, 1f, 0.9f));
            pill = RoundedPanel(32, 14, new Color(0.02f, 0.04f, 0.06f, 0.95f), new Color(0.02f, 0.03f, 0.05f, 0.95f), new Color(0.2f, 0.35f, 0.42f, 1f));
            glow = Tex(64, 64, (x, y) => { float d = Mathf.Clamp01(1f - new Vector2(x - 32, y - 32).magnitude / 32f); return new Color(1, 1, 1, d * d); });
            star = Star(128, new Color(1f, 0.82f, 0.2f), new Color(0.6f, 0.3f, 0.02f));
            starEmpty = Star(128, new Color(0.12f, 0.18f, 0.22f), new Color(0.05f, 0.08f, 0.1f));
            // gold coin: dark rim, bright face, a lighter inner disc
            coin = Resources.Load<Texture2D>("Sprites/Icons/icon_coin");
            if (coin == null) coin = Tex(64, 64, (x, y) =>
            {
                float d = new Vector2(x - 32, y - 32).magnitude;
                Color c = d > 27 ? new Color(0.62f, 0.36f, 0.04f) : d > 18 ? new Color(1f, 0.74f, 0.14f) : new Color(1f, 0.9f, 0.45f);
                c.a = Mathf.Clamp01(31f - d);
                return c;
            });

            // rendered from the game's own models (Tools/blender/icons.py)
            enemyIcon = Resources.Load<Texture2D>("Sprites/Icons/icon_truck");
            coreIcon = Resources.Load<Texture2D>("Sprites/Icons/icon_reactor");
            tankerIcon = Resources.Load<Texture2D>("Sprites/Icons/icon_tanker");

            sPanel = new GUIStyle { border = new RectOffset(20, 20, 20, 20) };
            sPanel.normal.background = panel;
            sPill = new GUIStyle { border = new RectOffset(14, 14, 14, 14) };
            sPill.normal.background = pill;

            sLabel = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, richText = true, wordWrap = false };
            sLabel.normal.textColor = Label;
            sLabelRight = new GUIStyle(sLabel) { alignment = TextAnchor.UpperRight };
            sCount = new GUIStyle(GUI.skin.label) { fontSize = 60, fontStyle = FontStyle.Bold, richText = true, alignment = TextAnchor.MiddleLeft };
            sCount.normal.textColor = Color.white;
            sCountRight = new GUIStyle(sCount) { alignment = TextAnchor.MiddleRight };
            sBarText = new GUIStyle(sLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 26 };
            sBarText.normal.textColor = Color.white;
            sTitle = new GUIStyle(sCount) { fontSize = 80, wordWrap = false, alignment = TextAnchor.MiddleCenter };
            sBody = new GUIStyle(sLabel) { fontSize = 38, alignment = TextAnchor.MiddleCenter };
            sBody.normal.textColor = new Color(0.8f, 0.9f, 0.95f);
            sHint = new GUIStyle(sLabel) { fontSize = 38, alignment = TextAnchor.MiddleCenter };
            sHint.normal.textColor = Color.white;
            sBanner = new GUIStyle(sCount) { fontSize = 84, wordWrap = false, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.BoldAndItalic };
            sBannerSub = new GUIStyle(sLabel) { fontSize = 29, alignment = TextAnchor.MiddleCenter };
            sButton = new GUIStyle(GUI.skin.button) { fontSize = 54, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, border = new RectOffset(20, 20, 20, 20) };
            sButton.normal.background = sButton.hover.background = sButton.active.background =
                RoundedPanel(64, 24, Color.white, new Color(0.72f, 0.72f, 0.72f), new Color(1, 1, 1, 1));
            sButton.normal.textColor = sButton.hover.textColor = sButton.active.textColor = Color.white;
            sPlate = new GUIStyle { border = new RectOffset(16, 16, 16, 16) };
            sPlate.normal.background = RoundedPanel(48, 16, Color.white, new Color(0.75f, 0.75f, 0.75f), Color.white);
            sPrice = new GUIStyle(sCount) { fontSize = 40 };
            sWallet = new GUIStyle(sCount) { fontSize = 50 };
        }

        // ---------------------------------------------------------------- drawing helpers

        void Fill(Rect r, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old; }
        void Draw(Rect r, Texture t, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, t); GUI.color = old; }
        void Box(Rect r, GUIStyle s, Color c) { var old = GUI.color; GUI.color = c; GUI.Box(r, GUIContent.none, s); GUI.color = old; }

        static void Icon(Rect r, Texture t, Color c)
        {
            if (t == null) return;
            var old = GUI.color; GUI.color = c;
            GUI.DrawTexture(r, t, ScaleMode.ScaleToFit);
            GUI.color = old;
        }

        // Scale the following GUI calls by s around `pivot` (in the HUD's 1080-wide coordinates).
        static void ScaleAround(Vector2 sv, Vector2 pivot)
        {
            GUI.matrix = GUI.matrix * Matrix4x4.TRS(pivot, Quaternion.identity, Vector3.one)
                         * Matrix4x4.Scale(new Vector3(sv.x, sv.y, 1)) * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
        }

        // Text with a drop shadow, optionally scaled around its rect's centre (for pops).
        void Text(Rect r, string s, GUIStyle st, Color c, float scale = 1f, string shadowText = null)
        {
            var m = GUI.matrix;
            if (scale != 1f) ScaleAround(new Vector2(scale, scale), r.center);
            var old = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, 0.6f * c.a);
            GUI.Label(new Rect(r.x + 3, r.y + 4, r.width, r.height), shadowText ?? s, st);
            st.normal.textColor = c;
            GUI.Label(r, s, st);
            st.normal.textColor = old;
            GUI.matrix = m;
        }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            if (level == null) return;
            float dt = Time.unscaledDeltaTime;
            killPop = Mathf.Max(0, killPop - dt * 4f);
            // the distance bar eases after the real value (it jumps back when the leading module dies)
            shownSafe = Mathf.MoveTowards(shownSafe, 1f - level.Threat, dt * 0.8f);
            if (Blocking) { onboardTime += dt; banner = 0; return; }
            banner += dt;
            buyPop = Mathf.Max(0, buyPop - dt * 4f);
            for (int i = 0; i < cardPop.Length; i++) cardPop[i] = Mathf.Max(0, cardPop[i] - dt * 3.5f);
            // the earned coins count up on the end screen
            if (fsm.IsFinished && fsm.TimeInState > 1f && shownEarned < result.Total)
            {
                shownEarned = Mathf.MoveTowards(shownEarned, result.Total, dt * Mathf.Max(120f, result.Total * 1.4f));
                earnPop = 1f;
            }
            else earnPop = Mathf.Max(0, earnPop - dt * 5f);
            int earned = Mathf.RoundToInt(shownEarned);
            if (earned != earnedShown) { earnedShown = earned; earnedText = "+" + earned; }
        }

        void OnGUI()
        {
            if (level == null) return;
            InitStyles();
            float scale = Screen.width / RefWidth;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float W = RefWidth, H = Screen.height / scale;
            float top = (Screen.height - Screen.safeArea.yMax) / scale;
            float bottom = Screen.safeArea.yMin / scale;
            float t = Time.unscaledTime;

            DrawHeader(W, top, t);
            if (Blocking) { DrawOnboarding(W, H, t); return; }
            DrawBanner(W, H);

            if (fsm.IsPlaying && input != null && !input.HasInteracted)
            {
                float a = 0.75f + 0.25f * Mathf.Sin(t * 5f);
                float bob = Mathf.Sin(t * 3f) * 8f;
                var r = new Rect(W / 2 - 330, H - bottom - 190 + bob, 660, 96);
                Box(r, sPanel, new Color(1, 1, 1, a));
                Text(r, "HOLD & DRAG TO AIM", sHint, new Color(1, 1, 1, a));
            }

            if (fsm.IsFinished && fsm.TimeInState > 0.7f) DrawEnd(W, H, t);
        }

        void DrawHeader(float W, float top, float t)
        {
            var cyan = Palette.Cyan;
            // backdrop: dark band under the notch fading out at the bottom, with a glowing edge and a sweeping highlight
            Fill(new Rect(0, 0, W, top + HeaderH - 24), new Color(0.02f, 0.04f, 0.06f, 0.92f));
            for (int i = 0; i < 6; i++)
                Fill(new Rect(0, top + HeaderH - 24 + i * 4, W, 4), new Color(0.02f, 0.04f, 0.06f, 0.92f * (1f - (i + 1) / 7f)));
            float edgeY = top + HeaderH - 26;
            Fill(new Rect(0, edgeY, W, 3), new Color(cyan.r, cyan.g, cyan.b, 0.55f));
            float sweep = Mathf.Repeat(t * 0.35f, 1.6f) * W - 200;
            Draw(new Rect(sweep, edgeY - 14, 400, 30), glow, new Color(cyan.r, cyan.g, cyan.b, 0.8f));

            float y = top + 14;
            // --- enemies: icon + count with a pop on every kill
            var enemyBox = new Rect(24, y, 300, 120);
            Box(enemyBox, sPanel, Color.white);
            Icon(new Rect(enemyBox.x + 2, enemyBox.y + 6, 108, 108), enemyIcon, Color.white);
            Text(new Rect(enemyBox.x + 108, enemyBox.y + 10, 190, 30), "DESTROYED", sLabel, Label);
            Color countCol = Color.Lerp(Color.white, Palette.AmberLight, killPop);
            Text(new Rect(enemyBox.x + 108, enemyBox.y + 40, 190, 72), killedText, sCount, countCol, 1f + 0.3f * killPop * killPop, killedShadow);

            // --- reactor: icon + "distance left" bar. It drains as the leading module approaches, blinks when close.
            float f = Mathf.Clamp01(shownSafe);
            bool lost = level.Breached;
            bool low = f < 0.35f && !lost;
            float blink = low ? 0.5f + 0.5f * Mathf.Sin(t * 10f) : 0f;
            float shake = low ? Mathf.Sin(t * 70f) * 5f * (1f - f / 0.35f) : 0f;
            var coreBox = new Rect(340 + shake, y, 470, 120);
            Box(coreBox, sPanel, Color.Lerp(Color.white, new Color(1f, 0.45f, 0.4f), blink * 0.6f));
            float iconPulse = 1f + 0.06f * Mathf.Sin(t * 4f);
            var ir = new Rect(coreBox.x + 4, coreBox.y + 4, 112, 112);
            var m = GUI.matrix;
            ScaleAround(new Vector2(iconPulse, iconPulse), ir.center);
            Icon(ir, coreIcon, lost ? new Color(0.35f, 0.35f, 0.38f) : Color.white);
            GUI.matrix = m;
            Text(new Rect(coreBox.x + 120, coreBox.y + 10, 320, 30), low ? "<color=#ff6a5a>REACTOR IN DANGER</color>" : "TO THE REACTOR", sLabel, Label);
            var bar = new Rect(coreBox.x + 120, coreBox.y + 50, 326, 50);
            Box(bar, sPill, Color.white);
            var inner = new Rect(bar.x + 5, bar.y + 5, bar.width - 10, bar.height - 10);
            Color barCol = Color.Lerp(Palette.Danger, Palette.HpFull, Mathf.Clamp01((f - 0.15f) * 1.6f));
            barCol = Color.Lerp(barCol, Color.white, blink * 0.35f);
            var fill = new Rect(inner.x, inner.y, inner.width * f, inner.height);
            Fill(fill, barCol);
            Fill(new Rect(fill.x, fill.y, fill.width, inner.height * 0.35f), new Color(1, 1, 1, 0.22f));   // gloss
            for (int i = 1; i < 10; i++)                                                                   // segment ticks
                Fill(new Rect(inner.x + inner.width * i / 10f - 1, inner.y, 2, inner.height), new Color(0, 0, 0, 0.35f));
            Text(bar, coreText, sBarText, Color.white);

            // --- clock
            var lvBox = new Rect(W - 250, y, 226, 120);
            Box(lvBox, sPanel, Color.white);
            Text(new Rect(lvBox.x + 18, lvBox.y + 10, 190, 30), "TIME", sLabelRight, Label);
            Text(new Rect(lvBox.x + 18, lvBox.y + 40, 190, 72), timeText, sCountRight, Color.white);

            // --- second row: the level and the wallet
            float y2 = top + HeaderH - 8;
            var lvPill = new Rect(24, y2, 210, 54);
            Box(lvPill, sPill, Color.white);
            Text(lvPill, levelText, sBarText, Color.white);
            // vibration switch, always at hand
            var vib = new Rect(250, y2, 250, 54);
            Box(vib, sPill, Color.white);
            Text(vib, Haptics.Enabled ? "VIBRATION <color=#6fe08a>ON</color>" : "VIBRATION <color=#8a98a0>OFF</color>", sBarText, Color.white);
            if (!Blocking && GUI.Button(vib, GUIContent.none, GUIStyle.none)) ToggleHaptics();
            var coinPill = new Rect(W - 24 - 230, y2, 230, 54);
            Box(coinPill, sPill, Color.white);
            Draw(new Rect(coinPill.x + 10, coinPill.y + 7, 40, 40), coin, Color.white);
            Text(new Rect(coinPill.x + 50, coinPill.y, 170, 54), coinsText, sBarText, new Color(1f, 0.88f, 0.4f), 1f + 0.25f * killPop);
        }

        // The goal, stated at the start of every run: slides in from the right, holds, and leaves to the left.
        void DrawBanner(float W, float H)
        {
            const float In = 0.35f, Hold = 2.4f, Out = 0.35f;
            if (banner > In + Hold + Out || !fsm.IsPlaying) return;
            float x;
            if (banner < In) { float k = 1f - banner / In; x = k * k * k * W; }
            else if (banner < In + Hold) x = -(banner - In) * 12f;
            else { float k = (banner - In - Hold) / Out; x = -Hold * 12f - k * k * W; }
            float a = Mathf.Clamp01(Mathf.Min(banner / In, (In + Hold + Out - banner) / Out) * 1.5f);
            float cy = H * 0.42f;
            Fill(new Rect(0, cy - 90, W, 180), new Color(0.02f, 0.04f, 0.06f, 0.55f * a));
            Fill(new Rect(0, cy - 92, W, 3), new Color(Palette.Cyan.r, Palette.Cyan.g, Palette.Cyan.b, 0.8f * a));
            Fill(new Rect(0, cy + 89, W, 3), new Color(Palette.Cyan.r, Palette.Cyan.g, Palette.Cyan.b, 0.8f * a));
            Text(new Rect(x, cy - 80, W, 120), BannerText, sBanner, new Color(1, 1, 1, a));
            Text(new Rect(-x * 0.5f, cy + 30, W, 50), BannerSub, sBannerSub, new Color(1f, 0.8f, 0.3f, a));
        }

        void DrawOnboarding(float W, float H, float t)
        {
            const float PanelH = 1180f;
            float a = Mathf.Clamp01(onboardTime * 4f);
            Fill(new Rect(0, HeaderH + 60, W, H), new Color(0, 0, 0, 0.7f * a));
            var p = new Rect(W / 2 - 490, Mathf.Max(HeaderH + 90, H / 2 - PanelH / 2 + 40), 980, PanelH);
            var m = GUI.matrix;
            float fit = Mathf.Min(1f, (H - p.y - 20f) / PanelH);
            ScaleAround(new Vector2(fit, fit), new Vector2(p.center.x, p.y));
            Box(p, sPanel, new Color(1, 1, 1, a));
            Fill(new Rect(p.x + 30, p.y + 18, p.width - 60, 6), WithAlpha(Palette.Cyan, a));
            Text(new Rect(p.x, p.y + 36, p.width, 110), "HOW TO PLAY", sTitle, new Color(1, 1, 1, a));

            // 1. hold & drag: a finger sliding left and right, a beam following it
            var r1 = new Rect(p.x + 40, p.y + 170, p.width - 80, 220);
            Box(r1, sPill, new Color(1, 1, 1, a));
            float fx = r1.x + 120 + Mathf.Sin(t * 2.2f) * 55f, fy = r1.y + 120;
            Draw(new Rect(fx - 70, fy - 70, 140, 140), glow, new Color(0.3f, 0.85f, 1f, 0.7f * a));
            Draw(new Rect(fx - 30, fy - 30, 60, 60), glow, new Color(1, 1, 1, a));
            Fill(new Rect(fx - 2, r1.y + 22, 4, 70), new Color(1f, 0.3f, 0.25f, 0.9f * a));
            Text(new Rect(r1.x + 240, r1.y + 40, 640, 60), "HOLD & DRAG", sHint, new Color(1, 1, 1, a));
            Text(new Rect(r1.x + 240, r1.y + 112, 640, 40), "The turret aims at your finger", sBannerSub, WithAlpha(Label, a));
            Text(new Rect(r1.x + 240, r1.y + 150, 640, 40), "and fires while you hold", sBannerSub, WithAlpha(Label, a));

            // 2. the weak spot
            var r2 = new Rect(p.x + 40, p.y + 410, p.width - 80, 220);
            Box(r2, sPill, new Color(1, 1, 1, a));
            float pulse = 1f + 0.05f * Mathf.Sin(t * 5f);
            var ir = new Rect(r2.x + 20, r2.y + 10, 200, 200);
            var mm = GUI.matrix;
            ScaleAround(new Vector2(pulse, pulse), ir.center);
            Icon(ir, tankerIcon, new Color(1, 1, 1, a));
            GUI.matrix = mm;
            Text(new Rect(r2.x + 240, r2.y + 40, 640, 60), "HIT THE WEAK SPOT", sHint, new Color(1f, 0.8f, 0.3f, a));
            Text(new Rect(r2.x + 240, r2.y + 112, 640, 40), "The orange tanker explodes", sBannerSub, WithAlpha(Label, a));
            Text(new Rect(r2.x + 240, r2.y + 150, 640, 40), "and damages its neighbours", sBannerSub, WithAlpha(Label, a));

            // 3. the reactor
            var r3 = new Rect(p.x + 40, p.y + 650, p.width - 80, 220);
            Box(r3, sPill, new Color(1, 1, 1, a));
            Icon(new Rect(r3.x + 30, r3.y + 20, 180, 180), coreIcon, new Color(1, 1, 1, a));
            Text(new Rect(r3.x + 240, r3.y + 40, 640, 60), "PROTECT THE REACTOR", sHint, new Color(1, 1, 1, a));
            Text(new Rect(r3.x + 240, r3.y + 112, 640, 40), "Destroy every vehicle before", sBannerSub, WithAlpha(Label, a));
            Text(new Rect(r3.x + 240, r3.y + 150, 640, 40), "one of them reaches it", sBannerSub, WithAlpha(Label, a));

            // vibration switch
            var vb = new Rect(p.x + 40, p.y + 890, p.width - 80, 90);
            Box(vb, sPill, new Color(1, 1, 1, a));
            Text(new Rect(vb.x + 30, vb.y, 500, vb.height), "VIBRATION", sHint, new Color(1, 1, 1, a));
            var sw = new Rect(vb.xMax - 230, vb.y + 12, 210, 66);
            GUI.backgroundColor = Haptics.Enabled ? new Color(0.2f, 0.75f, 0.35f) : new Color(0.3f, 0.34f, 0.38f);
            GUI.Box(sw, GUIContent.none, sPlate);
            GUI.backgroundColor = Color.white;
            Text(sw, Haptics.Enabled ? "ON" : "OFF", sBarText, new Color(1, 1, 1, a));
            if (GUI.Button(vb, GUIContent.none, GUIStyle.none)) ToggleHaptics();

            var btn = new Rect(p.x + 150, p.y + PanelH - 170, p.width - 300, 130);
            float breathe = 1f + 0.03f * Mathf.Sin(t * 4f);
            var mb = GUI.matrix;
            ScaleAround(new Vector2(breathe, breathe), btn.center);
            GUI.backgroundColor = new Color(0.2f, 0.75f, 0.35f);
            bool go = GUI.Button(btn, "START", sButton) && onboardTime > 0.3f;
            GUI.backgroundColor = Color.white;
            GUI.matrix = mb;
            GUI.matrix = m;
            if (go) DismissOnboarding();
        }

        public float OnboardTime => onboardTime;

        public void DismissOnboarding()
        {
            Blocking = false;
            PlayerPrefs.SetInt(OnboardedKey, 1);
            PlayerPrefs.Save();
            Haptics.Play(Haptics.Kind.Medium);
        }

        void DrawEnd(float W, float H, float t)
        {
            float time = fsm.TimeInState - 0.7f;
            float a = Mathf.Clamp01(time * 4f);
            bool won = fsm.Current == GameState.Won;
            Color accent = won ? Palette.Amber : Palette.Danger;
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.72f * a));

            // panel springs in (overshoot); on a short screen the whole panel is scaled to fit
            float k = Mathf.Clamp01(time * 3f);
            float pop = 1f + Mathf.Sin(k * Mathf.PI) * 0.12f * (1f - k) + (1f - k) * -0.3f;
            pop *= Mathf.Min(1f, (H - 40f) / EndH);
            var p = new Rect(W / 2 - 490, H / 2 - EndH / 2, 980, EndH);
            var m = GUI.matrix;
            ScaleAround(new Vector2(pop, pop), p.center);
            var oldC = GUI.color; GUI.color = new Color(1, 1, 1, a);
            Box(p, sPanel, new Color(1, 1, 1, a));
            Fill(new Rect(p.x + 30, p.y + 18, p.width - 60, 6), new Color(accent.r, accent.g, accent.b, a));
            Text(new Rect(p.x, p.y + 36, p.width, 110), won ? "CONVOY STOPPED" : "REACTOR LOST", sTitle, new Color(accent.r, accent.g, accent.b, a));
            Text(new Rect(p.x, p.y + 142, p.width, 40), resultText, sBody, WithAlpha(sBody.normal.textColor, a));

            // 1-3 stars by how far from the reactor the convoy was stopped, popping in one after another
            for (int i = 0; i < 3; i++)
            {
                float st = Mathf.Clamp01((time - 0.25f - i * 0.22f) * 5f);
                bool lit = won && i < result.Stars;
                float s = lit ? (st <= 0 ? 0 : 1f + Mathf.Sin(st * Mathf.PI) * 0.45f) : 1f;
                float size = i == 1 ? 120 : 96;
                var sr = new Rect(W / 2 - size / 2 + (i - 1) * 140, p.y + 205 + (i == 1 ? -8 : 10), size, size);
                Draw(sr, starEmpty, new Color(1, 1, 1, a));
                if (!lit || st <= 0) continue;
                var mm = GUI.matrix;
                ScaleAround(new Vector2(s, s), sr.center);
                Draw(new Rect(sr.x - 30, sr.y - 30, sr.width + 60, sr.height + 60), glow, new Color(1f, 0.8f, 0.3f, 0.5f * a * st));
                Draw(sr, star, new Color(1, 1, 1, a));
                GUI.matrix = mm;
            }

            // what the run paid (counts up) and the wallet
            var gold = new Color(1f, 0.84f, 0.25f, a);
            var earn = new Rect(p.x + 40, p.y + 340, 440, 104);
            Box(earn, sPill, new Color(1, 1, 1, a));
            Text(new Rect(earn.x + 22, earn.y + 8, 200, 30), "EARNED", sLabel, WithAlpha(Label, a));
            Draw(new Rect(earn.x + 22, earn.y + 46, 46, 46), coin, new Color(1, 1, 1, a));
            Text(new Rect(earn.x + 80, earn.y + 40, 340, 58), earnedText, sWallet, gold, 1f + 0.12f * earnPop);
            var wallet = new Rect(p.x + p.width - 480, p.y + 340, 440, 104);
            Box(wallet, sPill, new Color(1, 1, 1, a));
            Text(new Rect(wallet.x + 22, wallet.y + 8, 200, 30), "COINS", sLabel, WithAlpha(Label, a));
            Draw(new Rect(wallet.x + 22, wallet.y + 46, 46, 46), coin, new Color(1, 1, 1, a));
            Text(new Rect(wallet.x + 80, wallet.y + 40, 340, 58), coinsText, sWallet, new Color(1, 1, 1, a), 1f + 0.2f * buyPop);

            // the shop: four upgrade cards, a tap buys the next level
            Text(new Rect(p.x + 44, p.y + 462, 500, 34), "UPGRADE THE TURRET", sLabel, WithAlpha(Label, a));
            bool live = time > 0.2f;
            for (int i = 0; i < Upgrades.Count; i++)
            {
                var r = new Rect(p.x + 40 + (i % 2) * 460, p.y + 506 + (i / 2) * 212, 440, 196);
                DrawCard(r, (UpgradeId)i, a, t, live);
            }

            // the one big button: next level after a win, the same level again after a loss
            var btn = new Rect(p.x + 150, p.y + EndH - 190, p.width - 300, 140);
            float breathe = 1f + 0.03f * Mathf.Sin(t * 4f);
            var mb = GUI.matrix;
            ScaleAround(new Vector2(breathe, breathe), btn.center);
            Box(new Rect(btn.x, btn.y + 10, btn.width, btn.height), sPill, new Color(0, 0, 0, 0.5f * a));
            GUI.backgroundColor = won ? new Color(0.2f, 0.75f, 0.35f) : new Color(0.25f, 0.55f, 0.9f);
            bool go = GUI.Button(btn, won ? "NEXT LEVEL" : "TRY AGAIN", sButton) && live;
            GUI.backgroundColor = Color.white;
            GUI.matrix = mb;
            GUI.color = oldC;
            GUI.matrix = m;

            var e = Event.current;
            if (live && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Space || e.keyCode == KeyCode.Return)) { e.Use(); go = true; }
            if (go) ContinueRequested?.Invoke();
        }

        void DrawCard(Rect r, UpgradeId id, float a, float t, bool live)
        {
            int i = (int)id;
            bool maxed = cardCost[i] < 0;
            bool can = !maxed && progress.Coins >= cardCost[i];
            float flash = cardPop[i];
            var m = GUI.matrix;
            ScaleAround(Vector2.one * (1f + 0.07f * flash), r.center);
            Box(r, sPanel, Color.Lerp(can ? Color.white : new Color(0.62f, 0.66f, 0.7f), new Color(0.6f, 1f, 0.7f), flash) * new Color(1, 1, 1, a));
            Text(new Rect(r.x + 22, r.y + 14, 280, 34), Upgrades.Name(id), sLabel, WithAlpha(can ? Color.white : Label, a));
            Text(new Rect(r.x + r.width - 142, r.y + 14, 120, 34), cardLevel[i], sLabelRight, WithAlpha(Label, a));
            Text(new Rect(r.x + 22, r.y + 46, r.width - 44, 64), cardValue[i], sCount, new Color(1, 1, 1, a));

            // price plate: green when affordable (and pulsing), grey when not
            var price = new Rect(r.x + 16, r.y + r.height - 76, r.width - 32, 60);
            float pulse = can ? 0.85f + 0.15f * Mathf.Sin(t * 5f + i) : 1f;
            Color plate = maxed ? new Color(0.25f, 0.3f, 0.34f) : can ? new Color(0.2f * pulse, 0.78f * pulse, 0.36f * pulse) : new Color(0.3f, 0.2f, 0.2f);
            GUI.backgroundColor = plate;
            GUI.Box(price, GUIContent.none, sPlate);
            GUI.backgroundColor = Color.white;
            if (maxed) Text(price, "MAX", sBarText, new Color(1, 1, 1, 0.8f * a));
            else
            {
                Draw(new Rect(price.center.x - 78, price.y + 10, 40, 40), coin, new Color(1, 1, 1, (can ? 1f : 0.55f) * a));
                Text(new Rect(price.center.x - 30, price.y, 160, price.height), cardPrice[i], sPrice, new Color(1, 1, 1, (can ? 1f : 0.55f) * a));
            }
            GUI.matrix = m;
            if (GUI.Button(r, GUIContent.none, GUIStyle.none) && live && can) UpgradeRequested?.Invoke(id);
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
    }
}

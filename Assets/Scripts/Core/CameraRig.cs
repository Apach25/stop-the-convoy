using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace StopConvoy
{
    // Perspective camera looking down at the deck (the XY plane) from the player's side at an angle, so the far
    // end of the field recedes and everything standing on the deck has real volume. It backs off exactly as far
    // as needed to keep the whole field on screen for any aspect and any level size, plus game feel:
    // trauma-based shake (Perlin noise, offset + roll, strength = trauma^2) and a short push-in onto a point
    // (final kill cam). Ticked with unscaled time so it keeps moving through hit-stop and slow motion.
    public sealed class CameraRig
    {
        const float MaxOffset = 0.45f, MaxRoll = 2.2f, ShakeFreq = 22f, TraumaDecay = 1.5f;
        const float Fov = 40f;
        const float Tilt = 57f;                       // degrees away from looking straight down: low, so the far end recedes
        // What must stay on screen at view scale 1, deck units: the road's width at the near edge, and the far edge.
        const float HalfWidth = 5.0f, Top = 33f, Bottom = -8.6f;
        const float HeaderShare = 0.125f;             // the HUD header covers this much of the top of the screen
        const float NearEdgeAt = 0.03f;               // where the near edge of the field sits, from the bottom of the screen

        // Also what a billboard (HP bar, label, damage number) uses to face the screen.
        public static readonly Quaternion Rotation = Quaternion.Euler(-Tilt, 0, 0);
        static readonly Vector3 Forward = Rotation * Vector3.forward;

        public Camera Camera { get; }
        Vector3 basePos;
        float distance, fitAspect = -1f, fitScale = -1f;
        float trauma, time;
        Vector2 focusPoint;
        float focusZoom = 1f, focusWeight, focusHold, viewScale = 1f;

        public CameraRig()
        {
            var go = new GameObject("Camera");
            Camera = go.AddComponent<Camera>();
            Camera.orthographic = false;
            Camera.fieldOfView = Fov;
            Camera.nearClipPlane = 0.5f;
            Camera.farClipPlane = 300f;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Palette.Background;
            // flat things on the deck (decals, glows, sprites) overlap by their position up the field
            Camera.transparencySortMode = TransparencySortMode.CustomAxis;
            Camera.transparencySortAxis = Vector3.up;
            var urp = Camera.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing = true;   // bloom / vignette / aberration from PostFx
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urp.antialiasingQuality = AntialiasingQuality.High;
            Fit();
        }

        // amount ~0.2 (light hit) .. 1 (core blown); adds up and decays.
        public void Shake(float amount) => trauma = Mathf.Min(1f, trauma + amount);

        // zoom < 1 moves in (0.8 = 20% closer); holds for `hold` seconds, then eases back.
        public void Focus(Vector2 point, float zoom, float hold)
        {
            focusPoint = point;
            focusZoom = zoom;
            focusHold = hold;
        }

        // 1 = the 10-unit-wide field; a bigger level pulls the camera back.
        public void SetScale(float scale) => viewScale = scale;

        public void Reset()
        {
            trauma = 0;
            focusHold = 0;
            focusWeight = 0;
        }

        public void Tick(float unscaledDt)
        {
            if (!Mathf.Approximately(Camera.aspect, fitAspect) || viewScale != fitScale) Fit();
            time += unscaledDt;
            trauma = Mathf.Max(0, trauma - unscaledDt * TraumaDecay);
            focusHold -= unscaledDt;
            focusWeight = focusHold > 0
                ? Mathf.MoveTowards(focusWeight, 1f, unscaledDt * 7f)     // snap in
                : Mathf.MoveTowards(focusWeight, 0f, unscaledDt * 1.8f);  // ease out
            float w = focusWeight * focusWeight * (3 - 2 * focusWeight);
            Vector3 focusPos = (Vector3)focusPoint - Forward * (distance * focusZoom);
            Vector3 pos = Vector3.Lerp(basePos, focusPos, w * 0.6f);

            float s = trauma * trauma;
            float nx = Mathf.PerlinNoise(time * ShakeFreq, 0.1f) * 2 - 1;
            float ny = Mathf.PerlinNoise(0.7f, time * ShakeFreq) * 2 - 1;
            float nr = Mathf.PerlinNoise(time * ShakeFreq, 5.3f) * 2 - 1;
            pos += Rotation * new Vector3(nx, ny, 0) * (s * MaxOffset * viewScale);
            Camera.transform.SetPositionAndRotation(pos, Rotation * Quaternion.Euler(0, 0, nr * s * MaxRoll));
        }

        // Find the closest camera that still shows the field: the near edge sits at the bottom of the screen, the
        // near corners are inside its sides, and the far edge is below the HUD header.
        // Runs only when the aspect or the level's view scale changes.
        void Fit()
        {
            fitAspect = Camera.aspect;
            fitScale = viewScale;
            float lo = 2f, hi = 250f;
            for (int i = 0; i < 24; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Fits(mid)) hi = mid; else lo = mid;
            }
            distance = hi;
            Fits(distance);
            basePos = Camera.transform.position;
        }

        // Places the camera `dist` away, aimed so that the near edge of the field lands just above the bottom of the
        // screen, and tells whether the rest of the field is then visible.
        bool Fits(float dist)
        {
            float near = Bottom * viewScale, lo = near - 40f, hi = near + 60f;
            for (int i = 0; i < 20; i++)
            {
                float aim = (lo + hi) * 0.5f;
                Camera.transform.SetPositionAndRotation(new Vector3(0, aim, 0) - Forward * dist, Rotation);
                // aiming further up the field pushes the near edge down the screen
                if (Camera.WorldToViewportPoint(new Vector3(0, near, 0)).y > NearEdgeAt) lo = aim; else hi = aim;
            }
            Vector3 corner = Camera.WorldToViewportPoint(new Vector3(HalfWidth * viewScale, near, 0));
            Vector3 far = Camera.WorldToViewportPoint(new Vector3(0, Top * viewScale, 0));
            return corner.z > 0 && corner.x <= 1f && far.z > 0 && far.y <= 1f - HeaderShare;
        }
    }
}

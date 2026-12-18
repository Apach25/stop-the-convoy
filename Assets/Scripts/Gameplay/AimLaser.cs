using UnityEngine;

namespace StopConvoy
{
    // Laser sight: a hair-thin red beam from the gun along its real barrel direction, ending on the first module it meets
    // (Physics2D raycast on the Enemy layer) with a reticle there, or at the edge of the arena when nothing is in
    // the way. Shows exactly where the bullets go and what they will hit. No allocations per frame.
    public sealed class AimLaser
    {
        static readonly Vector2 BaseArena = new Vector2(5.6f, 40f);   // the field is long now: the beam is limited by the bullets' range instead
        Vector2 arena = BaseArena;
        static readonly Color BeamColor = new Color(5f, 0.22f, 0.18f);
        const float Height = 0.8f;   // the beam leaves the gun at barrel height above the deck (up = -Z)
        static readonly Color LockColor = new Color(6f, 0.9f, 0.7f);

        readonly SpriteRenderer core, halo, dot, reticle;
        readonly Light spot;   // the beam's glint: a small red light on whatever it touches (hull or deck)
        float visible, locked;

        public AimLaser(Transform root)
        {
            var go = new GameObject("AimLaser");
            go.transform.SetParent(root, false);
            halo = Make(go.transform, "Halo", Art.BarFill(), 24);
            core = Make(go.transform, "Core", Art.BarFill(), 25);
            dot = Make(go.transform, "Dot", Art.Glow(), 26);
            reticle = Make(go.transform, "Reticle", Art.Ring(), 27);
            spot = SceneLights.Point(go.transform, "Spot", Vector2.zero, new Color(1f, 0.16f, 0.1f), 1.5f, 0f, false);
            Hide();
        }

        static SpriteRenderer Make(Transform parent, string name, Sprite s, int order)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.sprite = s;
            sr.sharedMaterial = Art.UnlitMat;
            sr.sortingLayerID = SortLayers.Fx;
            sr.sortingOrder = order;
            return sr;
        }

        // The field grows with the level's view scale.
        public void SetScale(float viewScale) => arena = BaseArena * viewScale;

        public void Hide()
        {
            visible = locked = 0;
            core.color = halo.color = dot.color = reticle.color = Color.clear;
            spot.gameObject.SetActive(false);
        }

        // `firing` = the player is holding; the sight fades in while aiming and out when the finger lifts.
        public void Tick(float unscaledDt, bool firing, Vector2 from, Vector2 dir)
        {
            visible = Mathf.MoveTowards(visible, firing ? 1f : 0f, unscaledDt * (firing ? 10f : 5f));
            if (visible <= 0) { if (core.color.a != 0) Hide(); return; }

            float length = DistanceToEdge(from, dir);
            var hit = Physics2D.Raycast(from, dir, length, Layers.EnemyMask);
            bool onTarget = hit.collider != null;
            if (onTarget) length = hit.distance;
            locked = Mathf.MoveTowards(locked, onTarget ? 1f : 0f, unscaledDt * 12f);

            float t = Time.unscaledTime;
            float flicker = 0.85f + 0.15f * Mathf.Sin(t * 40f);
            var rot = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            Color c = Color.Lerp(BeamColor, LockColor, locked);

            var start = new Vector3(from.x, from.y, -Height);
            core.transform.SetPositionAndRotation(start, rot);
            core.transform.localScale = new Vector3(length, 0.02f, 1);
            core.color = new Color(c.r, c.g, c.b, 0.9f * visible);
            halo.transform.SetPositionAndRotation(start, rot);
            halo.transform.localScale = new Vector3(length, 0.075f, 1);
            halo.color = new Color(c.r, c.g, c.b, 0.16f * visible);

            // End of the beam: a hot dot, and a pulsing reticle when it sits on a module ("this is what you hit").
            Vector2 end = from + dir * length;
            var tip = new Vector3(end.x, end.y, -Height);
            dot.transform.SetPositionAndRotation(tip, CameraRig.Rotation);
            dot.transform.localScale = Vector3.one * (0.22f + 0.2f * locked) * flicker;
            dot.color = new Color(c.r, c.g, c.b, visible * (0.55f + 0.45f * locked));
            reticle.transform.SetPositionAndRotation(tip, CameraRig.Rotation);
            reticle.transform.localScale = Vector3.one * (1.0f - 0.25f * locked + 0.05f * Mathf.Sin(t * 14f));
            reticle.color = new Color(c.r, c.g, c.b, visible * locked);

            // Glint: pulled back a little along the beam so it lights the side of the hull facing the gun.
            Vector2 lp = end - dir * 0.05f;
            spot.transform.position = new Vector3(lp.x, lp.y, -(Height + 0.25f));
            spot.intensity = SceneLights.IntensityMul * visible * flicker * (1.6f + 2.2f * locked);
            spot.range = SceneLights.RangeMul * (1.3f + 0.6f * locked);
            if (!spot.gameObject.activeSelf) spot.gameObject.SetActive(true);
        }

        // Ray vs. the arena rectangle (centred on the origin): distance to the side it leaves through.
        float DistanceToEdge(Vector2 from, Vector2 dir)
        {
            float tx = dir.x > 1e-5f ? (arena.x - from.x) / dir.x : dir.x < -1e-5f ? (-arena.x - from.x) / dir.x : float.MaxValue;
            float ty = dir.y > 1e-5f ? (arena.y - from.y) / dir.y : dir.y < -1e-5f ? (-arena.y - from.y) / dir.y : float.MaxValue;
            return Mathf.Clamp(Mathf.Min(tx, ty), 0f, 27f);
        }
    }
}

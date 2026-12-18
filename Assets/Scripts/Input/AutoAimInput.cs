using System.Collections.Generic;
using UnityEngine;

namespace StopConvoy
{
    // Bot used for `-autoplay` runs (videos, soak/perf tests, tuning the level length).
    // Plays the way the level teaches: the weak spot first, then whatever is closest to the reactor
    // (on any route); a module about to breach beats a weak spot far away.
    // Target selection is a Physics2D query on the Enemy layer, aimed with lead.
    public sealed class AutoAimInput : IAimInput
    {
        const float Range = 27f;          // the gun's reach (bulletSpeed x bulletLifetime)
        const float MinProgress = 1.6f;   // the road enters the screen about here
        const float WeakSpotBonus = 9f;   // a weak spot counts as this many units closer to the reactor

        readonly List<Collider2D> hits = new List<Collider2D>(32);
        ContactFilter2D filter;
        Vector2 origin;
        float bulletSpeed;

        public bool HasInteracted => true;

        public AutoAimInput()
        {
            filter = new ContactFilter2D();
            filter.SetLayerMask(Layers.EnemyMask);
        }

        public void SetLevel(Vector2 gunPos, float bulletSpeed)
        {
            origin = gunPos;
            this.bulletSpeed = bulletSpeed;
        }

        public bool TryGetAim(out Vector2 worldPoint)
        {
            worldPoint = default;
            if (bulletSpeed <= 0) return false;
            int n = Physics2D.OverlapCircle(origin, Range, filter, hits);
            ConvoyModule best = null;
            for (int i = 0; i < n; i++)
            {
                if (!hits[i].TryGetComponent(out ConvoyModule m) || !m.IsAlive || m.Progress < MinProgress) continue;
                if (best == null || Score(m) > Score(best)) best = m;
            }
            if (best == null) return false;
            float tHit = ((Vector2)best.transform.position - origin).magnitude / bulletSpeed;
            worldPoint = best.PositionIn(tHit);
            return true;
        }

        static float Score(ConvoyModule m) => -m.Remaining + (m.IsWeakSpot ? WeakSpotBonus : 0f);
    }
}

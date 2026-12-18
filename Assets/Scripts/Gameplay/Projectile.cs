using UnityEngine;

namespace StopConvoy
{
    // Bullet: dynamic Rigidbody2D (gravity 0, continuous collision so fast shots don't tunnel)
    // with a trigger capsule on the Projectile layer. The layer matrix lets it touch only Enemy.
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public sealed class Projectile : MonoBehaviour
    {
        static readonly Vector2 Bounds = new Vector2(16f, 48f);   // past this the bullet has left the field
        const float Height = 0.8f;                               // tracers fly at barrel height above the deck (up = -Z)

        Rigidbody2D rb;
        IProjectileListener listener;
        float life, age;
        Transform streak;
        const float StreakLength = 4.2f, StreakGrow = 0.07f, StreakWidth = 0.55f;
        bool armed;

        public static Projectile Create(Transform parent)
        {
            var go = new GameObject("Projectile") { layer = Layers.Projectile };
            go.transform.SetParent(parent, false);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.freezeRotation = true;

            var col = go.AddComponent<CapsuleCollider2D>();
            col.isTrigger = true;
            col.direction = CapsuleDirection2D.Vertical;
            col.size = new Vector2(0.11f, 0.38f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Panel(0.06f, 0.5f, 0.03f, 0, new Color(1f, 0.98f, 0.85f), Color.white);   // a thin white-hot slug
            sr.sharedMaterial = Art.UnlitMat;
            sr.color = Art.Hdr(Color.white, 4f);   // tracer core crosses the bloom threshold
            sr.sortingLayerID = SortLayers.Fx;
            sr.sortingOrder = 30;

            var glow = new GameObject("Glow").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(go.transform, false);
            glow.transform.localScale = new Vector3(0.32f, 1.1f, 1);
            glow.sprite = Art.Glow();
            glow.sharedMaterial = Art.UnlitMat;
            glow.color = new Color(2.2f, 1.3f, 0.4f, 0.5f);
            glow.sortingLayerID = SortLayers.Fx;
            glow.sortingOrder = 29;

            // Long tracer streak behind the bullet (pivot at the head), grows in over StreakGrow seconds so it
            // never pokes out behind the muzzle.
            var st = new GameObject("Streak").AddComponent<SpriteRenderer>();
            st.transform.SetParent(go.transform, false);
            st.sprite = Art.Streak();
            st.sharedMaterial = Art.UnlitMat;
            st.color = new Color(3.2f, 1.6f, 0.45f, 0.8f);
            st.transform.localScale = new Vector3(0.55f, 1, 1);
            st.sortingLayerID = SortLayers.Fx;
            st.sortingOrder = 28;

            var p = go.AddComponent<Projectile>();
            p.rb = rb;
            p.streak = st.transform;
            go.SetActive(false);
            return p;
        }

        public void Launch(Vector2 position, Vector2 velocity, float lifetime, IProjectileListener l)
        {
            listener = l;
            life = lifetime;
            armed = true;
            age = 0;
            streak.localScale = new Vector3(StreakWidth, 0.01f, 1);
            transform.SetPositionAndRotation(new Vector3(position.x, position.y, -Height), Quaternion.LookRotation(Vector3.forward, velocity));
            gameObject.SetActive(true);
            rb.linearVelocity = velocity;
        }

        void Update()
        {
            if (!armed) return;
            life -= Time.deltaTime;
            age += Time.deltaTime;
            streak.localScale = new Vector3(StreakWidth, StreakLength * Mathf.Min(1f, age / StreakGrow), 1);
            Vector2 p = rb.position;
            if (life <= 0 || Mathf.Abs(p.x) > Bounds.x || Mathf.Abs(p.y) > Bounds.y)
            {
                armed = false;
                listener.OnProjectileExpired(this);
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (!armed || !other.TryGetComponent(out IDamageable target) || !target.IsAlive) return;
            if (listener.OnProjectileHit(this, target, rb.position)) armed = false;
        }
    }
}

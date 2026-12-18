using UnityEngine;

namespace StopConvoy
{
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly Vector2 Point;
        public readonly bool IsCrit;

        public DamageInfo(float amount, Vector2 point, bool isCrit)
        {
            Amount = amount; Point = point; IsCrit = isCrit;
        }
    }

    // Anything a projectile can hurt. Projectiles find it on the collider they hit.
    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeDamage(in DamageInfo info);
    }

    // What the game shows and plays when the convoy rules (ConvoyChain) change something.
    public interface IConvoyListener
    {
        void OnModuleDamaged(ConvoyModule module, float amount, DamageSource source);
        void OnModuleDestroyed(ConvoyModule module, DamageSource source);
        void OnWeakSpotBlast(ConvoyModule module);
        void OnModuleReachedReactor(ConvoyModule module);
    }

    public interface IProjectileListener
    {
        // Return true if the hit counts (the projectile is then returned to the pool).
        bool OnProjectileHit(Projectile projectile, IDamageable target, Vector2 point);
        void OnProjectileExpired(Projectile projectile);
    }
}

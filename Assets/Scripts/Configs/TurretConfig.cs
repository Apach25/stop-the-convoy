using UnityEngine;

namespace StopConvoy
{
    [CreateAssetMenu(menuName = "Stop the Convoy/Turret", fileName = "Turret")]
    public sealed class TurretConfig : ScriptableObject
    {
        [Min(1)] public float turnSpeed = 900f;          // deg/s
        [Min(0)] public float aimTolerance = 20f;        // fires only when this close to the aim angle

        [Header("Weapon")]
        [Min(0.1f)] public float fireRate = 9f;          // shots per second
        [Min(1)] public float bulletSpeed = 34f;
        [Min(0.1f)] public float bulletLifetime = 0.82f;
        [Min(0)] public float spread = 2.5f;             // +- degrees

        [Header("Damage")]
        public Vector2 damageRange = new Vector2(18f, 32f);
        [Range(0, 1)] public float critChance = 0.15f;
        [Min(1)] public float critMultiplier = 2.5f;
    }

    // What the gun actually shoots with this run: the config plus the player's upgrades.
    public readonly struct TurretStats
    {
        public readonly float FireRate, DamageMin, DamageMax, CritChance, CritMultiplier;

        public TurretStats(TurretConfig cfg, PlayerProgress progress)
        {
            float dmg = Upgrades.DamageMul(progress.UpgradeLevel(UpgradeId.Damage));
            int crit = progress.UpgradeLevel(UpgradeId.Crit);
            FireRate = cfg.fireRate * Upgrades.FireRateMul(progress.UpgradeLevel(UpgradeId.FireRate));
            DamageMin = cfg.damageRange.x * dmg;
            DamageMax = cfg.damageRange.y * dmg;
            CritChance = Mathf.Clamp01(cfg.critChance + Upgrades.CritChanceAdd(crit));
            CritMultiplier = cfg.critMultiplier + Upgrades.CritMulAdd(crit);
        }
    }
}

using System;

namespace StopConvoy
{
    public enum UpgradeId { Damage, FireRate, Crit, Blast }

    // The upgrade shop's rules: what each level gives and what the next one costs.
    // Plain C# (no Unity types), so the economy is covered by EditMode tests.
    public static class Upgrades
    {
        public const int Count = 4;
        public const int MaxLevel = 12;

        static readonly int[] baseCost = { 60, 80, 70, 90 };
        static readonly float[] costGrowth = { 1.45f, 1.5f, 1.5f, 1.5f };

        public static string Name(UpgradeId id) => id switch
        {
            UpgradeId.Damage => "DAMAGE",
            UpgradeId.FireRate => "FIRE RATE",
            UpgradeId.Crit => "CRITICAL",
            _ => "CHAIN BLAST",
        };

        // Price of going from `level` to `level + 1`; -1 when already maxed.
        public static int Cost(UpgradeId id, int level)
        {
            if (level >= MaxLevel) return -1;
            double c = baseCost[(int)id] * Math.Pow(costGrowth[(int)id], level);
            return (int)(Math.Round(c / 5.0) * 5);
        }

        public static float DamageMul(int level) => 1f + 0.15f * level;
        public static float FireRateMul(int level) => 1f + 0.10f * level;
        public static float CritChanceAdd(int level) => 0.04f * level;
        public static float CritMulAdd(int level) => 0.15f * level;
        public static float BlastDamageMul(int level) => 1f + 0.20f * level;
        public static float BlastRadiusMul(int level) => 1f + 0.06f * level;

        // The headline number of an upgrade at a level, in percent (shown on its shop card).
        public static int Percent(UpgradeId id, int level) => id switch
        {
            UpgradeId.Damage => (int)Math.Round((DamageMul(level) - 1f) * 100f),
            UpgradeId.FireRate => (int)Math.Round((FireRateMul(level) - 1f) * 100f),
            UpgradeId.Crit => (int)Math.Round(CritChanceAdd(level) * 100f),
            _ => (int)Math.Round((BlastDamageMul(level) - 1f) * 100f),
        };
    }

    // Coins: what a run pays. A module killed by the weak spot's blast pays double - the level's one trick
    // is also the best way to earn.
    public static class Rewards
    {
        public const int BlastKillMul = 2;
        public const int PerStar = 25;
        public const int FirstClear = 60;

        public static int ForModule(float maxHp, bool byBlast)
        {
            int c = Math.Max(1, (int)Math.Round(maxHp / 50f));
            return byBlast ? c * BlastKillMul : c;
        }

        // 1-3 stars by how close to the reactor the convoy got before it was stopped (threat 0..1).
        public static int Stars(float threat) => threat < 0.6f ? 3 : threat < 0.8f ? 2 : 1;

        public static int ForWin(int stars, bool firstClear) => stars * PerStar + (firstClear ? FirstClear : 0);
    }
}

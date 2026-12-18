namespace StopConvoy
{
    // Damage numbers without per-hit string allocations: all strings are built once at startup.
    public static class NumberStrings
    {
        const int Max = 1000;
        static readonly string[] plain = new string[Max];
        static readonly string[] crit = new string[Max];
        static readonly string[] minus = new string[Max];
        static readonly string[] combo = new string[Max];
        static readonly string[] coins = new string[Max];

        static NumberStrings()
        {
            for (int i = 0; i < Max; i++)
            {
                plain[i] = i.ToString();
                crit[i] = i + "!";
                minus[i] = "-" + i;
                coins[i] = "+" + i;
                combo[i] = "x" + i + " COMBO";
            }
        }

        static int Clamp(int v) => v < 0 ? 0 : v >= Max ? Max - 1 : v;
        public static string Plain(int v) => plain[Clamp(v)];
        public static string Crit(int v) => crit[Clamp(v)];
        public static string Minus(int v) => minus[Clamp(v)];
        public static string Combo(int v) => combo[Clamp(v)];
        public static string Coins(int v) => coins[Clamp(v)];
    }
}

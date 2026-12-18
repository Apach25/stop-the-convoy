namespace StopConvoy
{
    // What one run earned, for the end screen: coins from destroyed modules while playing, then the win bonus.
    public sealed class RunResult
    {
        public int LevelIndex { get; private set; }
        public int KillCoins { get; private set; }
        public int BonusCoins { get; private set; }
        public int Stars { get; private set; }
        public bool Won { get; private set; }
        public bool FirstClear { get; private set; }

        public int Total => KillCoins + BonusCoins;

        public void Begin(int levelIndex)
        {
            LevelIndex = levelIndex;
            KillCoins = BonusCoins = Stars = 0;
            Won = FirstClear = false;
        }

        public void AddKill(int coins) => KillCoins += coins;

        public void Finish(bool won, int stars, int bonus, bool firstClear)
        {
            Won = won;
            Stars = stars;
            BonusCoins = bonus;
            FirstClear = firstClear;
        }
    }
}

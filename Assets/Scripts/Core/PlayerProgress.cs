using System;
using System.Collections.Generic;
using System.Globalization;

namespace StopConvoy
{
    // Everything that survives a run: coins, upgrade levels, the level reached and the best stars per level.
    // Plain C#; saved as one short string (see ProgressStore for where it is kept).
    public sealed class PlayerProgress
    {
        readonly int[] upgrades = new int[Upgrades.Count];
        readonly List<int> stars = new List<int>();

        public int Coins { get; private set; }
        public int Level { get; private set; }          // 0-based index of the level to play next

        public event Action Changed;

        public int UpgradeLevel(UpgradeId id) => upgrades[(int)id];
        public int Stars(int level) => level < stars.Count ? stars[level] : 0;
        public bool IsCleared(int level) => Stars(level) > 0;

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            Coins += amount;
            Changed?.Invoke();
        }

        public bool CanBuy(UpgradeId id)
        {
            int cost = Upgrades.Cost(id, UpgradeLevel(id));
            return cost >= 0 && Coins >= cost;
        }

        public bool TryBuy(UpgradeId id)
        {
            if (!CanBuy(id)) return false;
            Coins -= Upgrades.Cost(id, UpgradeLevel(id));
            upgrades[(int)id]++;
            Changed?.Invoke();
            return true;
        }

        // Records a win on `level` and moves on to the next one. Returns true the first time the level is cleared.
        public bool CompleteLevel(int level, int earnedStars)
        {
            while (stars.Count <= level) stars.Add(0);
            bool first = stars[level] == 0;
            if (earnedStars > stars[level]) stars[level] = earnedStars;
            if (level >= Level) Level = level + 1;
            Changed?.Invoke();
            return first;
        }

        // "coins;level;u0,u1,u2,u3;s0,s1,..."
        public string Serialize() =>
            string.Join(";", Coins.ToString(CultureInfo.InvariantCulture), Level.ToString(CultureInfo.InvariantCulture),
                        string.Join(",", upgrades), string.Join(",", stars));

        // Tolerant of garbage: anything unreadable is left at its default, values are clamped to the legal range.
        public static PlayerProgress Parse(string s)
        {
            var p = new PlayerProgress();
            if (string.IsNullOrEmpty(s)) return p;
            var parts = s.Split(';');
            if (parts.Length > 0 && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int coins)) p.Coins = Math.Max(0, coins);
            if (parts.Length > 1 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int level)) p.Level = Math.Max(0, level);
            if (parts.Length > 2)
            {
                var u = parts[2].Split(',');
                for (int i = 0; i < u.Length && i < Upgrades.Count; i++)
                    if (int.TryParse(u[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) p.upgrades[i] = Math.Min(Upgrades.MaxLevel, Math.Max(0, v));
            }
            if (parts.Length > 3 && parts[3].Length > 0)
                foreach (var t in parts[3].Split(','))
                    p.stars.Add(int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? Math.Min(3, Math.Max(0, v)) : 0);
            return p;
        }
    }
}

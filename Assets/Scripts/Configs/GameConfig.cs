using UnityEngine;

namespace StopConvoy
{
    // Root config referenced by the scene. Balance changes = edit assets, not code.
    [CreateAssetMenu(menuName = "Stop the Convoy/Game", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Tooltip("The campaign, in order. Past the last one the final levels repeat, tougher every lap")]
        public LevelConfig[] levels = System.Array.Empty<LevelConfig>();
        [Tooltip("How many of the last levels repeat once the campaign is over")]
        [Min(1)] public int endlessLoop = 3;
        [Tooltip("Module HP multiplier per level played past the end of the campaign")]
        [Min(1)] public float endlessHpGrowth = 1.18f;
        public TurretConfig turret;
        public SoundBank sound;   // optional: no bank = silent game

        // The level for a 0-based campaign index; `hpMul` is the extra toughness of endless laps (1 inside the campaign).
        public LevelConfig LevelAt(int index, out float hpMul)
        {
            hpMul = 1f;
            if (levels.Length == 0) return null;
            if (index < levels.Length) return levels[Mathf.Max(0, index)];
            int over = index - levels.Length;
            int loop = Mathf.Min(endlessLoop, levels.Length);
            hpMul = Mathf.Pow(endlessHpGrowth, over + 1);
            return levels[levels.Length - loop + over % loop];
        }
    }
}

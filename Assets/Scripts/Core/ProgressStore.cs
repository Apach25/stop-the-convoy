using UnityEngine;

namespace StopConvoy
{
    // Where PlayerProgress lives between sessions: one PlayerPrefs string.
    public static class ProgressStore
    {
        const string Key = "progress.v1";

        public static PlayerProgress Load() => PlayerProgress.Parse(PlayerPrefs.GetString(Key, ""));

        public static void Save(PlayerProgress p)
        {
            PlayerPrefs.SetString(Key, p.Serialize());
            PlayerPrefs.Save();
        }

        public static void Wipe() => PlayerPrefs.DeleteKey(Key);
    }
}

using UnityEngine;

namespace StopConvoy
{
    // Dev tool: `-shots <dir>` saves a screenshot every `-shotEvery <seconds>` (default 6) of real time,
    // so an autoplay run can be checked by eye without anybody holding the phone.
    public sealed class ShotProbe : MonoBehaviour
    {
        public string Dir;
        public float Every = 6f, From = 0f, To = float.MaxValue;
        float timer;
        int index;

        void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now < From || now > To) return;
            timer += Time.unscaledDeltaTime;
            if (timer < Every) return;
            timer = 0;
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Dir, $"shot_{index++:00}.png"));
        }
    }
}

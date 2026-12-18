using UnityEngine;

namespace StopConvoy
{
    // Game-feel time control through Time.timeScale: hit-stop (a near-freeze of a few frames on a heavy kill)
    // and slow motion that eases back to normal speed (final kill cam). Ticked with unscaled time.
    public sealed class TimeFx
    {
        const float StopScale = 0.03f;
        float stopLeft, slowLeft, slowTotal, slowScale = 1f;

        public void HitStop(float seconds) => stopLeft = Mathf.Max(stopLeft, seconds);

        public void SlowMo(float seconds, float scale)
        {
            slowLeft = slowTotal = seconds;
            slowScale = scale;
        }

        public void Tick(float unscaledDt)
        {
            stopLeft = Mathf.Max(0, stopLeft - unscaledDt);
            slowLeft = Mathf.Max(0, slowLeft - unscaledDt);
            float scale = 1f;
            if (slowLeft > 0)
            {
                // hold the slow part, then ease out over the last 40%
                float k = Mathf.Clamp01(slowLeft / (slowTotal * 0.4f));
                scale = Mathf.Lerp(1f, slowScale, k * k * (3 - 2 * k));
            }
            if (stopLeft > 0) scale = StopScale;
            if (!Mathf.Approximately(Time.timeScale, scale)) Time.timeScale = scale;
        }

        public void Reset()
        {
            stopLeft = slowLeft = 0;
            Time.timeScale = 1f;
        }
    }
}

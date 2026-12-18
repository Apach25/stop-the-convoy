using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StopConvoy
{
    // Global URP Volume built at runtime: bloom on the HDR neon, a vignette that turns red and pulses as the
    // core loses HP, and a chromatic-aberration kick on heavy impacts. Parameters are written in place (no GC).
    public sealed class PostFx
    {
        static readonly Color VignetteCalm = new Color(0.02f, 0.03f, 0.06f);
        static readonly Color VignetteDanger = new Color(0.75f, 0.02f, 0.02f);
        const float VignetteBase = 0.3f;

        readonly Vignette vignette;
        readonly ChromaticAberration aberration;
        float danger, kick, pulse;

        public PostFx()
        {
            var go = new GameObject("PostFx");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "StopConvoyPost";
            volume.sharedProfile = profile;

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 1.3f;    // bright daylight deck: only HDR FX bloom
            bloom.intensity.value = 1.25f;
            bloom.scatter.value = 0.65f;
            bloom.highQualityFiltering.value = true;

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.Neutral;

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.value = 0f;
            color.contrast.value = 22f;
            color.saturation.value = 4f;

            vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = VignetteBase;
            vignette.smoothness.value = 0.45f;
            vignette.color.value = VignetteCalm;

            aberration = profile.Add<ChromaticAberration>(true);
            aberration.intensity.value = 0f;
        }

        // 0 = core healthy, 1 = core about to blow.
        public void SetDanger(float d) => danger = Mathf.Clamp01(d);

        public void Kick(float amount) => kick = Mathf.Max(kick, amount);

        public void Tick(float dt)
        {
            kick = Mathf.Max(0, kick - dt * 2.2f);
            aberration.intensity.value = Mathf.Min(1f, kick);

            pulse += dt * Mathf.Lerp(2f, 7f, danger);
            float beat = 0.5f + 0.5f * Mathf.Sin(pulse);
            vignette.intensity.value = VignetteBase + danger * (0.12f + 0.12f * beat);
            vignette.color.value = Color.Lerp(VignetteCalm, VignetteDanger, danger * (0.6f + 0.4f * beat));
        }
    }
}

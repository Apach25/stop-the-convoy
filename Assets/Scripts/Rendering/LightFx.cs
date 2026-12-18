using UnityEngine;

namespace StopConvoy
{
    // Short-lived point lights for shots, hits and explosions: a fixed ring of pre-created lights, reused
    // oldest-first. An idle light is parked far off-screen at zero intensity, where light culling skips it.
    public sealed class LightFx
    {
        readonly Light[] lights;
        readonly float[] life, maxLife, peak;
        int next;
        static readonly Vector3 Parked = new Vector3(0, 1000f, 0);

        public LightFx(Transform root, int count)
        {
            var parent = new GameObject("FlashLights").transform;
            parent.SetParent(root, false);
            lights = new Light[count];
            life = new float[count];
            maxLife = new float[count];
            peak = new float[count];
            for (int i = 0; i < count; i++)
            {
                lights[i] = SceneLights.Point(parent, "Flash", Parked, Color.white, 1f, 0f);
            }
        }

        public void Flash(Vector2 pos, Color color, float radius, float intensity, float duration)
        {
            int i = next;
            next = (next + 1) % lights.Length;
            var l = lights[i];
            l.transform.position = SceneLights.Above(pos);
            l.color = color;
            l.range = radius * SceneLights.RangeMul;
            intensity *= SceneLights.IntensityMul;
            l.intensity = intensity;
            life[i] = maxLife[i] = duration;
            peak[i] = intensity;
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                if (life[i] <= 0) continue;
                life[i] -= dt;
                if (life[i] <= 0) { Park(i); continue; }
                float k = life[i] / maxLife[i];
                lights[i].intensity = peak[i] * k * k;   // fast attack, eased decay
            }
        }

        public void ReleaseAll()
        {
            for (int i = 0; i < lights.Length; i++) { life[i] = 0; Park(i); }
        }

        void Park(int i)
        {
            lights[i].intensity = 0;
            lights[i].transform.position = Parked;
        }
    }
}

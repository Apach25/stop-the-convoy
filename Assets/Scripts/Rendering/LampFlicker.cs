using System.Collections.Generic;
using UnityEngine;

namespace StopConvoy
{
    // Wall lamps: a slow breathing glow per lamp plus an occasional failing-tube flicker on a few of them.
    // One component animates all lamps of a level.
    public sealed class LampFlicker : MonoBehaviour
    {
        readonly List<Light> lamps = new List<Light>();
        readonly List<float> baseIntensity = new List<float>();
        readonly List<float> seed = new List<float>();

        readonly List<Light> beacons = new List<Light>();
        readonly List<float> beaconBase = new List<float>();

        // Rotating warning beacon: a sharp sweep of light every ~0.9 s, neighbours out of phase.
        public void AddBeacon(Light lamp)
        {
            beacons.Add(lamp);
            beaconBase.Add(lamp.intensity);
        }

        public void Add(Light lamp)
        {
            lamps.Add(lamp);
            baseIntensity.Add(lamp.intensity);
            seed.Add(Random.value * 100f);
        }

        void Update()
        {
            float t = Time.time;
            for (int i = 0; i < lamps.Count; i++)
            {
                float s = seed[i];
                float breathe = 0.85f + 0.15f * Mathf.Sin(t * 1.7f + s);
                // every ~4th lamp is a "bad tube": Perlin noise below the threshold blinks it out
                bool bad = ((int)s & 3) == 0;
                float blink = bad && Mathf.PerlinNoise(t * 9f, s) < 0.3f ? 0.15f : 1f;
                lamps[i].intensity = baseIntensity[i] * breathe * blink;
            }
            for (int i = 0; i < beacons.Count; i++)
            {
                float w = Mathf.Max(0, Mathf.Sin(t * 7f + i * 1.9f));
                beacons[i].intensity = beaconBase[i] * (0.15f + 0.85f * w * w * w);
            }
        }
    }
}

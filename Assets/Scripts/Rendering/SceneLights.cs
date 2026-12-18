using UnityEngine;
using UnityEngine.Rendering;

namespace StopConvoy
{
    // The scene's real-time lights, built from code. The game is played on the XY plane and seen by a tilted
    // perspective camera, so "up" (away from the deck, towards the camera) is -Z.
    //
    // Gameplay code still thinks in deck units: a lamp has a position on the deck, a radius and a brightness.
    // This class turns those into point lights hanging above the deck.
    public static class SceneLights
    {
        public const float LampHeight = 0.9f;      // how far above the deck a point light hangs
        public const float RangeMul = 1.7f;        // deck radius -> light range (the light sits above the deck)
        public const float IntensityMul = 5f;      // deck brightness -> point light intensity

        // Dim cool ambient + one soft-shadowed key light from the upper left: the deck stays dark gunmetal,
        // and everything that glows (neon, tracers, fire, the reactor) reads against it.
        public static void Setup(Transform parent)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.27f, 0.28f, 0.31f);
            // Something for the metal to reflect: a small procedural sky cube - dark, with a cool band of light overhead
            // and a warm glow low on one side - so armour edges and the glossy deck pick up highlights.
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = BuildReflection();
            RenderSettings.reflectionIntensity = 1f;

            var go = new GameObject("KeyLight");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.LookRotation(new Vector3(0.5f, 0.4f, 1f), Vector3.up);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(0.95f, 0.96f, 1f);
            l.intensity = 1.5f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.8f;
        }

        // "Up" in this world is -Z: the bright band sits on the cube face the deck's normal points at.
        static Cubemap BuildReflection()
        {
            const int N = 32;
            var cube = new Cubemap(N, TextureFormat.RGBAHalf, true) { name = "SceneReflection" };
            var px = new Color[N * N];
            for (int face = 0; face < 6; face++)
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1;
                        Vector3 d = ((CubemapFace)face) switch
                        {
                            CubemapFace.PositiveX => new Vector3(1, -v, -u),
                            CubemapFace.NegativeX => new Vector3(-1, -v, u),
                            CubemapFace.PositiveY => new Vector3(u, 1, v),
                            CubemapFace.NegativeY => new Vector3(u, -1, -v),
                            CubemapFace.PositiveZ => new Vector3(u, -v, 1),
                            _ => new Vector3(-u, -v, -1),
                        };
                        d.Normalize();
                        float up = Mathf.Clamp01(-d.z);                                   // towards the "sky"
                        float band = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(d.x) * 2.2f), 2f) * up;   // a strip light overhead
                        float warm = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, new Vector3(0.6f, -0.7f, -0.35f).normalized)), 6f);
                        Color c = new Color(0.05f, 0.06f, 0.08f) + new Color(0.35f, 0.45f, 0.6f) * (up * 0.5f)
                                  + new Color(1.6f, 1.9f, 2.4f) * band + new Color(1.8f, 1.0f, 0.5f) * warm;
                        px[y * N + x] = c;
                    }
                cube.SetPixels(px, (CubemapFace)face);
            }
            cube.Apply(true);
            return cube;
        }

        public static Light Point(Transform parent, string name, Vector2 position, Color color, float radius,
                                  float intensity, bool active = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = Above(position);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = radius * RangeMul;
            l.intensity = intensity * IntensityMul;
            l.shadows = LightShadows.None;
            go.SetActive(active);
            return l;
        }

        public static Vector3 Above(Vector2 deckPoint) => new Vector3(deckPoint.x, deckPoint.y, -LampHeight);
    }
}

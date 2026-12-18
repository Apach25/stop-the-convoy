using System.Collections.Generic;
using UnityEngine;

// Sprite loading (generated PNGs + their normal maps) and procedural fallbacks drawn with signed-distance functions.
namespace StopConvoy
{
public static class Art
{
    public const float PPU = 100f;
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    static Material litMat, unlitMat;
    static readonly SecondarySpriteTexture[] noSecondary = new SecondarySpriteTexture[0];

    // URP 2D: lit sprites react to Light2D (and use their normal map); unlit ones are emissive (FX, glows, UI-ish bits).
    // Both are assets in Resources/Materials (Editor/RenderSetup.cs), so their shaders always ship.
    public static Material SpriteMat => litMat != null ? litMat : (litMat = LoadMat("SpriteLit"));
    public static Material UnlitMat => unlitMat != null ? unlitMat : (unlitMat = LoadMat("SpriteUnlit"));

    static Material LoadMat(string name)
    {
        var m = Resources.Load<Material>("Materials/" + name);
        if (m != null) return m;
        Debug.LogError($"[StopConvoy] Missing Resources/Materials/{name}.mat (run Stop the Convoy/Apply Project Settings)");
        var go = new GameObject("tmp");
        m = go.AddComponent<SpriteRenderer>().sharedMaterial;
        Object.Destroy(go);
        return m;
    }

    // Normal map baked by Tools/normals.py, or null.
    public static Texture2D LoadNormal(string name) => Resources.Load<Texture2D>("Sprites/Normals/" + name + "_n");

    // Loads Assets/Resources/Sprites/<name>.png as a sprite `worldWidth` units wide.
    // pivot is in normalized sprite coordinates. Returns null if the file is missing.
    public static Sprite Load(string name, float worldWidth, Vector2? pivot = null)
    {
        string key = $"res_{name}_{worldWidth}_{pivot}";
        if (cache.TryGetValue(key, out var s)) return s;
        var tex = Resources.Load<Texture2D>("Sprites/" + name);
        if (tex == null) return null;
        tex.wrapMode = TextureWrapMode.Clamp;
        var normal = LoadNormal(name);
        if (normal != null) normal.wrapMode = TextureWrapMode.Clamp;
        // The normal map rides along as the sprite's secondary texture "_NormalMap" (read by Sprite-Lit-Default).
        var secondary = normal != null
            ? new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = normal } }
            : noSecondary;
        s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot ?? new Vector2(.5f, .5f),
                          tex.width / worldWidth, 0, SpriteMeshType.FullRect, Vector4.zero, false, secondary);
        cache[key] = s;
        return s;
    }

    public static Texture2D LoadTex(string name, bool repeat)
    {
        var tex = Resources.Load<Texture2D>("Sprites/" + name);
        if (tex != null) tex.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        return tex;
    }

    // Pre-rendered 3/4-view unit (Tools/blender): Sprites/Units/<name>.png is a 4x4 sheet of 16 directions
    // (frame i faces i*22.5 deg, counter-clockwise from +X, row-major from the top-left), with a matching
    // normal-map sheet in Units/Normals/<name>_n.png. Returns null if the sheet is missing.
    public const int UnitDirections = 16;
    static readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();

    public static Sprite[] LoadUnitSheet(string name, float frameWorldWidth)
    {
        string baseName = name.EndsWith("_burnt") ? name.Substring(0, name.Length - 6) : name;
        return LoadSheet("Units/" + name, "Units/Normals/" + baseName + "_n", 4, 4, frameWorldWidth);
    }

    // Sprites/<path>.png cut into cols x rows equal frames (row-major from the top-left), each frameWorldWidth
    // units wide, pivot in the frame centre, with the matching normal-map sheet. Cached; null if missing.
    public static Sprite[] LoadSheet(string path, string normalPath, int cols, int rows, float frameWorldWidth)
    {
        if (sheets.TryGetValue(path, out var frames)) return frames;
        var tex = Resources.Load<Texture2D>("Sprites/" + path);
        if (tex == null) { sheets[path] = null; return null; }
        var normal = normalPath != null ? Resources.Load<Texture2D>("Sprites/" + normalPath) : null;
        var secondary = normal != null
            ? new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = normal } }
            : noSecondary;
        int fw = tex.width / cols, fh = tex.height / rows;
        frames = new Sprite[cols * rows];
        for (int i = 0; i < frames.Length; i++)
        {
            int col = i % cols, row = i / cols;
            var rect = new Rect(col * fw, tex.height - (row + 1) * fh, fw, fh);
            frames[i] = Sprite.Create(tex, rect, new Vector2(.5f, .5f), fw / frameWorldWidth, 0,
                                      SpriteMeshType.FullRect, Vector4.zero, false, secondary);
        }
        sheets[path] = frames;
        return frames;
    }

    // Single pre-rendered prop (Tools/blender/props.py): Sprites/Props/<name>.png + Props/Normals/<name>_n.png.
    public static Sprite LoadProp(string name, float worldWidth)
    {
        var s = LoadSheet("Props/" + name, "Props/Normals/" + name + "_n", 1, 1, worldWidth);
        return s?[0];
    }

    // Blender renders at metres; the game draws 0.65 world units per metre (Enemy.UnitFrameWidth = 4 m frame).
    public const float UnitsPerMetre = 0.65f;
    // The 3/4 camera is 52 deg above the ground: ground depth is squashed by sin, height shows as cos.
    public const float ViewSin = 0.7880108f, ViewCos = 0.6156615f;

    // Screen offset (world units) of a point `metres` above the ground, and of a ground point rotated by `angle`.
    public static Vector2 Project(float groundX, float groundY, float height) =>
        new Vector2(groundX, groundY * ViewSin + height * ViewCos) * UnitsPerMetre;

    // Direction frame for an angle in degrees (0 = facing +X, counter-clockwise).
    public static int UnitFrame(float angle)
    {
        int f = Mathf.RoundToInt(angle / (360f / UnitDirections)) % UnitDirections;
        return f < 0 ? f + UnitDirections : f;
    }

    // HDR tint for unlit sprites: values above 1 cross the bloom threshold.
    public static Color Hdr(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

    static Sprite Make(string key, int w, int h, Vector2 pivot, float ppu, System.Func<float, float, Color> f)
    {
        if (cache.TryGetValue(key, out var s)) return s;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = f(x + 0.5f - w * 0.5f, y + 0.5f - h * 0.5f);
        tex.SetPixels32(px);
        tex.Apply(false, true);
        s = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, ppu, 0, SpriteMeshType.FullRect);
        cache[key] = s;
        return s;
    }

    public static float SdRound(float x, float y, float hw, float hh, float r)
    {
        float qx = Mathf.Abs(x) - hw + r, qy = Mathf.Abs(y) - hh + r;
        float ox = Mathf.Max(qx, 0), oy = Mathf.Max(qy, 0);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
    }

    static float Cov(float sd) => Mathf.Clamp01(0.5f - sd);
    static Color A(Color c, float a) { c.a *= a; return c; }

    // Rounded rectangle with a border, sizes in world units.
    public static Sprite Panel(float wu, float hu, float ru, float bu, Color fill, Color edge)
    {
        int w = Mathf.CeilToInt(wu * PPU) + 4, h = Mathf.CeilToInt(hu * PPU) + 4;
        float hw = wu * PPU / 2, hh = hu * PPU / 2, r = Mathf.Min(ru * PPU, Mathf.Min(hw, hh)), b = bu * PPU;
        string key = $"p{wu}_{hu}_{ru}_{bu}_{fill}_{edge}";
        return Make(key, w, h, new Vector2(.5f, .5f), PPU, (x, y) =>
        {
            float sd = SdRound(x, y, hw, hh, r);
            Color c = b > 0 ? Color.Lerp(fill, edge, Mathf.Clamp01(sd + b + 0.5f)) : fill;
            // subtle top highlight
            float hl = Mathf.Clamp01((y / hh) * 0.5f + 0.5f);
            c = Color.Lerp(c * 0.88f, c, hl); c.a = 1;
            return A(c, Cov(sd));
        });
    }

    public static Sprite Circle(float du, float bu, Color fill, Color edge)
    {
        int w = Mathf.CeilToInt(du * PPU) + 4;
        float r = du * PPU / 2, b = bu * PPU;
        string key = $"c{du}_{bu}_{fill}_{edge}";
        return Make(key, w, w, new Vector2(.5f, .5f), PPU, (x, y) =>
        {
            float sd = Mathf.Sqrt(x * x + y * y) - r;
            Color c = b > 0 ? Color.Lerp(fill, edge, Mathf.Clamp01(sd + b + 0.5f)) : fill;
            float hl = Mathf.Clamp01((y / r) * 0.5f + 0.5f);
            c = Color.Lerp(c * 0.85f, c, hl); c.a = 1;
            return A(c, Cov(sd));
        });
    }

    // Soft radial glow, 1 unit in diameter, white (tint via SpriteRenderer.color).
    public static Sprite Glow()
    {
        return Make("glow", 128, 128, new Vector2(.5f, .5f), 128, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y) / 64f;
            float a = Mathf.Clamp01(1 - d);
            return new Color(1, 1, 1, a * a);
        });
    }

    // Thin soft ring for shockwaves, 1 unit in diameter, white.
    public static Sprite Ring()
    {
        return Make("ring", 128, 128, new Vector2(.5f, .5f), 128, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y) / 64f;
            float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.12f);
            return new Color(1, 1, 1, a * a);
        });
    }

    // Soft puff for smoke.
    public static Sprite Puff()
    {
        return Make("puff", 64, 64, new Vector2(.5f, .5f), 64, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y) / 32f;
            float a = Mathf.Clamp01((1 - d) * 2f);
            return new Color(1, 1, 1, a);
        });
    }

    // Tracer streak: 1 unit long (scale Y for length), 0.12 wide, pivot at the top (bullet head), hot core
    // fading toward the tail.
    public static Sprite Streak()
    {
        return Make("streak", 16, 128, new Vector2(.5f, 1f), 128f, (x, y) =>
        {
            float t = (y + 64f) / 128f;                    // 0 tail .. 1 head
            float across = 1f - Mathf.Abs(x) / 8f;
            float a = Mathf.Pow(t, 1.6f) * Mathf.Clamp01(across * 1.4f);
            return new Color(1, 1, 1, a * Mathf.Lerp(0.6f, 1f, across));
        });
    }

    // Headlight cone: 1.8 units long, pivot at the narrow end (left), soft edges, fading with distance.
    public static Sprite Cone()
    {
        return Make("cone", 128, 72, new Vector2(0, .5f), 128 / 1.8f, (x, y) =>
        {
            float u = (x + 64f) / 128f;                       // 0 at the lamp, 1 at the far end
            float half = 4f + u * 30f;
            float edge = Mathf.Clamp01((half - Mathf.Abs(y)) / (half * 0.6f));
            float a = Mathf.Pow(1f - u, 1.4f) * edge * Mathf.Clamp01(u * 8f);
            return new Color(1, 1, 1, a);
        });
    }

    // Plain white box with pivot on the left edge (for HP bars).
    public static Sprite BarFill()
    {
        return Make("bar", 8, 8, new Vector2(0, .5f), 8, (x, y) => Color.white);
    }

    public static Texture2D DashTexture()
    {
        var t = new Texture2D(32, 4, TextureFormat.RGBA32, false);
        for (int x = 0; x < 32; x++)
            for (int y = 0; y < 4; y++)
                t.SetPixel(x, y, x < 18 ? Color.white : new Color(1, 1, 1, 0));
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Bilinear;
        t.Apply();
        return t;
    }

    // Industrial floor plates. Size in world units.
    public static Sprite Floor(float wu, float hu)
    {
        const float ppu = 40f;
        int w = Mathf.CeilToInt(wu * ppu), h = Mathf.CeilToInt(hu * ppu);
        Color baseC = new Color(0.12f, 0.17f, 0.18f);
        Color seam = new Color(0.07f, 0.10f, 0.11f);
        Color lite = new Color(0.16f, 0.22f, 0.23f);
        Color rivet = new Color(0.24f, 0.31f, 0.32f);
        return Make($"floor{wu}_{hu}", w, h, new Vector2(.5f, .5f), ppu, (x, y) =>
        {
            float X = x / ppu + 100f, Y = y / ppu + 100f;
            float lx = X % 2f, ly = Y % 2f;
            if (lx < 0.05f || ly < 0.05f) return seam;
            if (ly > 1.92f || lx > 1.95f) return lite;
            float rx = Mathf.Min(lx - 0.2f, 1.8f - lx), ry = Mathf.Min(ly - 0.2f, 1.8f - ly);
            Vector2 rv = new Vector2(lx < 1 ? lx - 0.2f : lx - 1.8f, ly < 1 ? ly - 0.2f : ly - 1.8f);
            if (rv.magnitude < 0.06f) return rivet;
            // faint diagonal tread pattern on alternate plates
            int px = Mathf.FloorToInt(X / 2f), py = Mathf.FloorToInt(Y / 2f);
            if (((px + py) & 1) == 0 && ((X + Y) * 6f % 1f) < 0.12f) return Color.Lerp(baseC, lite, 0.5f);
            float n = Mathf.PerlinNoise(X * 1.3f, Y * 1.3f) * 0.03f;
            return new Color(baseC.r + n, baseC.g + n, baseC.b + n);
        });
    }
}
}

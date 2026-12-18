using UnityEngine;

namespace StopConvoy
{
    // Draws the road (shadow + textured strip) with LineRenderers. Purely visual.
    public static class RoadView
    {
        // Returns the road material (null for the fallback road) so the game can scroll its chevrons.
        public static Material Build(Transform parent, RoadPath path)
        {
            var pos = new Vector3[path.Points.Count];
            for (int i = 0; i < pos.Length; i++) pos[i] = path.Points[i];

            // The road of the 3D scene: a lit strip of worn asphalt with painted edge lines and riveted steel kerbs
            // (Tools/concepts/b/road.jpg -> Resources/Models/road_c/_n, material built by Editor/ModelSetup.cs).
            var lit = Resources.Load<Material>("Models/Materials/road");
            if (lit != null)
            {
                const float w = 2.7f;
                Strip(parent, "Road", path, w, Color.white, -21, lit, w * 4f, 0.02f);   // the texture is 4:1
                Neon(parent, path, w);
                return null;   // a shared asset: nothing for the game to scroll or destroy
            }
            // road_clean (Tools/road_tex.py): one tile = one centre-dash period, as long as the road is wide.
            var roadTex = Art.LoadTex("road_clean", true);
            if (roadTex != null)
            {
                const float w = 2.5f;
                Strip(parent, "Shadow", path, w + 0.3f, new Color(0.01f, 0.012f, 0.02f, 0.55f), -23, Art.UnlitMat, 1f);
                var mat = new Material(Art.SpriteMat) { mainTexture = roadTex, mainTextureScale = Vector2.one };
                var normal = Art.LoadNormal("road_clean");
                if (normal != null)
                {
                    normal.wrapMode = TextureWrapMode.Repeat;
                    mat.SetTexture("_NormalMap", normal);   // LineRenderer has no sprite: the lit shader takes it from the material
                }
                Strip(parent, "Road", path, w, RoadTint, -21, mat, w);
                Neon(parent, path, w);
                return mat;
            }
            Line(parent, "Curb", pos, 1.55f, new Color(0.32f, 0.38f, 0.42f), -22, null, LineTextureMode.Stretch);
            Line(parent, "Road", pos, 1.3f, new Color(0.1f, 0.12f, 0.14f), -21, null, LineTextureMode.Stretch);
            var dash = new Material(Art.SpriteMat) { mainTexture = Art.DashTexture(), mainTextureScale = new Vector2(1.6f, 1) };
            Line(parent, "Dash", pos, 0.09f, new Color(1f, 0.85f, 0.3f, 0.85f), -20, dash, LineTextureMode.Tile);
            return null;
        }

        // Neon kerbs: a thin HDR line (it blooms) over a wide soft one, down both sides of the road.
        static void Neon(Transform parent, RoadPath path, float w)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var edge = Offset(path, side * (w * 0.5f + 0.09f));
                Line(parent, "NeonGlow", edge, 0.42f, new Color(NeonEdge.r, NeonEdge.g, NeonEdge.b, 0.10f), -20, Art.UnlitMat, LineTextureMode.Stretch);
                Line(parent, "Neon", edge, 0.055f, NeonEdge, -19, Art.UnlitMat, LineTextureMode.Stretch);
            }
        }

        // The road surface as a real mesh: one quad per path segment, left and right edges offset from the centre line.
        // (A wide LineRenderer folds over itself on the inside of a bend.) U runs along the road, one tile per `tile` units.
        static void Strip(Transform parent, string name, RoadPath path, float width, Color color, int order, Material mat, float tile, float depth = 0f)
        {
            var left = Offset(path, width * 0.5f);
            var right = Offset(path, -width * 0.5f);
            int n = left.Length;
            var verts = new Vector3[n * 2];
            var uv = new Vector2[n * 2];
            var cols = new Color[n * 2];
            var tris = new int[(n - 1) * 6];
            float along = 0;
            for (int i = 0; i < n; i++)
            {
                if (i > 0) along += ((Vector2)path.Points[i] - (Vector2)path.Points[i - 1]).magnitude;
                verts[i * 2] = left[i];
                verts[i * 2 + 1] = right[i];
                uv[i * 2] = new Vector2(along / tile, 1);
                uv[i * 2 + 1] = new Vector2(along / tile, 0);
                cols[i * 2] = cols[i * 2 + 1] = color;
                if (i == n - 1) break;
                int t = i * 6, v = i * 2;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = name, vertices = verts, uv = uv, colors = cols, triangles = tris };
            mesh.RecalculateNormals();    // faces the camera (-Z); the lit road needs normals and tangents
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0, 0, depth);   // a hair behind the flat glows and decals drawn at z = 0
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        static readonly Color NeonEdge = new Color(0.35f, 1.9f, 2.6f, 1f);
        static readonly Color RoadTint = new Color(0.36f, 0.38f, 0.43f, 0.93f);   // a dark track laid into the deck, not bright asphalt

        // The road's polyline moved sideways by `d` (positive = to the left of the driving direction).
        static Vector3[] Offset(RoadPath path, float d)
        {
            var p = path.Points;
            var r = new Vector3[p.Count];
            for (int i = 0; i < r.Length; i++)
            {
                Vector2 dir = (p[Mathf.Min(i + 1, r.Length - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                r[i] = p[i] + new Vector2(-dir.y, dir.x) * d;
            }
            return r;
        }

        // Chevrons crawl along the road toward the core (texture offset; no allocations).
        public static void Scroll(Material road, float time, float speed)
        {
            if (road == null) return;
            var o = new Vector2(-(time * speed % 1f), 0);
            road.mainTextureOffset = o;
            road.SetTextureOffset(NormalMapId, o);
        }

        static readonly int NormalMapId = Shader.PropertyToID("_NormalMap");

        static void Line(Transform parent, string name, Vector3[] pos, float width, Color col, int order, Material mat, LineTextureMode mode)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.transform.SetParent(parent, false);
            lr.useWorldSpace = true;
            lr.positionCount = pos.Length;
            lr.SetPositions(pos);
            lr.widthMultiplier = width;
            lr.numCornerVertices = 6;
            lr.numCapVertices = 6;
            lr.sharedMaterial = mat != null ? mat : Art.SpriteMat;
            lr.textureMode = mode;
            lr.startColor = lr.endColor = col;
            lr.sortingOrder = order;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
        }
    }
}

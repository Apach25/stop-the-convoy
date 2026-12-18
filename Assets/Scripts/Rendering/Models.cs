using System.Collections.Generic;
using UnityEngine;

namespace StopConvoy
{
    // 3D models from Resources/Models (FBX). The game is played on the XY plane with "up" = -Z, and models come
    // from different tools at different sizes and orientations, so Spawn() normalises an instance: it is scaled
    // to the requested length, centred, stood on the deck and turned so its nose points along the parent's +X.
    public static class Models
    {
        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        static readonly List<MeshFilter> filters = new List<MeshFilter>();
        static readonly List<Renderer> renderers = new List<Renderer>();

        // Model space as imported from Blender (Tools/blender/export_models.py): nose = -X, up = +Y.
        // LookRotation(forward, up): the model's +Y goes to "up" (-Z); its +Z (the vehicle's right) to deck -Y.
        static readonly Quaternion Stand = Quaternion.LookRotation(Vector3.down, Vector3.back);

        public static GameObject Load(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!prefabs.TryGetValue(name, out var p)) prefabs[name] = p = Resources.Load<GameObject>("Models/" + name);
            return p;
        }

        // Returns the pivot (child of `parent`, at its origin on the deck) holding the fitted model, or null when
        // there is no such model. `yaw` turns the model about its own up axis (for models whose nose is not -X).
        public static Transform Spawn(string name, Transform parent, float length, float yaw = 0f)
        {
            var prefab = Load(name);
            if (prefab == null) return null;
            var pivot = new GameObject("Model").transform;
            pivot.SetParent(parent, false);
            pivot.localRotation = Stand * Quaternion.Euler(0, yaw, 0);

            var inst = Object.Instantiate(prefab, pivot, false).transform;
            inst.localPosition = Vector3.zero;
            // generated models come with one material built by Editor/ModelSetup.cs (Resources/Models/Materials/<name>)
            var mat = Resources.Load<Material>("Models/Materials/" + name);
            if (mat != null)
            {
                inst.GetComponentsInChildren(renderers);
                foreach (var r in renderers) r.sharedMaterial = mat;
                renderers.Clear();
            }
            // bounds of all meshes in the pivot's space (the instance may carry its own import rotation / scale)
            inst.GetComponentsInChildren(filters);
            var b = new Bounds();
            bool any = false;
            foreach (var f in filters)
            {
                if (f.sharedMesh == null) continue;
                var mb = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1));
                    var p = pivot.InverseTransformPoint(f.transform.TransformPoint(corner));
                    if (any) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            filters.Clear();
            if (!any) return pivot;
            float size = Mathf.Max(b.size.x, b.size.z);
            float k = size > 1e-4f ? length / size : 1f;
            inst.localScale *= k;
            inst.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z) * k;
            return pivot;
        }
    }
}

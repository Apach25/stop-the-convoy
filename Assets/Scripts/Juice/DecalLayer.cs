using UnityEngine;

namespace StopConvoy
{
    // Scorch marks that stay on the road until the level ends: a fixed ring of SpriteRenderers on the floor,
    // the oldest reused first when it fills up. Lit, so lamps and flashes play over them.
    public sealed class DecalLayer
    {
        readonly SpriteRenderer[] marks;
        readonly Sprite[] scorch;
        int next;

        public DecalLayer(Transform root, int capacity)
        {
            var parent = new GameObject("Decals").transform;
            parent.SetParent(root, false);
            scorch = new[] { Art.Load("scorch_0", 1f), Art.Load("scorch_1", 1f), Art.Load("scorch_2", 1f) };
            marks = new SpriteRenderer[capacity];
            for (int i = 0; i < capacity; i++)
            {
                var sr = new GameObject("Scorch").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(parent, false);
                sr.sharedMaterial = Art.SpriteMat;
                sr.sortingOrder = -19;   // above the road (-21), below everything that moves
                sr.enabled = false;
                marks[i] = sr;
            }
        }

        public void Scorch(Vector2 p, float size)
        {
            var s = scorch[Random.Range(0, scorch.Length)];
            if (s == null) return;
            var sr = marks[next];
            next = (next + 1) % marks.Length;
            sr.sprite = s;
            sr.transform.SetPositionAndRotation(p, Quaternion.Euler(0, 0, Random.Range(0f, 360f)));
            sr.transform.localScale = Vector3.one * (1.5f * size * Random.Range(0.85f, 1.15f));
            sr.color = new Color(1, 1, 1, Random.Range(0.75f, 0.95f));
            sr.enabled = true;
        }

        public void Clear()
        {
            for (int i = 0; i < marks.Length; i++) marks[i].enabled = false;
            next = 0;
        }
    }
}

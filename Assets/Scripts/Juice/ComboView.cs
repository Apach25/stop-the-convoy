using UnityEngine;

namespace StopConvoy
{
    // "x7 COMBO" above the turret: counts hits in a row; a miss (bullet expires) breaks it.
    // Pops on every hit, heats from white to orange as it grows, fades out when the streak ends.
    public sealed class ComboView
    {
        const int ShowFrom = 3;
        readonly Transform t;
        readonly TextMesh text, shadow;
        int count;
        float pop, visible, hold;

        public int Count => count;

        public ComboView(Transform root, Vector2 position)
        {
            var go = new GameObject("Combo");
            go.transform.SetParent(root, false);
            go.transform.position = position;
            t = go.transform;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(t, false);
            sh.transform.localPosition = new Vector3(0.05f, -0.05f, 0);
            shadow = Make(sh, font, 69);
            text = Make(go, font, 70);
            SetAlpha(0);
        }

        static TextMesh Make(GameObject go, Font font, int order)
        {
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 64;
            tm.fontStyle = FontStyle.BoldAndItalic;
            tm.characterSize = 0.07f;
            tm.anchor = TextAnchor.MiddleCenter;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingLayerID = SortLayers.Fx;
            mr.sortingOrder = order;
            return tm;
        }

        public void MoveTo(Vector2 position) => t.position = position;

        public void Hit()
        {
            count++;
            if (count < ShowFrom) return;
            string s = NumberStrings.Combo(count);
            text.text = s;
            shadow.text = s;
            pop = 1f;
            hold = 1.4f;
            visible = 1f;
        }

        public void Miss() { count = 0; hold = Mathf.Min(hold, 0.25f); }

        public void Reset() { count = 0; hold = 0; visible = 0; SetAlpha(0); }

        public void Tick(float dt)
        {
            if (visible <= 0) return;
            hold -= dt;
            if (hold <= 0) visible = Mathf.Max(0, visible - dt * 3f);
            pop = Mathf.Max(0, pop - dt * 6f);
            float heat = Mathf.Clamp01((count - ShowFrom) / 15f);
            var c = Color.Lerp(Color.white, Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(1f, 0.4f, 0.1f), heat), Mathf.Min(1, heat * 3));
            c.a = visible;
            text.color = c;
            shadow.color = new Color(0, 0, 0, 0.8f * visible);
            t.localScale = Vector3.one * (1f + 0.45f * pop * pop + 0.25f * heat);
        }

        void SetAlpha(float a)
        {
            text.color = new Color(1, 1, 1, a);
            shadow.color = new Color(0, 0, 0, a);
        }
    }
}

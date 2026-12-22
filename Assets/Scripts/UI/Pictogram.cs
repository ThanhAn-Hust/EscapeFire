using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EscapeFire.UI
{
    /// <summary>White pictograms (Resources/UI/Icons, drawn by Tools/make_icons.py) for boards, subtitle and wrist.</summary>
    public static class Pictogram
    {
        public static readonly Color Good = new Color(0.18f, 0.72f, 0.36f), Partly = new Color(0.95f, 0.62f, 0.1f), Bad = new Color(0.88f, 0.24f, 0.22f);

        public static Texture2D Get(string name) => Resources.Load<Texture2D>("UI/Icons/" + name);

        /// <summary>A flat see-through picture or coloured plate in the world (local units = metres), drawn in <paramref name="layer"/> order.</summary>
        public static Renderer Quad(Transform parent, string name, string icon, Color color, Vector3 at, Vector2 size, int layer)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = at;
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            EscapeFire.Core.RuntimeVisuals.MakeTransparent(mat);
            if (icon != null) mat.SetTexture("_BaseMap", Get(icon));
            mat.SetColor("_BaseColor", color);
            mat.renderQueue = 3950 + layer;
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        /// <summary>A picture (or, without <paramref name="icon"/>, a plain coloured plate) on a canvas.</summary>
        public static RawImage Ui(Transform parent, string name, string icon, Color color, Vector2 at, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = at;
            rt.sizeDelta = size;
            var img = go.GetComponent<RawImage>();
            img.texture = icon != null ? Get(icon) : null;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI UiText(Transform parent, string name, string text, float size, Vector2 at, Vector2 box,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = at;
            rt.sizeDelta = box;
            var t = go.GetComponent<TextMeshProUGUI>();
            t.text = text;
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = size * 0.7f;
            return t;
        }
    }
}

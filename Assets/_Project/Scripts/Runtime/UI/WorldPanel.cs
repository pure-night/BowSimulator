using UnityEngine;
using UnityEngine.UI;

namespace BowSimulator.UI
{
    // UI coordinates are millimetres. The origin is the centre of the screen.
    public sealed class WorldPanel
    {
        public static readonly Color Ink = new Color32(13, 33, 34, 255);
        public static readonly Color Field = new Color32(26, 56, 56, 255);
        public static readonly Color Paper = new Color32(245, 245, 225, 255);
        public static readonly Color Mint = new Color32(126, 236, 203, 255);
        public static readonly Color Gold = new Color32(255, 204, 103, 255);
        private readonly Font _font;
        private readonly Material _material;
        public RectTransform Root { get; }

        public WorldPanel(string name, Transform parent, Font font, int width, int height, Material overlay = null)
        {
            _font = font;
            _material = overlay;
            Root = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            Root.SetParent(parent, false);
            Root.localScale = Vector3.one * 0.001f;
            var canvas = Root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = overlay ? 100 : 0;
            Root.sizeDelta = new Vector2(width, height);
            Box(0, 0, width, height, Ink);
        }

        public Image Box(float x, float y, float width, float height, Color color)
            => Add<Image>("Field", x, y, width, height, color);

        public PanelRing Ring(float x, float y, float diameter, Color color, float thickness = 0f)
        {
            var ring = Add<PanelRing>("Ring", x, y, diameter, diameter, color);
            ring.Set(thickness, 1f);
            return ring;
        }

        public Text Label(string content, float x, float y, float width, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleCenter, bool isBold = false)
        {
            var label = Add<Text>("Label", x, y, width, size * 1.45f, color);
            label.font = _font;
            label.fontSize = size;
            label.fontStyle = isBold ? FontStyle.Bold : FontStyle.Normal;
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.alignment = alignment;
            label.text = content;
            return label;
        }

        private T Add<T>(string name, float x, float y, float w, float h, Color color) where T : Graphic
        {
            var node = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            node.SetParent(Root, false);
            node.sizeDelta = new Vector2(w, h);
            node.anchoredPosition = new Vector2(x, y);
            var graphic = node.gameObject.AddComponent<T>();
            graphic.raycastTarget = false;
            if (_material) graphic.material = _material;
            graphic.color = color;
            return graphic;
        }
    }
}

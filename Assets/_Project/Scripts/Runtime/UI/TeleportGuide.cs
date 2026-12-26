using BowSimulator.Locomotion;
using UnityEngine;
using UnityEngine.UI;

namespace BowSimulator.UI
{
    // A repeating texture draws the rejected arc in one pass.
    public sealed class TeleportGuide
    {
        private static readonly Color Allowed = new Color32(191, 239, 255, 255);
        private static readonly Color Denied = new Color32(255, 122, 20, 255);
        private readonly LineRenderer _path;
        private readonly LineRenderer _ring;
        private readonly LineRenderer _cross;
        private readonly Image _curtain;
        private readonly Transform _eye;
        private readonly Texture2D _dash;
        private readonly Material _dashed;
        private readonly Material _solid;
        private const int Segments = 64;
        private const float CrossRadius = 0.075f;

        public TeleportGuide(Transform root, Transform eye, Material overlay, float radius)
        {
            _eye = eye;
            _solid = overlay;
            _dash = new Texture2D(4, 1, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            _dash.SetPixels(new[] { Color.white, Color.white, Color.white, Color.clear });
            _dash.Apply(false, true);
            _dashed = new Material(overlay) { mainTexture = _dash, mainTextureScale = new Vector2(4,1) };
            _path = Stroke("Parabola", root, overlay, 0.012f);
            _path.textureMode = LineTextureMode.Tile;
            _ring = Stroke("Landing", root, overlay, 0.02f);
            _ring.loop = true;
            _ring.useWorldSpace = false;
            _ring.positionCount = Segments;
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * 2f * Mathf.PI / Segments;
                _ring.SetPosition(i, new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius);
            }
            _cross = Stroke("Invalid", root, overlay, 0.02f);
            _cross.useWorldSpace = false;
            _cross.startColor = _cross.endColor = Denied;
            _cross.positionCount = 5;
            _cross.SetPosition(0, new Vector3(-1,1,0) * CrossRadius);
            _cross.SetPosition(1, new Vector3(1,-1,0) * CrossRadius);
            _cross.SetPosition(2, Vector3.zero);
            _cross.SetPosition(3, new Vector3(1,1,0) * CrossRadius);
            _cross.SetPosition(4, new Vector3(-1,-1,0) * CrossRadius);
            var node = (RectTransform)new GameObject("Blink", typeof(RectTransform)).transform;
            node.SetParent(eye, false);
            node.localPosition = Vector3.forward * 0.2f;
            node.sizeDelta = Vector2.one * 3f;
            var canvas = node.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 500;
            _curtain = node.gameObject.AddComponent<Image>();
            _curtain.material = overlay;
            _curtain.raycastTarget = false;
            _curtain.enabled = false;
        }

        private static LineRenderer Stroke(string name, Transform root, Material material, float size)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(root, false);
            line.enabled = false;
            line.sharedMaterial = material;
            line.startColor = line.endColor = Allowed;
            line.widthMultiplier = size;
            line.numCapVertices = 3;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        public void Draw(RangeTravel travel)
        {
            _curtain.enabled = travel.Opacity > 0;
            if (_curtain.enabled) _curtain.color = new Color(0,0,0,travel.Opacity);
            var arc = travel.Arc;
            bool hasPath = travel.HasArc && arc.Count > 1;
            _path.enabled = hasPath;
            _ring.enabled = hasPath && travel.IsValid;
            _cross.enabled = hasPath && !travel.IsValid;
            if (!hasPath) return;
            _path.positionCount = arc.Count;
            for (int i = 0; i < arc.Count; i++) _path.SetPosition(i, arc[i]);
            _path.sharedMaterial = travel.IsValid ? _solid : _dashed;
            _path.startColor = _path.endColor = travel.IsValid ? Allowed : Denied;
            if (travel.IsValid) _ring.transform.position = arc.End + Vector3.up * 0.005f;
            else _cross.transform.SetPositionAndRotation(arc.End, _eye.rotation);
        }

        public void Release()
        {
            if (_curtain)
            {
                _curtain.gameObject.SetActive(false);
                Object.Destroy(_curtain.gameObject);
            }
            Object.Destroy(_dash);
            Object.Destroy(_dashed);
        }
    }
}

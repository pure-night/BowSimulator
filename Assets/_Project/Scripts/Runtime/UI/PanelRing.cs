using UnityEngine;
using UnityEngine.UI;

namespace BowSimulator.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PanelRing : Graphic
    {
        public PanelRing() => useLegacyMeshGeneration = false;

        private float _thickness;
        private float _fill;

        public void Set(float thickness, float fill)
        {
            if (_fill == fill && _thickness == thickness) return;
            _thickness = thickness;
            _fill = Mathf.Clamp01(fill);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_fill <= 0) return;
            float outer = rectTransform.rect.width * 0.5f;
            float inner = _thickness <= 0 ? 0 : Mathf.Max(0, outer - _thickness);
            int steps = Mathf.CeilToInt((outer > 100 ? 160 : 48) * _fill);
            for (int i = 0; i <= steps; i++)
            {
                float t = 2 * Mathf.PI * _fill * i / steps;
                Vector3 axis = new Vector3(Mathf.Sin(t), Mathf.Cos(t), 0);
                mesh.AddVert(outer * axis, color, Vector2.zero);
                mesh.AddVert(inner * axis, color, Vector2.zero);
                if (i == 0) continue;
                int end = i * 2;
                mesh.AddTriangle(end - 2, end, end - 1);
                if (inner > 0) mesh.AddTriangle(end - 1, end, end + 1);
            }
        }
    }
}

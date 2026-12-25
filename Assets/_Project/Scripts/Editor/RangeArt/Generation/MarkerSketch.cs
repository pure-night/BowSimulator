using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>
    /// XY 평면에 표시를 그립니다. 나중에 그린 도형이 위에 보입니다.
    /// uv.x는 진행 고리의 순서(0~1), uv.y는 불투명도입니다. 보는 쪽은 -Z입니다.
    /// </summary>
    public sealed class MarkerSketch
    {
        public static readonly Color Ink = Color.white;
        public static readonly Color Outline = new Color(0.03f, 0.04f, 0.05f, 0.85f);

        public ArtMesh Mesh { get; } = new ArtMesh();

        /// <summary>위쪽에서 시계 방향으로 도는 고리입니다. 한 바퀴가 1입니다.</summary>
        public void AddArc(Vector2 center, float inner, float outer, float startTurn, float endTurn, Color color, bool isProgress = false)
        {
            int segments = Mathf.Max(4, Mathf.CeilToInt((endTurn - startTurn) * 48f));
            int first = Mesh.Vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float turn = Mathf.Lerp(startTurn, endTurn, i / (float)segments);
                float angle = turn * ArtMath.Tau;
                Vector2 direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                float order = isProgress ? i / (float)segments : 0f;
                AddPoint(center + direction * inner, order, 1f, color);
                AddPoint(center + direction * outer, order, 1f, color);
            }

            for (int i = 0; i < segments; i++)
            {
                int a = first + i * 2;
                Mesh.AddTriangle(a, a + 1, a + 3);
                Mesh.AddTriangle(a, a + 3, a + 2);
            }
        }

        public void AddRing(Vector2 center, float inner, float outer, float outline)
        {
            AddArc(center, inner - outline, outer + outline, 0f, 1f, Outline);
            AddArc(center, inner, outer, 0f, 1f, Ink);
        }

        /// <summary>한쪽 끝에서 다른 끝까지 굵기가 다를 수 있는 둥근 획입니다.</summary>
        public void AddStroke(Vector2 from, Vector2 to, float startRadius, float endRadius, Color color)
        {
            const int cap = 6;
            Vector2 along = (to - from).normalized;
            Vector2 across = new Vector2(-along.y, along.x);
            Vector2[] points = new Vector2[(cap + 1) * 2];
            for (int i = 0; i <= cap; i++)
            {
                float angle = Mathf.PI * i / cap;
                points[i] = from + (across * Mathf.Cos(angle) - along * Mathf.Sin(angle)) * startRadius;
                points[cap + 1 + i] = to + (-across * Mathf.Cos(angle) + along * Mathf.Sin(angle)) * endRadius;
            }

            AddPolygon(points, color);
        }

        public void AddEllipse(Vector2 center, Vector2 radii, float degrees, Color color)
        {
            const int sides = 20;
            float tilt = degrees * Mathf.Deg2Rad;
            Vector2 right = new Vector2(Mathf.Cos(tilt), Mathf.Sin(tilt));
            Vector2 up = new Vector2(-right.y, right.x);
            Vector2[] points = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = ArtMath.Tau * i / sides;
                points[i] = center + right * (Mathf.Cos(angle) * radii.x) + up * (Mathf.Sin(angle) * radii.y);
            }

            AddPolygon(points, color);
        }

        public void AddRoundedBox(Vector2 center, Vector2 half, float corner, Color color)
        {
            const int steps = 4;
            Vector2[] points = new Vector2[(steps + 1) * 4];
            for (int quarter = 0; quarter < 4; quarter++)
            {
                float signX = quarter == 0 || quarter == 3 ? 1f : -1f;
                float signY = quarter < 2 ? 1f : -1f;
                Vector2 pivot = center + new Vector2(signX * (half.x - corner), signY * (half.y - corner));
                for (int i = 0; i <= steps; i++)
                {
                    float angle = (quarter + i / (float)steps) * Mathf.PI * 0.5f;
                    points[quarter * (steps + 1) + i] = pivot + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * corner;
                }
            }

            AddPolygon(points, color);
        }

        /// <summary>가운데가 밝고 가장자리로 사라지는 빛입니다.</summary>
        public void AddGlow(float radius)
        {
            const int sides = 24;
            int center = AddPoint(Vector2.zero, 0f, 1f, Ink);
            for (int i = 0; i < sides; i++)
            {
                float angle = ArtMath.Tau * i / sides;
                float reach = i % 6 == 0 ? 1f : 0.55f;
                AddPoint(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * reach), 0f, 0f, Ink);
            }

            for (int i = 0; i < sides; i++)
            {
                Mesh.AddTriangle(center, center + 1 + i, center + 1 + (i + 1) % sides);
            }
        }

        private void AddPolygon(Vector2[] points, Color color)
        {
            int first = Mesh.Vertices.Count;
            for (int i = 0; i < points.Length; i++)
            {
                AddPoint(points[i], 0f, 1f, color);
            }

            for (int i = 1; i < points.Length - 1; i++)
            {
                Mesh.AddTriangle(first, first + i, first + i + 1);
            }
        }

        private int AddPoint(Vector2 point, float order, float alpha, Color color)
        {
            Mesh.Colors.Add(color);
            return Mesh.AddVertex(new Vector3(point.x, point.y, 0f), Vector3.back, new Vector2(order, alpha));
        }
    }
}

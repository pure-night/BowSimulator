using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>안내 표시의 모양입니다. 단위는 m이고 모두 실루엣이 다릅니다.</summary>
    public static class MarkerModel
    {
        public static ArtMesh BuildRing(float radius)
        {
            MarkerSketch sketch = new MarkerSketch();
            sketch.AddRing(Vector2.zero, radius * 0.88f, radius, radius * 0.03f);
            return sketch.Mesh;
        }

        /// <summary>자리 표시 고리 안쪽에 시계 방향으로 채워지는 굵은 고리입니다.</summary>
        public static ArtMesh BuildProgress(float radius)
        {
            MarkerSketch sketch = new MarkerSketch();
            sketch.AddArc(Vector2.zero, radius * 0.60f, radius * 0.84f, 0f, 1f, MarkerSketch.Ink, true);
            return sketch.Mesh;
        }

        public static ArtMesh BuildCross(float halfSize)
        {
            MarkerSketch sketch = new MarkerSketch();
            Vector2 a = new Vector2(halfSize, halfSize);
            Vector2 b = new Vector2(halfSize, -halfSize);
            float width = halfSize * 0.20f;
            float outline = halfSize * 0.07f;
            sketch.AddStroke(-a, a, width + outline, width + outline, MarkerSketch.Outline);
            sketch.AddStroke(-b, b, width + outline, width + outline, MarkerSketch.Outline);
            sketch.AddStroke(-a, a, width, width, MarkerSketch.Ink);
            sketch.AddStroke(-b, b, width, width, MarkerSketch.Ink);
            return sketch.Mesh;
        }

        /// <summary>동그라미에 빗금을 그은 금지 표시입니다.</summary>
        public static ArtMesh BuildProhibition(float radius)
        {
            MarkerSketch sketch = new MarkerSketch();
            AddProhibition(sketch, radius);
            return sketch.Mesh;
        }

        public static ArtMesh BuildLock(float height)
        {
            MarkerSketch sketch = new MarkerSketch();
            float u = height * 0.1f;
            Vector2 arch = new Vector2(0f, 1.6f * u);
            Vector2 body = new Vector2(0f, -1.8f * u);
            sketch.AddArc(arch, 1.7f * u, 3.4f * u, -0.25f, 0.25f, MarkerSketch.Outline);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 2.55f * u;
                sketch.AddStroke(new Vector2(x, 0f), new Vector2(x, 1.6f * u), 0.85f * u, 0.85f * u, MarkerSketch.Outline);
            }

            sketch.AddRoundedBox(body, new Vector2(4f * u, 3.2f * u), 0.9f * u, MarkerSketch.Outline);
            sketch.AddArc(arch, 2f * u, 3.1f * u, -0.25f, 0.25f, MarkerSketch.Ink);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 2.55f * u;
                sketch.AddStroke(new Vector2(x, 0f), new Vector2(x, 1.6f * u), 0.55f * u, 0.55f * u, MarkerSketch.Ink);
            }

            sketch.AddRoundedBox(body, new Vector2(3.7f * u, 2.9f * u), 0.7f * u, MarkerSketch.Ink);
            sketch.AddEllipse(body + new Vector2(0f, 0.6f * u), new Vector2(0.85f * u, 0.85f * u), 0f, MarkerSketch.Outline);
            sketch.AddStroke(
                body + new Vector2(0f, 0.4f * u), body + new Vector2(0f, -1.2f * u), 0.35f * u, 0.5f * u, MarkerSketch.Outline);
            return sketch.Mesh;
        }

        public static ArtMesh BuildFootprintsDenied(float radius)
        {
            MarkerSketch sketch = new MarkerSketch();
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.28f * radius;
                float y = side * 0.12f * radius;
                for (int layer = 0; layer < 2; layer++)
                {
                    float grow = layer == 0 ? 0.045f * radius : 0f;
                    Color color = layer == 0 ? MarkerSketch.Outline : MarkerSketch.Ink;
                    sketch.AddEllipse(
                        new Vector2(x, y + 0.16f * radius),
                        new Vector2(0.17f * radius + grow, 0.27f * radius + grow), side * -6f, color);
                    sketch.AddEllipse(
                        new Vector2(x - side * 0.02f * radius, y - 0.29f * radius),
                        new Vector2(0.125f * radius + grow, 0.13f * radius + grow), 0f, color);
                }
            }

            AddProhibition(sketch, radius);
            return sketch.Mesh;
        }

        /// <summary>쥐기 버튼을 떼고 있어 곧 떨어진다는 편 손 표시입니다.</summary>
        public static ArtMesh BuildOpenHand(float height)
        {
            MarkerSketch sketch = new MarkerSketch();
            float u = height * 0.1f;
            for (int layer = 0; layer < 2; layer++)
            {
                float grow = layer == 0 ? 0.35f * u : 0f;
                Color color = layer == 0 ? MarkerSketch.Outline : MarkerSketch.Ink;
                float[] tips = { 3.4f, 4.6f, 4.9f, 4.2f };
                for (int finger = 0; finger < 4; finger++)
                {
                    float x = (finger - 1.5f) * 1.5f * u;
                    sketch.AddStroke(
                        new Vector2(x * 0.9f, -1f * u), new Vector2(x * 1.25f, (tips[finger] - 0.6f) * u),
                        0.62f * u + grow, 0.52f * u + grow, color);
                }

                sketch.AddStroke(
                    new Vector2(1.6f * u, -2.9f * u), new Vector2(4.4f * u, -0.2f * u), 0.9f * u + grow, 0.58f * u + grow, color);
                sketch.AddRoundedBox(
                    new Vector2(-0.1f * u, -2.4f * u), new Vector2(2.75f * u + grow, 2.4f * u + grow), 1.2f * u + grow, color);
            }

            return sketch.Mesh;
        }

        /// <summary>세 방향으로 교차한 빛입니다. 돌려 세우지 않아도 어디서나 보입니다.</summary>
        public static ArtMesh BuildFlash(float radius)
        {
            MarkerSketch sketch = new MarkerSketch();
            for (int i = 0; i < 3; i++)
            {
                int marker = sketch.Mesh.Vertices.Count;
                sketch.AddGlow(radius);
                Vector3 axis = i == 1 ? Vector3.right : Vector3.up;
                sketch.Mesh.Transform(marker, Vector3.zero, ArtMath.Rotate(axis, i == 0 ? 0f : 90f));
            }

            return sketch.Mesh;
        }

        private static void AddProhibition(MarkerSketch sketch, float radius)
        {
            float outline = radius * 0.06f;
            float inner = radius * 0.76f;
            float outer = radius * 0.94f;
            Vector2 end = new Vector2(0.6f, -0.6f) * radius;
            sketch.AddArc(Vector2.zero, inner - outline, outer + outline, 0f, 1f, MarkerSketch.Outline);
            sketch.AddStroke(-end, end, 0.09f * radius + outline, 0.09f * radius + outline, MarkerSketch.Outline);
            sketch.AddArc(Vector2.zero, inner, outer, 0f, 1f, MarkerSketch.Ink);
            sketch.AddStroke(-end, end, 0.09f * radius, 0.09f * radius, MarkerSketch.Ink);
        }
    }
}

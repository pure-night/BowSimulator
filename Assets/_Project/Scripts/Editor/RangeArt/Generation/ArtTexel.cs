using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>표면 한 점의 색(화면 색 기준), 높이, 금속성, 매끄러움입니다.</summary>
    public readonly struct ArtTexel
    {
        public ArtTexel(Color color, float height, float smoothness, float metallic = 0f)
        {
            Color = color;
            Height = height;
            Smoothness = smoothness;
            Metallic = metallic;
        }

        public Color Color { get; }

        public float Height { get; }

        public float Smoothness { get; }

        public float Metallic { get; }
    }
}

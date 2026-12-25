using System;
using System.Threading.Tasks;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>기본색, 노멀, 금속성·매끄러움 세 장의 픽셀입니다.</summary>
    public sealed class ArtTextureSet
    {
        private ArtTextureSet(int size)
        {
            Size = size;
            Base = new Color32[size * size];
            Normal = new Color32[size * size];
            Surface = new Color32[size * size];
        }

        public int Size { get; }

        public Color32[] Base { get; }

        public Color32[] Normal { get; }

        /// <summary>R은 금속성, A는 매끄러움입니다.</summary>
        public Color32[] Surface { get; }

        /// <summary>한 장 전체가 반복되는 텍스처입니다.</summary>
        public static ArtTextureSet Paint(int size, float relief, Func<float, float, ArtTexel> texelAt)
        {
            ArtTextureSet set = new ArtTextureSet(size);
            set.PaintTile(0, 0, size, relief, texelAt);
            return set;
        }

        /// <summary>칸마다 다른 표면을 그린 공용 텍스처입니다.</summary>
        public static ArtTextureSet PaintAtlas(int size)
        {
            ArtTextureSet set = new ArtTextureSet(size);
            int tileSize = size / ArtAtlas.TilesPerSide;
            for (int i = 0; i < ArtAtlas.TilesPerSide * ArtAtlas.TilesPerSide; i++)
            {
                ArtTile tile = (ArtTile)i;
                set.PaintTile(
                    i % ArtAtlas.TilesPerSide * tileSize, i / ArtAtlas.TilesPerSide * tileSize, tileSize,
                    SurfacePainter.GetRelief(tile), (u, v) => SurfacePainter.Paint(tile, u, v));
            }

            return set;
        }

        private void PaintTile(int left, int bottom, int tileSize, float relief, Func<float, float, ArtTexel> texelAt)
        {
            float[] heights = new float[tileSize * tileSize];
            Parallel.For(0, tileSize, y =>
            {
                for (int x = 0; x < tileSize; x++)
                {
                    ArtTexel texel = texelAt((x + 0.5f) / tileSize, (y + 0.5f) / tileSize);
                    int index = (bottom + y) * Size + left + x;
                    heights[y * tileSize + x] = texel.Height;
                    Base[index] = ToPixel(texel.Color.r, texel.Color.g, texel.Color.b, 1f);
                    Surface[index] = ToPixel(texel.Metallic, texel.Metallic, texel.Metallic, texel.Smoothness);
                }
            });
            Parallel.For(0, tileSize, y =>
            {
                for (int x = 0; x < tileSize; x++)
                {
                    float dx = GetHeight(heights, tileSize, x + 1, y) - GetHeight(heights, tileSize, x - 1, y);
                    float dy = GetHeight(heights, tileSize, x, y + 1) - GetHeight(heights, tileSize, x, y - 1);
                    Vector3 normal = new Vector3(-dx * relief, -dy * relief, 1f).normalized;
                    Normal[(bottom + y) * Size + left + x] =
                        ToPixel(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f, 1f);
                }
            });
        }

        private static float GetHeight(float[] heights, int size, int x, int y)
        {
            return heights[(y + size) % size * size + (x + size) % size];
        }

        private static Color32 ToPixel(float r, float g, float b, float a)
        {
            return new Color32(ToByte(r), ToByte(g), ToByte(b), ToByte(a));
        }

        private static byte ToByte(float value)
        {
            return (byte)(Mathf.Clamp01(value) * 255f + 0.5f);
        }
    }
}

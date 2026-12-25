using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>공용 텍스처의 칸 배치입니다.</summary>
    public static class ArtAtlas
    {
        public const int TilesPerSide = 4;

        // 작은 밉맵에서 옆 칸의 색이 번지지 않게 칸 가장자리를 비웁니다.
        private const float Inset = 0.03f;

        /// <summary>칸 안의 좌표(0~1)를 텍스처 좌표로 바꿉니다.</summary>
        public static Vector2 Map(ArtTile tile, float u, float v)
        {
            float left = 0f;
            float width = 1f;
            int index = (int)tile;
            if (tile == ArtTile.Cord)
            {
                width = 0.5f;
            }
            else if (tile == ArtTile.Panel)
            {
                index = (int)ArtTile.Cord;
                left = 0.5f;
                width = 0.5f;
            }

            float x = left + Mathf.Lerp(Inset, width - Inset, Mathf.Clamp01(u));
            float y = Mathf.Lerp(Inset, 1f - Inset, Mathf.Clamp01(v));
            return new Vector2(
                (index % TilesPerSide + x) / TilesPerSide,
                (index / TilesPerSide + y) / TilesPerSide);
        }

        public static bool IsWood(ArtTile tile)
        {
            return tile == ArtTile.WoodLight || tile == ArtTile.WoodDark || tile == ArtTile.WoodWeathered;
        }
    }
}

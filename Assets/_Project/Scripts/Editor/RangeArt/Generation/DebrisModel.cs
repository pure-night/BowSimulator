using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>착탄 파편 한 조각씩의 메시입니다. 크기는 m 그대로입니다.</summary>
    public static class DebrisModel
    {
        public static ArtMesh BuildFiber()
        {
            ArtMesh mesh = new ArtMesh();
            Vector3[] path = { new Vector3(0f, 0f, -0.016f), new Vector3(0f, 0.003f, 0f), new Vector3(0.002f, 0f, 0.016f) };
            mesh.AddTube(path, _ => 0.0012f, 4, ArtTile.Straw);
            return mesh;
        }

        public static ArtMesh BuildWoodChip()
        {
            ArtMesh mesh = new ArtMesh();
            Vector2[] profile = { new Vector2(-0.013f, 0f), new Vector2(0.004f, 0.0022f), new Vector2(0.014f, -0.0005f) };
            mesh.AddPrism(profile, -0.004f, 0.004f, (p, _) => ArtAtlas.Map(ArtTile.WoodWeathered, p.x * 20f + 0.5f, p.z * 10f + 0.5f));
            return mesh;
        }

        /// <summary>젖은 흙처럼 어두운 덩어리입니다.</summary>
        public static ArtMesh BuildSoilClod()
        {
            return BuildLump(0.008f, ArtTile.Bark, 61);
        }

        public static ArtMesh BuildStoneGrit()
        {
            return BuildLump(0.0045f, ArtTile.Stone, 62);
        }

        public static ArtMesh BuildSpark()
        {
            ArtMesh mesh = new ArtMesh();
            mesh.AddTube(new[] { new Vector3(0f, 0f, -0.012f), new Vector3(0f, 0f, 0.012f) }, _ => 0.0010f, 3, ArtTile.Feather);
            return mesh;
        }

        private static ArtMesh BuildLump(float radius, ArtTile tile, int seed)
        {
            ArtMesh mesh = new ArtMesh();
            mesh.AddFacetedBlob(
                Vector3.zero, radius, 5, 3, tile,
                direction => 0.75f + 0.5f * ArtNoise.Hash(
                    Mathf.RoundToInt(direction.x * 50f), Mathf.RoundToInt(direction.y * 50f + direction.z * 900f), seed));
            return mesh;
        }
    }
}

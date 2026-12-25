using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>화살 메시입니다. 원점은 오늬, +Z가 촉입니다.</summary>
    public static class ArrowModel
    {
        private const float PointStart = 0.865f;
        private const float VaneStart = 0.024f;
        private const float VaneEnd = 0.112f;

        public static ArtMesh Build()
        {
            ArtMesh mesh = new ArtMesh();
            mesh.AddLoft(new[] { ZRing(0.008f, 0.0037f), ZRing(PointStart, ArrowVisual.ShaftRadiusMeters) }, ArtTile.WoodLight);
            mesh.AddLoft(new[] { ZRing(0.017f, 0.0041f), ZRing(0.024f, 0.0041f) }, ArtTile.FeatherAccent);
            mesh.AddLoft(new[] { ZRing(0.112f, 0.0041f), ZRing(0.120f, 0.0041f) }, ArtTile.FeatherAccent);
            AddNock(mesh);
            mesh.AddLoft(
                new[]
                {
                    ZRing(PointStart, ArrowVisual.ShaftRadiusMeters), ZRing(PointStart, 0.0047f),
                    ZRing(0.878f, 0.0047f), ZRing(0.888f, 0.0036f), ZRing(ArrowVisual.LengthMeters, 0f)
                },
                ArtTile.Metal);
            for (int i = 0; i < 3; i++)
            {
                AddVane(mesh, 90f + i * 120f, i == 0 ? ArtTile.FeatherAccent : ArtTile.Feather);
            }

            return mesh;
        }

        /// <summary>벽에 막혔을 때 화살대에 겹쳐 보이는 주황 줄무늬입니다.</summary>
        public static ArtMesh BuildBlockedStripes()
        {
            ArtMesh mesh = new ArtMesh();
            const int count = 9;
            for (int i = 0; i < count; i++)
            {
                float start = Mathf.Lerp(0.16f, 0.80f, i / (float)(count - 1));
                List<Vector3[]> rings = new List<Vector3[]> { SlantedRing(start), SlantedRing(start + 0.032f) };
                mesh.AddLoft(rings, ArtTile.Feather);
            }

            for (int i = 0; i < mesh.Uvs.Count; i++)
            {
                mesh.Uvs[i] = new Vector2(0f, 1f);
            }

            return mesh;
        }

        private static Vector3[] ZRing(float z, float radius)
        {
            return ArtMesh.Ring(new Vector3(0f, 0f, z), LongbowShape.RotateAroundX(Mathf.PI * 0.5f), 10, radius, radius, 2f);
        }

        // 앞뒤로 비스듬한 고리라 멀리서도 줄무늬로 보입니다.
        private static Vector3[] SlantedRing(float z)
        {
            Vector3[] ring = ZRing(z, 0.0052f);
            for (int i = 0; i < ring.Length; i++)
            {
                ring[i].z += (ring[i].y + ring[i].x) * 2.4f;
            }

            return ring;
        }

        // 시위(세로)가 지나가도록 좌우 두 갈래로 갈라진 오늬입니다.
        private static void AddNock(ArtMesh mesh)
        {
            mesh.AddLoft(new[] { ZRing(0.0035f, 0f), ZRing(0.0035f, 0.0036f), ZRing(0.017f, 0.0041f) }, ArtTile.Feather);
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.AddBox(
                    new Vector3(side * 0.0030f, 0f, 0f), new Vector3(0.0014f, 0.0060f, 0.0100f),
                    Quaternion.identity, ArtTile.Feather, 0.0004f);
            }
        }

        private static void AddVane(ArtMesh mesh, float degrees, ArtTile tile)
        {
            int marker = mesh.Vertices.Count;
            const float half = 0.0005f;
            Vector2[] outline =
            {
                new Vector2(VaneStart, 0.0036f), new Vector2(VaneStart + 0.004f, 0.0150f),
                new Vector2(VaneStart + 0.022f, 0.0165f), new Vector2(VaneStart + 0.050f, 0.0135f),
                new Vector2(VaneEnd - 0.010f, 0.0070f), new Vector2(VaneEnd, 0.0036f)
            };
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3[] points = new Vector3[outline.Length];
                Vector2[] uvs = new Vector2[outline.Length];
                for (int i = 0; i < outline.Length; i++)
                {
                    points[i] = new Vector3(side * half, outline[i].y, outline[i].x);
                    uvs[i] = ArtAtlas.Map(
                        tile, (outline[i].y - 0.0036f) / 0.013f, (outline[i].x - VaneStart) / (VaneEnd - VaneStart));
                }

                mesh.AddFace(points, uvs, Vector3.right * side);
            }

            mesh.Transform(marker, Vector3.zero, ArtMath.Rotate(Vector3.forward, degrees - 90f));
        }
    }
}

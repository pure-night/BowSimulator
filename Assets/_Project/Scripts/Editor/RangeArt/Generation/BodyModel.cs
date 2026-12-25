using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>
    /// 눈높이 1.6m 기준의 몸통, 다리, 벨트입니다. 원점은 몸통 축 아래의 바닥, +Z가 앞입니다.
    /// 팔과 머리는 없습니다.
    /// </summary>
    public static class BodyModel
    {
        private const int Sides = 28;

        // 높이마다의 반폭, 앞쪽 깊이, 뒤쪽 깊이입니다. 버클(머리 아래 35cm, 앞 10cm)이 가슴 바로 앞에 옵니다.
        private static readonly float[] Heights = { 0.80f, 0.86f, 0.93f, 1.03f, 1.12f, 1.25f, 1.33f, 1.38f, 1.42f };
        private static readonly float[] HalfWidths = { 0.150f, 0.172f, 0.165f, 0.150f, 0.160f, 0.185f, 0.180f, 0.115f, 0.062f };
        private static readonly float[] Fronts = { 0.100f, 0.112f, 0.112f, 0.112f, 0.122f, 0.138f, 0.112f, 0.075f, 0.055f };
        private static readonly float[] Backs = { 0.100f, 0.118f, 0.108f, 0.095f, 0.100f, 0.108f, 0.100f, 0.075f, 0.055f };

        public static ArtMesh BuildHologram()
        {
            ArtMesh mesh = new ArtMesh();
            List<Vector3[]> torso = new List<Vector3[]>();
            const int rows = 26;
            for (int i = 0; i <= rows; i++)
            {
                torso.Add(TorsoRing(Mathf.Lerp(Heights[0], Heights[Heights.Length - 1], i / (float)rows), 0f));
            }

            mesh.AddLoft(torso, ArtTile.Feather);
            mesh.AddCap(torso[rows], ArtTile.Feather, Vector3.up);
            mesh.AddCap(torso[0], ArtTile.Feather, Vector3.down);
            for (int side = -1; side <= 1; side += 2)
            {
                AddLeg(mesh, side);
            }

            return mesh;
        }

        /// <summary>벨트와 허리 자리의 고리입니다. 완전 불투명합니다.</summary>
        public static ArtMesh BuildBelt()
        {
            ArtMesh mesh = new ArtMesh();
            float center = HologramBodyVisual.ModelEyeHeight * HologramBodyVisual.BeltHeightRatio;
            float low = center - 0.021f;
            float high = center + 0.021f;
            mesh.AddLoft(
                new[]
                {
                    TorsoRing(low, 0f), TorsoRing(low, 0.006f), TorsoRing(low + 0.004f, 0.009f),
                    TorsoRing(high - 0.004f, 0.009f), TorsoRing(high, 0.006f), TorsoRing(high, 0f)
                },
                ArtTile.LeatherDark);
            float front = GetSurface(0f, center, true) + 0.012f;
            AddBuckleFrame(mesh, new Vector3(0f, center, front), 0.062f, 0.050f, Quaternion.identity);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (ArtMath.Sample(Heights, HalfWidths, center) + 0.010f);
                mesh.AddBox(
                    new Vector3(x, center - 0.004f, 0f), new Vector3(0.014f, 0.066f, 0.052f),
                    Quaternion.identity, ArtTile.LeatherAccent, 0.004f, side + 5);
                Vector3[] ring = new Vector3[14];
                for (int i = 0; i < ring.Length; i++)
                {
                    float angle = ArtMath.Tau * i / ring.Length;
                    ring[i] = new Vector3(
                        x + side * 0.012f, center - 0.036f + Mathf.Cos(angle) * 0.020f, Mathf.Sin(angle) * 0.020f);
                }

                mesh.AddTube(ring, _ => 0.0032f, 8, ArtTile.Metal, true);
            }

            return mesh;
        }

        /// <summary>네모난 금속 버클입니다. 바깥 크기를 그대로 받습니다.</summary>
        public static void AddBuckleFrame(ArtMesh mesh, Vector3 center, float width, float height, Quaternion rotation)
        {
            int marker = mesh.Vertices.Count;
            const float bar = 0.009f;
            const float depth = 0.007f;
            float x = width * 0.5f - bar * 0.5f;
            float y = height * 0.5f - bar * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.AddBox(new Vector3(0f, side * y, 0f), new Vector3(width, bar, depth), Quaternion.identity, ArtTile.Metal, 0.002f, side + 1);
                mesh.AddBox(new Vector3(side * x, 0f, 0f), new Vector3(bar, height, depth), Quaternion.identity, ArtTile.Metal, 0.002f, side + 4);
            }

            mesh.AddBox(new Vector3(0f, 0f, 0.003f), new Vector3(width * 0.94f, 0.006f, 0.005f), Quaternion.identity, ArtTile.Metal, 0.0015f, 7);
            mesh.Transform(marker, center, rotation);
        }

        /// <summary>높이 y, 좌우 x에서 몸통 겉면의 Z입니다.</summary>
        public static float GetSurface(float x, float y, bool isFront)
        {
            float half = ArtMath.Sample(Heights, HalfWidths, y);
            float depth = ArtMath.Sample(Heights, isFront ? Fronts : Backs, y);
            float ratio = Mathf.Clamp01(Mathf.Abs(x) / half);
            float z = depth * Mathf.Pow(1f - Mathf.Pow(ratio, 2.4f), 1f / 2.4f);
            return isFront ? z : -z;
        }

        public static float GetHalfWidth(float y)
        {
            return ArtMath.Sample(Heights, HalfWidths, y);
        }

        private static Vector3[] TorsoRing(float y, float grow)
        {
            float half = GetHalfWidth(y) + grow;
            float front = ArtMath.Sample(Heights, Fronts, y) + grow;
            float back = ArtMath.Sample(Heights, Backs, y) + grow;
            Vector3[] ring = new Vector3[Sides];
            for (int i = 0; i < Sides; i++)
            {
                Vector2 point = ArtMath.Superellipse(ArtMath.Tau * i / Sides, 1f, 1f, 2.4f);
                ring[i] = new Vector3(point.x * half, y, point.y * (point.y > 0f ? front : back));
            }

            return ring;
        }

        private static void AddLeg(ArtMesh mesh, int side)
        {
            float[] heights = { 0.075f, 0.14f, 0.32f, 0.45f, 0.52f, 0.70f, 0.86f };
            float[] radii = { 0.044f, 0.045f, 0.058f, 0.053f, 0.058f, 0.075f, 0.084f };
            List<Vector3[]> leg = new List<Vector3[]>();
            const int rows = 14;
            for (int i = 0; i <= rows; i++)
            {
                float y = Mathf.Lerp(heights[0], heights[heights.Length - 1], i / (float)rows);
                float radius = ArtMath.Sample(heights, radii, y);
                float x = side * Mathf.Lerp(0.095f, 0.086f, y);
                float z = y < 0.45f ? -0.012f * Mathf.Sin(y / 0.45f * Mathf.PI) : 0f;
                leg.Add(ArtMesh.Ring(new Vector3(x, y, z), Quaternion.identity, 16, radius, radius * 1.08f, 2f));
            }

            mesh.AddLoft(leg, ArtTile.Feather);
            List<Vector3[]> boot = new List<Vector3[]>();
            float[] offsets = { -0.075f, -0.066f, -0.02f, 0.05f, 0.12f, 0.165f, 0.182f };
            float[] halfWidths = { 0f, 0.030f, 0.041f, 0.047f, 0.050f, 0.038f, 0f };
            float[] tops = { 0.05f, 0.080f, 0.098f, 0.085f, 0.062f, 0.050f, 0.03f };
            Quaternion facing = LongbowShape.RotateAroundX(Mathf.PI * 0.5f);
            for (int i = 0; i < offsets.Length; i++)
            {
                bool isEnd = i == 0 || i == offsets.Length - 1;
                boot.Add(ArtMesh.Ring(
                    new Vector3(side * 0.097f, tops[i] * 0.5f, offsets[i]), facing, 14,
                    halfWidths[i], isEnd ? 0f : tops[i] * 0.5f, 3f));
            }

            mesh.AddLoft(boot, ArtTile.Feather);
        }
    }
}

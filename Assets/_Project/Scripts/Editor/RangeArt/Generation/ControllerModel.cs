using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>
    /// Rift S 컨트롤러를 닮은 단순 모양입니다. 원점은 손잡이 중심, +Y가 엄지 쪽, +Z가 앞입니다.
    /// 왼손용으로 만들고 오른손은 좌우를 뒤집습니다.
    /// </summary>
    public static class ControllerModel
    {
        private const float PlateHeight = 0.046f;

        // 손목이 편한 각도로 앞쪽이 들린 윗면입니다.
        private static readonly Quaternion PlateTilt = ArtMath.Rotate(Vector3.right, -12f);

        public static ArtMesh Build(bool isLeft)
        {
            ArtMesh mesh = new ArtMesh();
            AddHandle(mesh);
            AddPlate(mesh);
            AddTrackingRing(mesh);
            mesh.AddBlob(new Vector3(0f, 0.018f, 0.026f), new Vector3(0.010f, 0.014f, 0.012f), 10, 6, ArtTile.Feather);
            mesh.AddBox(
                new Vector3(0.017f, -0.012f, 0.004f), new Vector3(0.008f, 0.026f, 0.014f),
                Quaternion.identity, ArtTile.Feather, 0.003f);
            return isLeft ? mesh : mesh.MirrorX();
        }

        private static void AddHandle(ArtMesh mesh)
        {
            float[] heights = { -0.062f, -0.058f, -0.040f, -0.010f, 0.020f, 0.042f };
            float[] halfWidths = { 0f, 0.012f, 0.0155f, 0.0165f, 0.0170f, 0.0220f };
            float[] halfDepths = { 0f, 0.015f, 0.0190f, 0.0200f, 0.0205f, 0.0250f };
            List<Vector3[]> rings = new List<Vector3[]>();
            for (int i = 0; i < heights.Length; i++)
            {
                rings.Add(ArtMesh.Ring(
                    new Vector3(0f, heights[i], heights[i] * 0.12f), Quaternion.identity, 16,
                    halfWidths[i], halfDepths[i], 2.4f));
            }

            mesh.AddLoft(rings, ArtTile.Feather);
        }

        private static void AddPlate(ArtMesh mesh)
        {
            Vector3 center = new Vector3(0f, PlateHeight, 0.008f);
            Vector3[] low = ArtMesh.Ring(center - Vector3.up * 0.007f, PlateTilt, 22, 0.029f, 0.032f, 2.2f);
            Vector3[] high = ArtMesh.Ring(center + Vector3.up * 0.003f, PlateTilt, 22, 0.030f, 0.033f, 2.2f);
            mesh.AddLoft(new[] { low, high }, ArtTile.Feather);
            mesh.AddCap(high, ArtTile.Feather, PlateTilt * Vector3.up);
            mesh.AddCap(low, ArtTile.Feather, PlateTilt * Vector3.down);

            AddKnob(mesh, center, new Vector2(-0.010f, 0.009f), 0.0045f, 0.014f);
            AddKnob(mesh, center, new Vector2(-0.010f, 0.009f), 0.0085f, 0.017f);
            AddKnob(mesh, center, new Vector2(0.013f, 0.010f), 0.0050f, 0.006f);
            AddKnob(mesh, center, new Vector2(0.011f, -0.006f), 0.0050f, 0.006f);
        }

        private static void AddKnob(ArtMesh mesh, Vector3 plate, Vector2 offset, float radius, float height)
        {
            Vector3 up = PlateTilt * Vector3.up;
            Vector3 foot = plate + PlateTilt * new Vector3(offset.x, 0.002f, offset.y);
            float start = radius > 0.006f ? height - 0.004f : 0f;
            Vector3[] low = ArtMesh.Ring(foot + up * start, PlateTilt, 12, radius, radius, 2f);
            Vector3[] high = ArtMesh.Ring(foot + up * height, PlateTilt, 12, radius * 0.94f, radius * 0.94f, 2f);
            mesh.AddLoft(new[] { low, high }, ArtTile.Feather);
            mesh.AddCap(high, ArtTile.Feather, up);
        }

        private static void AddTrackingRing(ArtMesh mesh)
        {
            const int count = 28;
            Vector3 center = new Vector3(0f, PlateHeight + 0.012f, 0.026f);
            Quaternion tilt = ArtMath.Rotate(Vector3.right, -28f);
            List<Vector3[]> rings = new List<Vector3[]>();
            for (int i = 0; i <= count; i++)
            {
                float angle = ArtMath.Tau * (i % count) / count;
                Vector3 outward = tilt * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 up = tilt * Vector3.up;
                Vector3 middle = center + outward * 0.052f;
                rings.Add(new[]
                {
                    middle - outward * 0.0025f - up * 0.010f, middle + outward * 0.0035f - up * 0.008f,
                    middle + outward * 0.0020f + up * 0.010f, middle - outward * 0.0025f + up * 0.009f
                });
            }

            mesh.AddLoft(rings, ArtTile.Feather);
        }
    }
}

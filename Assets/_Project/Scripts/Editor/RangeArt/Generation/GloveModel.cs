using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>
    /// 왼손 장갑입니다. 오른손은 좌우로 뒤집어 씁니다. 여섯 모양의 정점 순서가 같아 섞어 바꿀 수 있습니다.
    /// 원점은 쥐는 막대의 중심, +Y가 엄지 쪽, +Z가 손끝 쪽, 손바닥은 +X를 봅니다.
    /// </summary>
    public static class GloveModel
    {
        private const int FingerSides = 10;
        private const int PalmSides = 18;

        /// <summary>왼손 기준 손바닥 기준점입니다.</summary>
        public static readonly Vector3 PalmPoint = new Vector3(-0.012f, -0.008f, -0.030f);

        /// <summary>왼손 기준으로 엄지와 검지가 화살을 집는 점입니다.</summary>
        public static readonly Vector3 ArrowPinchPoint = new Vector3(0.0165f, 0.024f, 0.046f);

        /// <summary>왼손 기준으로 시위와 오늬가 놓이는 점입니다.</summary>
        public static readonly Vector3 StringPoint = new Vector3(-0.0010f, 0.0135f, 0.0485f);

        private static readonly Vector3[] Knuckles =
        {
            new Vector3(-0.0290f, 0.0190f, 0.0180f), new Vector3(-0.0305f, -0.0010f, 0.0200f),
            new Vector3(-0.0295f, -0.0205f, 0.0165f), new Vector3(-0.0265f, -0.0385f, 0.0095f)
        };

        private static readonly float[,] SegmentLengths =
        {
            { 0.0410f, 0.0250f, 0.0190f }, { 0.0450f, 0.0280f, 0.0200f },
            { 0.0415f, 0.0265f, 0.0195f }, { 0.0325f, 0.0205f, 0.0170f }
        };

        private static readonly float[] FingerRadii = { 0.0092f, 0.0095f, 0.0091f, 0.0082f };

        public static ArtMesh Build(HandPose pose)
        {
            ArtMesh mesh = new ArtMesh();
            AddPalm(mesh);
            GloveFingerPose fingers = GloveFingerPose.Get(pose);
            for (int i = 0; i < 4; i++)
            {
                AddFinger(mesh, i, fingers);
            }

            AddThumb(mesh, fingers.ThumbPoints);
            return mesh;
        }

        /// <summary>손가락 관절의 위치입니다. 뿌리부터 끝까지 네 점입니다.</summary>
        public static Vector3[] GetFingerJoints(int finger, GloveFingerPose pose)
        {
            Vector3[] joints = new Vector3[4];
            joints[0] = Knuckles[finger];
            float yaw = 0f;
            float pitch = pose.Spread[finger];
            for (int i = 0; i < 3; i++)
            {
                yaw += pose.Curl[finger, i];
                Quaternion turn = ArtMath.Rotate(Vector3.up, yaw) * ArtMath.Rotate(Vector3.right, -pitch);
                joints[i + 1] = joints[i] + turn * new Vector3(0f, 0f, SegmentLengths[finger, i]);
            }

            return joints;
        }

        // 손목 끝이 짧은 손등과 손바닥입니다. 모양이 바뀌어도 그대로입니다.
        private static void AddPalm(ArtMesh mesh)
        {
            float[] keys = { -0.122f, -0.100f, -0.075f, -0.045f, -0.015f, 0.008f, 0.024f };
            float[] centersX = { -0.0260f, -0.0260f, -0.0270f, -0.0285f, -0.0300f, -0.0300f, -0.0295f };
            float[] centersY = { -0.0080f, -0.0080f, -0.0085f, -0.0095f, -0.0098f, -0.0098f, -0.0095f };
            float[] thickness = { 0.0215f, 0.0205f, 0.0190f, 0.0180f, 0.0150f, 0.0125f, 0.0070f };
            float[] heights = { 0.0290f, 0.0285f, 0.0330f, 0.0390f, 0.0400f, 0.0385f, 0.0340f };
            Quaternion facing = LongbowShape.RotateAroundX(Mathf.PI * 0.5f);
            List<Vector3[]> rings = new List<Vector3[]>();
            const int rows = 14;
            for (int i = 0; i <= rows; i++)
            {
                float z = Mathf.Lerp(-0.092f, 0.024f, i / (float)rows);
                rings.Add(ArtMesh.Ring(
                    new Vector3(ArtMath.Sample(keys, centersX, z), ArtMath.Sample(keys, centersY, z), z), facing,
                    PalmSides, ArtMath.Sample(keys, thickness, z), ArtMath.Sample(keys, heights, z), 2.6f));
            }

            mesh.AddLoft(rings, ArtTile.LeatherBrown);
            mesh.AddCap(rings[rows], ArtTile.LeatherBrown, Vector3.forward);

            Vector3 cuff = new Vector3(-0.0262f, -0.0082f, 0f);
            float[] cuffZ = { -0.112f, -0.112f, -0.106f, -0.092f, -0.086f, -0.086f };
            float[] cuffGrow = { -0.004f, 0.0012f, 0.0030f, 0.0030f, 0.0014f, -0.001f };
            List<Vector3[]> band = new List<Vector3[]>();
            for (int i = 0; i < cuffZ.Length; i++)
            {
                band.Add(ArtMesh.Ring(
                    cuff + new Vector3(0f, 0f, cuffZ[i]), facing, PalmSides, 0.0210f + cuffGrow[i], 0.0298f + cuffGrow[i], 2.4f));
            }

            mesh.AddLoft(band, ArtTile.LeatherAccent);
            mesh.AddCap(
                ArtMesh.Ring(cuff + new Vector3(0f, 0f, -0.1115f), facing, PalmSides, 0.0170f, 0.0258f, 2.4f),
                ArtTile.LeatherDark, Vector3.back);

            // 손등의 두꺼운 가죽 덧댐입니다.
            mesh.AddBlob(new Vector3(-0.0405f, -0.0090f, -0.020f), new Vector3(0.0070f, 0.0290f, 0.0330f), 14, 6, ArtTile.LeatherDark);
        }

        private static void AddFinger(ArtMesh mesh, int finger, GloveFingerPose pose)
        {
            Vector3[] joints = GetFingerJoints(finger, pose);
            float radius = FingerRadii[finger];
            Vector3 root = joints[0] - new Vector3(-0.001f, 0f, 0.016f);
            Vector3[] path = { root, joints[0], joints[1], joints[2], joints[3] };
            AddDigit(mesh, path, radius, finger == 0 || finger == 1 || finger == 2 ? ArtTile.LeatherAccent : ArtTile.LeatherBrown);
        }

        private static void AddThumb(ArtMesh mesh, Vector3[] points)
        {
            Vector3[] path =
            {
                new Vector3(-0.0230f, 0.0100f, -0.0600f), new Vector3(-0.0140f, 0.0200f, -0.0440f),
                points[0], points[1], points[2]
            };
            AddDigit(mesh, path, 0.0108f, ArtTile.LeatherBrown);
        }

        // 관절마다 둥글게 휘고 끝이 둥근 손가락입니다. 고리 수는 늘 같습니다.
        private static void AddDigit(ArtMesh mesh, Vector3[] path, float radius, ArtTile tipTile)
        {
            List<Vector3> centers = new List<Vector3>();
            List<Vector3> directions = new List<Vector3>();
            List<float> radii = new List<float>();
            for (int i = 0; i < path.Length - 1; i++)
            {
                Vector3 direction = (path[i + 1] - path[i]).normalized;
                float length = Vector3.Distance(path[i], path[i + 1]);
                float margin = Mathf.Min(length * 0.32f, radius * 0.75f);
                float scale = 1f - 0.055f * i;
                centers.Add(path[i] + direction * (i == 0 ? 0f : margin));
                directions.Add(direction);
                radii.Add(radius * scale);
                centers.Add(path[i + 1] - direction * margin);
                directions.Add(direction);
                radii.Add(radius * (scale - 0.03f));
                if (i < path.Length - 2)
                {
                    Vector3 next = (path[i + 2] - path[i + 1]).normalized;
                    Vector3 bisector = (direction + next).normalized;
                    Vector3 outside = (direction - next) * 0.5f;
                    centers.Add(path[i + 1] - outside * (margin * 0.45f));
                    directions.Add(bisector);
                    radii.Add(radius * (scale + 0.015f));
                }
            }

            Vector3 end = (path[path.Length - 1] - path[path.Length - 2]).normalized;
            float endRadius = radii[radii.Count - 1];
            for (int i = 1; i <= 3; i++)
            {
                float angle = Mathf.PI * 0.5f * i / 3f;
                centers.Add(centers[4 * 3 - 2] + end * (Mathf.Sin(angle) * endRadius));
                directions.Add(end);
                radii.Add(i == 3 ? 0f : Mathf.Cos(angle) * endRadius);
            }

            List<Vector3[]> rings = new List<Vector3[]>();
            for (int i = 0; i < centers.Count; i++)
            {
                Vector3 side = Vector3.Cross(Vector3.up, directions[i]);
                side = side.sqrMagnitude < 0.0001f ? Vector3.right : side.normalized;
                Vector3 upward = Vector3.Cross(directions[i], side);
                Vector3[] ring = new Vector3[FingerSides];
                for (int s = 0; s < FingerSides; s++)
                {
                    float angle = ArtMath.Tau * s / FingerSides;
                    ring[s] = centers[i] + (side * Mathf.Cos(angle) + upward * Mathf.Sin(angle)) * radii[i];
                }

                rings.Add(ring);
            }

            // 끝 두 마디는 색이 다른 덧댐 가죽입니다.
            const int split = 7;
            mesh.AddLoft(rings.GetRange(0, split + 1), ArtTile.LeatherBrown);
            mesh.AddLoft(rings.GetRange(split, rings.Count - split), tipTile);
        }
    }
}

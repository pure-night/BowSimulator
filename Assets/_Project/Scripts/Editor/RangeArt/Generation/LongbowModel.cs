using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>뼈대가 있는 장궁 메시입니다. 원점은 그립 중심, +Z가 전방입니다.</summary>
    public static class LongbowModel
    {
        public const int RootBone = 0;
        public const int UpperBone = 1;
        public const int LowerBone = UpperBone + LongbowShape.LimbBoneCount;
        public const int UpperStringBone = LowerBone + LongbowShape.LimbBoneCount;
        public const int LowerStringBone = UpperStringBone + 1;
        public const int BoneCount = LowerStringBone + 1;

        /// <summary>화살이 지나는 높이에서 손잡이의 반폭입니다. 화살 반지름과 받침점 옆 거리로 정했습니다.</summary>
        public const float PassHalfWidth = 0.0095f;

        private const int LimbSides = 12;
        private const int LimbRows = 25;
        private const float TipExtension = 0.022f;

        private static readonly float[] RiserKeys = { -0.11f, -0.058f, -0.045f, 0.012f, 0.026f, 0.034f, 0.047f, 0.062f, 0.11f };
        private static readonly float[] RiserHalfWidths = { 0.0165f, 0.0142f, 0.0132f, 0.0132f, 0.0125f, PassHalfWidth, PassHalfWidth, 0.0135f, 0.0165f };
        private static readonly float[] RiserHalfDepths = { 0.0125f, 0.0165f, 0.0172f, 0.0172f, 0.0165f, 0.0150f, 0.0150f, 0.0155f, 0.0125f };
        private static readonly float[] RiserCenters = { 0f, 0.002f, 0.002f, 0.002f, 0.003f, 0.0045f, 0.0045f, 0.003f, 0f };

        public static ArtMesh Build()
        {
            ArtMesh mesh = new ArtMesh();
            AddRiser(mesh);
            for (int side = 0; side < 2; side++)
            {
                AddLimb(mesh, side == 0);
                AddString(mesh, side == 0);
            }

            return mesh;
        }

        /// <summary>쉬는 상태에서 뼈의 위치와 방향입니다. 원점 기준입니다.</summary>
        public static void GetRestBone(int bone, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (bone == RootBone)
            {
                return;
            }

            if (bone >= UpperStringBone)
            {
                position = GetStringTip(bone == UpperStringBone);
                return;
            }

            bool isUpper = bone < LowerBone;
            int index = bone - (isUpper ? UpperBone : LowerBone);
            float arc = LongbowShape.LimbLength * index / LongbowShape.LimbBoneCount;
            position = GetLimbPoint(arc, isUpper);
            rotation = GetLimbRotation(arc, isUpper);
        }

        public static int GetParentBone(int bone)
        {
            bool isChained = bone > UpperBone && bone < LowerBone || bone > LowerBone && bone < UpperStringBone;
            return bone == RootBone ? -1 : isChained ? bone - 1 : RootBone;
        }

        public static Vector3 GetStringTip(bool isUpper)
        {
            return new Vector3(
                0f, isUpper ? LongbowShape.StringTipHeight : -LongbowShape.StringTipHeight, -LongbowShape.BraceHeight);
        }

        public static float GetRiserHalfWidth(float height)
        {
            return ArtMath.Sample(RiserKeys, RiserHalfWidths, height);
        }

        public static float GetRiserBelly(float height)
        {
            return ArtMath.Sample(RiserKeys, RiserCenters, height) - ArtMath.Sample(RiserKeys, RiserHalfDepths, height);
        }

        private static Vector3 GetLimbPoint(float arc, bool isUpper)
        {
            float inside = Mathf.Min(arc, LongbowShape.LimbLength);
            Vector3 point = LongbowShape.GetBracedPoint(inside);
            float angle = LongbowShape.GetBracedAngle(inside);
            point += new Vector3(0f, Mathf.Cos(angle), -Mathf.Sin(angle)) * (arc - inside);
            return isUpper ? point : new Vector3(point.x, -point.y, point.z);
        }

        private static Quaternion GetLimbRotation(float arc, bool isUpper)
        {
            float angle = LongbowShape.GetBracedAngle(Mathf.Min(arc, LongbowShape.LimbLength));
            return LongbowShape.RotateAroundX(isUpper ? -angle : angle);
        }

        private static void AddRiser(ArtMesh mesh)
        {
            int marker = mesh.Vertices.Count;
            List<Vector3[]> rings = new List<Vector3[]>();
            for (int i = 0; i <= 32; i++)
            {
                float y = Mathf.Lerp(-LongbowShape.LimbStartHeight, LongbowShape.LimbStartHeight, i / 32f);
                rings.Add(RiserRing(y, 0f));
            }

            mesh.AddLoft(rings, ArtTile.WoodDark);

            List<Vector3[]> leather = new List<Vector3[]>();
            for (int i = 0; i <= 14; i++)
            {
                float t = i / 14f;
                leather.Add(RiserRing(Mathf.Lerp(-0.056f, 0.024f, t), i == 0 || i == 14 ? 0f : 0.0014f));
            }

            mesh.AddLoft(leather, ArtTile.LeatherAccent);
            AddBinding(mesh, -0.060f, -0.054f, 0.0020f);
            AddBinding(mesh, 0.0215f, 0.0265f, 0.0018f);

            // 좌우 어느 쪽에나 화살을 얹을 수 있는 작은 받침입니다.
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.AddBox(
                    new Vector3(side * 0.0135f, 0.0342f, 0.002f), new Vector3(0.011f, 0.0032f, 0.012f),
                    Quaternion.identity, ArtTile.Feather, 0.0012f, side + 2);
            }

            mesh.AssignBone(marker, RootBone);
        }

        private static Vector3[] RiserRing(float y, float grow)
        {
            Vector3 center = new Vector3(0f, y, ArtMath.Sample(RiserKeys, RiserCenters, y));
            return ArtMesh.Ring(
                center, Quaternion.identity, 16, GetRiserHalfWidth(y) + grow,
                ArtMath.Sample(RiserKeys, RiserHalfDepths, y) + grow, 2.3f);
        }

        private static void AddBinding(ArtMesh mesh, float from, float to, float grow)
        {
            float middle = (from + to) * 0.5f;
            mesh.AddLoft(
                new[] { RiserRing(from, 0f), RiserRing(from, grow), RiserRing(middle, grow * 1.2f), RiserRing(to, grow), RiserRing(to, 0f) },
                ArtTile.Cord);
        }

        private static void AddLimb(ArtMesh mesh, bool isUpper)
        {
            int marker = mesh.Vertices.Count;
            List<Vector3[]> rings = new List<Vector3[]>();
            for (int i = 0; i <= LimbRows; i++)
            {
                rings.Add(LimbRing(LongbowShape.LimbLength * 0.955f * i / LimbRows, isUpper, 0f));
            }

            mesh.AddLoft(
                rings, column => column < LimbSides / 2 ? ArtTile.WoodLight : ArtTile.WoodDark, true, 1f, 0f, 1f, false);
            AddLimbBinding(mesh, isUpper, 0.004f, 0.022f, 0.0014f);
            AddLimbBinding(mesh, isUpper, LongbowShape.LimbLength * 0.945f, LongbowShape.LimbLength * 0.957f, 0.0010f);

            // 뿔로 만든 활 끝입니다. 시위 홈은 가늘게 파여 있습니다.
            float end = LongbowShape.LimbLength;
            float[] arcs = { 0.955f * end, 0.975f * end, end - 0.004f, end, end + 0.004f, end + 0.014f, end + TipExtension };
            float[] radii = { 0.0082f, 0.0080f, 0.0070f, 0.0048f, 0.0066f, 0.0046f, 0f };
            List<Vector3[]> horn = new List<Vector3[]>();
            for (int i = 0; i < arcs.Length; i++)
            {
                horn.Add(ArtMesh.Ring(
                    GetLimbPoint(arcs[i], isUpper), GetLimbRotation(arcs[i], isUpper), 10, radii[i], radii[i], 2f));
            }

            mesh.AddLoft(horn, ArtTile.LeatherDark);

            // 활 끝에 걸린 시위 고리입니다.
            Vector3 tip = GetStringTip(isUpper);
            Quaternion tilt = GetLimbRotation(end, isUpper);
            Vector3[] loop = new Vector3[10];
            for (int i = 0; i < loop.Length; i++)
            {
                float angle = ArtMath.Tau * i / loop.Length;
                loop[i] = tip + tilt * new Vector3(Mathf.Cos(angle) * 0.0056f, 0f, Mathf.Sin(angle) * 0.0056f);
            }

            mesh.AddTube(loop, _ => 0.0018f, 6, ArtTile.Cord, true);
            AssignLimbWeights(mesh, marker, isUpper);
        }

        private static Vector3[] LimbRing(float arc, bool isUpper, float grow)
        {
            float t = arc / LongbowShape.LimbLength;
            float halfWidth = Mathf.Lerp(0.0165f, 0.0078f, Mathf.Pow(t, 1.35f)) + grow;
            float halfDepth = Mathf.Lerp(0.0125f, 0.0068f, Mathf.Pow(t, 1.1f)) + grow;
            return ArtMesh.Ring(
                GetLimbPoint(arc, isUpper), GetLimbRotation(arc, isUpper), LimbSides, halfWidth, halfDepth, 2.3f);
        }

        private static void AddLimbBinding(ArtMesh mesh, bool isUpper, float from, float to, float grow)
        {
            mesh.AddLoft(
                new[]
                {
                    LimbRing(from, isUpper, 0f), LimbRing(from, isUpper, grow),
                    LimbRing(to, isUpper, grow), LimbRing(to, isUpper, 0f)
                },
                ArtTile.Cord);
        }

        private static void AssignLimbWeights(ArtMesh mesh, int marker, bool isUpper)
        {
            float radius = LongbowShape.LimbLength / LongbowShape.BracedBend;
            int firstBone = isUpper ? UpperBone : LowerBone;
            for (int i = marker; i < mesh.Vertices.Count; i++)
            {
                Vector3 vertex = mesh.Vertices[i];
                float height = Mathf.Abs(vertex.y) - LongbowShape.LimbStartHeight;
                float arc = Mathf.Atan2(height, vertex.z + radius) * radius;
                float joint = arc / LongbowShape.LimbLength * LongbowShape.LimbBoneCount - 0.5f;
                int lower = Mathf.FloorToInt(joint);
                float blend = joint - lower;
                mesh.Weights.Add(new BoneWeight
                {
                    boneIndex0 = GetLimbBone(firstBone, lower),
                    weight0 = 1f - blend,
                    boneIndex1 = GetLimbBone(firstBone, lower + 1),
                    weight1 = blend
                });
            }
        }

        private static int GetLimbBone(int firstBone, int index)
        {
            return index < 0 ? RootBone : firstBone + Mathf.Min(index, LongbowShape.LimbBoneCount - 1);
        }

        private static void AddString(ArtMesh mesh, bool isUpper)
        {
            int marker = mesh.Vertices.Count;
            float sign = isUpper ? 1f : -1f;
            float nock = LongbowShape.NockHeight;
            float z = -LongbowShape.BraceHeight;
            Vector3 tip = GetStringTip(isUpper);
            Vector3 servingEnd = new Vector3(0f, nock + sign * 0.065f, z);
            Vector3 center = new Vector3(0f, nock, z);
            mesh.AddTube(new[] { tip, servingEnd }, _ => 0.0016f, 6, ArtTile.Cord, false, false);
            mesh.AddTube(new[] { servingEnd, center }, _ => 0.0023f, 8, ArtTile.LeatherDark, false, false);

            // 오늬 자리를 위아래에서 잡아 주는 밝은 매듭입니다.
            Vector3 knot = new Vector3(0f, nock + sign * 0.0075f, z);
            mesh.AddBlob(knot, new Vector3(0.0036f, 0.0028f, 0.0036f), 8, 4, ArtTile.FeatherAccent);
            mesh.AssignBone(marker, isUpper ? UpperStringBone : LowerStringBone);
        }
    }
}

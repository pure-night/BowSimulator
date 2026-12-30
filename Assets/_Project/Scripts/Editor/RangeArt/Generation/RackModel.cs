using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>장비 거치대입니다. 원점은 바닥 중앙이고 활, 버튼, 화살통이 -Z(시작 위치) 쪽에 있습니다.</summary>
    public static class RackModel
    {
        public const string BowSocketName = "BowSocket";
        public const string QuiverSocketName = "QuiverSocket";

        /// <summary>버튼 순번은 RecallButton과 같습니다. 0이 활, 1이 화살통입니다.</summary>
        public static readonly string[] ButtonNames = { "BowButton", "QuiverButton" };

        public const string ButtonCapName = "Cap";
        public const string ButtonPressPointName = "PressPoint";

        public static readonly Vector3 BowSocketPosition = new Vector3(-0.30f, 0.95f, -0.075f);
        public static readonly Vector3 QuiverSocketPosition = new Vector3(0.30f, 0.60f, -0.125f);

        public const float ButtonHeight = 1.18f;
        private const float ButtonRadius = 0.042f;
        private const float ButtonDepth = 0.020f;
        private const float PanelFront = -0.052f;
        private const float BeamFront = -0.028f;

        public static ArtNode Build()
        {
            ArtNode rack = new ArtNode("Rack") { IsStatic = true };
            ArtNode frame = rack.AddMesh("Frame", new ArtMesh(), ArtMaterialKind.Shared);
            frame.Surface = RangeSurfaceKind.ThickWood;
            AddFrame(frame);
            AddBowPegs(frame.Mesh);
            AddQuiverSeat(frame);
            rack.AddChild(BowSocketName, BowSocketPosition);
            rack.AddChild(QuiverSocketName, QuiverSocketPosition);
            AddButton(rack, 0, BuildBowIcon());
            AddButton(rack, 1, BuildQuiverIcon());
            return rack;
        }

        private static void AddFrame(ArtNode frame)
        {
            const float postX = RangeLayout.RackWidth * 0.5f - 0.032f;
            for (int side = -1; side <= 1; side += 2)
            {
                frame.AddSolidBox(
                    new Vector3(side * postX, RangeLayout.RackHeight * 0.5f, 0f),
                    new Vector3(0.064f, RangeLayout.RackHeight, 0.064f), ArtTile.WoodDark, side + 2);
                frame.AddSolidBox(
                    new Vector3(side * postX, 0.030f, 0f), new Vector3(0.078f, 0.060f, 0.46f), ArtTile.WoodDark, side + 5);
            }

            float beamWidth = postX * 2f - 0.064f;
            frame.AddSolidBox(new Vector3(0f, 1.055f, 0f), new Vector3(beamWidth, 0.066f, 0.056f), ArtTile.WoodLight, 11);
            frame.AddSolidBox(new Vector3(0f, 0.600f, 0f), new Vector3(beamWidth, 0.060f, 0.056f), ArtTile.WoodLight, 12);
            frame.AddSolidBox(new Vector3(0f, 0.160f, 0f), new Vector3(beamWidth, 0.050f, 0.050f), ArtTile.WoodLight, 13);

            // 버튼 판입니다. 활 손이 닿을 자리(왼쪽)와 화살통(오른쪽) 사이만 막습니다.
            frame.AddSolidBox(new Vector3(0f, 0.935f, 0.004f), new Vector3(0.10f, 0.610f, 0.036f), ArtTile.WoodDark, 14);
            frame.AddSolidBox(
                new Vector3(0f, ButtonHeight, PanelFront * 0.5f - 0.007f), new Vector3(0.230f, 0.130f, -PanelFront - 0.014f),
                ArtTile.WoodDark, 15);
        }

        // 활대 좌우를 잡는 나무 못입니다. 활은 앞(-Z)으로 빼면 걸리지 않습니다.
        private static void AddBowPegs(ArtMesh mesh)
        {
            float[] heights = { 1.055f, 0.600f };
            for (int i = 0; i < heights.Length; i++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = BowSocketPosition.x + side * 0.032f;
                    Vector3 root = new Vector3(x, heights[i], BeamFront + 0.01f);
                    Vector3 tip = new Vector3(x + side * 0.008f, heights[i] + 0.012f, -0.125f);
                    mesh.AddTube(new[] { root, tip }, t => Mathf.Lerp(0.0095f, 0.0075f, t), 10, ArtTile.WoodLight);
                    mesh.AddTube(
                        new[] { Vector3.Lerp(root, tip, 0.35f), Vector3.Lerp(root, tip, 0.9f) },
                        _ => 0.0112f, 10, ArtTile.LeatherAccent);
                }
            }
        }

        private static void AddQuiverSeat(ArtNode frame)
        {
            float x = QuiverSocketPosition.x;
            float bottom = QuiverSocketPosition.y - QuiverVisual.LengthMeters * 0.5f;
            frame.AddSolidBox(new Vector3(x, 0.612f, -0.036f), new Vector3(0.150f, 0.820f, 0.020f), ArtTile.WoodDark, 21);
            frame.AddSolidBox(
                new Vector3(x, bottom - 0.012f, -0.122f), new Vector3(0.190f, 0.024f, 0.190f), ArtTile.WoodLight, 22);
            frame.AddSolidBox(
                new Vector3(x, bottom + 0.018f, -0.212f), new Vector3(0.190f, 0.052f, 0.014f), ArtTile.WoodLight, 23);
            for (int side = -1; side <= 1; side += 2)
            {
                frame.AddSolidBox(
                    new Vector3(x + side * 0.088f, bottom + 0.018f, -0.122f), new Vector3(0.014f, 0.052f, 0.170f),
                    ArtTile.WoodLight, 24 + side);
            }
        }

        private static void AddButton(ArtNode rack, int index, ArtMesh icon)
        {
            ArtNode holder = rack.AddChild(ButtonNames[index], new Vector3(index == 0 ? -0.058f : 0.058f, ButtonHeight, PanelFront));
            ArtMesh ringMesh = new ArtMesh();
            Quaternion facing = ArtMath.AlignUp(Vector3.back);
            ringMesh.AddLoft(
                new[]
                {
                    Disc(facing, 0.002f, ButtonRadius + 0.010f), Disc(facing, -0.006f, ButtonRadius + 0.009f),
                    Disc(facing, -0.007f, ButtonRadius + 0.003f), Disc(facing, 0.002f, ButtonRadius + 0.002f)
                },
                ArtTile.Metal);
            holder.AddMesh("Bezel", ringMesh, ArtMaterialKind.Shared, false);

            ArtMesh capMesh = new ArtMesh();
            Vector3[] front = Disc(facing, -ButtonDepth, ButtonRadius - 0.004f);
            capMesh.AddLoft(
                new[] { Disc(facing, 0f, ButtonRadius), Disc(facing, -ButtonDepth + 0.004f, ButtonRadius), front },
                ArtTile.LeatherAccent);
            capMesh.AddCap(front, ArtTile.LeatherAccent, Vector3.back);
            int marker = capMesh.Vertices.Count;
            Append(capMesh, icon);
            capMesh.Transform(marker, new Vector3(0f, 0f, -ButtonDepth), Quaternion.identity);
            ArtNode cap = holder.AddMesh(ButtonCapName, capMesh, ArtMaterialKind.Shared, false);
            cap.IsStatic = false;
            holder.AddChild(ButtonPressPointName, new Vector3(0f, 0f, -ButtonDepth));
        }

        private static Vector3[] Disc(Quaternion facing, float z, float radius)
        {
            return ArtMesh.Ring(new Vector3(0f, 0f, z), facing, 28, radius, radius, 2f);
        }

        // 그림은 색이 아니라 도드라진 모양으로 구분합니다.
        private static ArtMesh BuildBowIcon()
        {
            ArtMesh mesh = new ArtMesh();
            List<Vector3> limb = new List<Vector3>();
            for (int i = 0; i <= 12; i++)
            {
                float angle = Mathf.Lerp(-62f, 62f, i / 12f) * Mathf.Deg2Rad;
                limb.Add(new Vector3(Mathf.Cos(angle) * 0.030f - 0.018f, Mathf.Sin(angle) * 0.030f, 0f));
            }

            Vector3[] points = limb.ToArray();
            mesh.AddTube(points, t => Mathf.Lerp(0.0030f, 0.0016f, Mathf.Abs(t * 2f - 1f)), 8, ArtTile.LeatherDark);
            mesh.AddTube(new[] { points[0], points[points.Length - 1] }, _ => 0.0011f, 6, ArtTile.LeatherDark);
            mesh.AddTube(
                new[] { new Vector3(-0.020f, 0f, 0f), new Vector3(0.024f, 0f, 0f) }, _ => 0.0014f, 6, ArtTile.LeatherDark);
            return mesh;
        }

        private static ArtMesh BuildQuiverIcon()
        {
            ArtMesh mesh = new ArtMesh();
            Quaternion tilt = ArtMath.Rotate(Vector3.forward, -18f);
            mesh.AddBox(new Vector3(0f, -0.007f, 0f), new Vector3(0.018f, 0.036f, 0.006f), Quaternion.identity, ArtTile.LeatherDark, 0.002f);
            for (int i = -1; i <= 1; i++)
            {
                mesh.AddTube(
                    new[] { new Vector3(i * 0.0058f, 0.008f, 0f), new Vector3(i * 0.0062f, 0.026f, 0f) },
                    _ => 0.0013f, 6, ArtTile.LeatherDark);
                mesh.AddBox(
                    new Vector3(i * 0.0062f, 0.023f, 0f), new Vector3(0.0046f, 0.008f, 0.0024f), Quaternion.identity,
                    ArtTile.LeatherDark, 0.0006f);
            }

            mesh.Transform(0, Vector3.zero, tilt);
            return mesh;
        }

        private static void Append(ArtMesh target, ArtMesh source)
        {
            int first = target.Vertices.Count;
            target.Vertices.AddRange(source.Vertices);
            target.Normals.AddRange(source.Normals);
            target.Uvs.AddRange(source.Uvs);
            for (int i = 0; i < source.Triangles.Count; i++)
            {
                target.Triangles.Add(source.Triangles[i] + first);
            }
        }
    }
}

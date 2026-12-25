using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>
    /// 점수판의 나무 틀입니다. 원점은 화면의 중심이고 +Z가 판 안쪽입니다.
    /// 화면과 글자는 그리지 않고 어두운 뒤판만 둡니다.
    /// </summary>
    public static class ScoreboardModel
    {
        public const string ScreenAnchorName = "ScoreboardScreenAnchor";

        private const float Border = 0.09f;
        private const float BackDepth = 0.05f;

        /// <summary>뒤판은 화면보다 6mm 뒤에 있어 화면과 겹쳐 깜박이지 않습니다.</summary>
        private const float PanelZ = 0.006f;

        public static ArtNode Build()
        {
            Vector3 inward = RangeLayout.ScoreboardCenter - RangeLayout.ScoreboardLookPoint;
            ArtNode root = new ArtNode("Scoreboard")
            {
                IsStatic = true,
                Position = RangeLayout.ScoreboardCenter,
                Rotation = ArtMath.Rotate(Vector3.up, Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg)
            };
            ArtNode anchor = root.AddChild(ScreenAnchorName);
            anchor.IsStatic = false;

            float halfX = RangeLayout.ScoreboardWidth * 0.5f;
            float halfY = RangeLayout.ScoreboardHeight * 0.5f;
            float floor = -RangeLayout.ScoreboardCenter.y;
            ArtNode frame = root.AddMesh("Frame", new ArtMesh(), ArtMaterialKind.Shared);
            frame.Surface = RangeSurfaceKind.ThickWood;
            ArtMesh mesh = frame.Mesh;
            mesh.AddMappedFace(
                new[]
                {
                    new Vector3(-halfX, -halfY, PanelZ), new Vector3(halfX, -halfY, PanelZ),
                    new Vector3(halfX, halfY, PanelZ), new Vector3(-halfX, halfY, PanelZ)
                },
                Vector3.back,
                (point, _) => ArtAtlas.Map(ArtTile.Panel, point.x / (halfX * 2f) + 0.5f, point.y / (halfY * 2f) + 0.5f));
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.AddBox(
                    new Vector3(0f, side * (halfY + Border * 0.5f), 0.018f),
                    new Vector3(halfX * 2f + Border * 2f, Border, 0.084f), Quaternion.identity, ArtTile.WoodLight, 0.008f, 81 + side);
                mesh.AddBox(
                    new Vector3(side * (halfX + Border * 0.5f), 0f, 0.018f),
                    new Vector3(Border, halfY * 2f, 0.080f), Quaternion.identity, ArtTile.WoodLight, 0.008f, 84 + side);
                AddPost(frame, side, halfX, halfY, floor);
            }

            AddBackPlanks(mesh, halfX, halfY);
            AddRoof(mesh, halfX, halfY);
            frame.Colliders.Add(ArtCollider.Box(
                new Vector3(0f, 0f, PanelZ + BackDepth * 0.5f),
                new Vector3(halfX * 2f + Border * 2f, halfY * 2f + Border * 2f, BackDepth)));
            return root;
        }

        private static void AddPost(ArtNode frame, int side, float halfX, float halfY, float floor)
        {
            float x = side * (halfX - 0.10f);
            float top = halfY + Border + 0.10f;
            frame.AddSolidBox(
                new Vector3(x, (floor + top) * 0.5f, 0.115f), new Vector3(0.100f, top - floor, 0.100f), ArtTile.WoodDark, 87 + side);
            frame.AddSolidBox(
                new Vector3(x, floor + 0.045f, 0.115f), new Vector3(0.130f, 0.090f, 0.620f), ArtTile.WoodDark, 90 + side);
        }

        private static void AddBackPlanks(ArtMesh mesh, float halfX, float halfY)
        {
            const int count = 7;
            float height = halfY * 2f / count;
            for (int i = 0; i < count; i++)
            {
                mesh.AddBox(
                    new Vector3(0f, -halfY + (i + 0.5f) * height, 0.044f), new Vector3(halfX * 2f, height - 0.004f, 0.022f),
                    Quaternion.identity, ArtTile.WoodWeathered, 0.004f, 93 + i);
            }
        }

        // 비를 막는 짧은 지붕입니다. 화면 앞으로는 9cm만 나와 글자를 가리지 않습니다.
        private static void AddRoof(ArtMesh mesh, float halfX, float halfY)
        {
            float y = halfY + Border + 0.115f;
            for (int side = -1; side <= 1; side += 2)
            {
                Quaternion tilt = ArtMath.Rotate(Vector3.right, side * 24f);
                mesh.AddBox(
                    new Vector3(0f, y, 0.110f + side * 0.105f), new Vector3(halfX * 2f + 0.34f, 0.024f, 0.230f),
                    tilt, ArtTile.WoodDark, 0.005f, 101 + side);
            }

            mesh.AddBox(
                new Vector3(0f, y + 0.052f, 0.110f), new Vector3(halfX * 2f + 0.38f, 0.034f, 0.050f),
                Quaternion.identity, ArtTile.WoodLight, 0.005f, 104);
        }
    }
}

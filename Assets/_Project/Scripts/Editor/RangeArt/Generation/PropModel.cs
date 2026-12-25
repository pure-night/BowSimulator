using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>재질 시험용 바위, 얇은 나무판, 두꺼운 나무 상자입니다.</summary>
    public static class PropModel
    {
        private static readonly Vector4[] RockPlanes = BuildRockPlanes();

        /// <summary>사선 쪽(-Z)이 평평한 바위입니다. 원점은 바위의 중심입니다.</summary>
        public static ArtNode BuildRock()
        {
            ArtNode rock = new ArtNode("Rock") { IsStatic = true, Position = RangeLayout.RockCenter };
            ArtMesh mesh = BuildRockMesh();
            rock.Mesh = mesh;
            rock.Surface = RangeSurfaceKind.StoneMetal;
            rock.Colliders.Add(ArtCollider.Convex(mesh));
            return rock;
        }

        /// <summary>원점은 나무판의 중심입니다. 판과 받침의 충돌체는 따로입니다.</summary>
        public static ArtNode BuildThinBoard()
        {
            ArtNode root = new ArtNode("ThinBoard") { IsStatic = true, Position = RangeLayout.ThinBoardCenter };
            Vector3 size = new Vector3(RangeLayout.ThinBoardSize, RangeLayout.ThinBoardSize, RangeLayout.ThinBoardThickness);
            ArtNode board = root.AddMesh("Board", new ArtMesh(), ArtMaterialKind.Shared);
            board.Mesh.AddBox(Vector3.zero, size, Quaternion.identity, ArtTile.WoodLight, 0.0015f, 31);
            board.Colliders.Add(ArtCollider.Box(Vector3.zero, size));
            board.Surface = RangeSurfaceKind.ThinWood;
            board.ThicknessMeters = RangeLayout.ThinBoardThickness;

            ArtNode stand = root.AddMesh("Stand", new ArtMesh(), ArtMaterialKind.Shared);
            stand.Surface = RangeSurfaceKind.ThickWood;
            float floor = -RangeLayout.ThinBoardCenter.y;
            float half = RangeLayout.ThinBoardSize * 0.5f;
            const float top = 0.16f;
            for (int side = -1; side <= 1; side += 2)
            {
                stand.AddSolidBox(
                    new Vector3(side * (half + 0.028f), (floor + top) * 0.5f, 0f), new Vector3(0.056f, top - floor, 0.060f),
                    ArtTile.WoodDark, 32 + side);
                stand.AddSolidBox(
                    new Vector3(side * (half + 0.028f), floor + 0.030f, 0f), new Vector3(0.070f, 0.060f, 0.420f),
                    ArtTile.WoodDark, 35 + side);
            }

            stand.AddSolidBox(
                new Vector3(0f, -half - 0.030f, 0f), new Vector3(half * 2f, 0.060f, 0.050f), ArtTile.WoodDark, 38);
            return root;
        }

        /// <summary>원점은 상자의 중심입니다. 받침대는 그 아래 바닥까지 내려갑니다.</summary>
        public static ArtNode BuildWoodBox()
        {
            ArtNode root = new ArtNode("WoodBox") { IsStatic = true, Position = RangeLayout.WoodBoxCenter };
            const float size = RangeLayout.WoodBoxSize;
            const float half = size * 0.5f;
            ArtNode box = root.AddMesh("Box", new ArtMesh(), ArtMaterialKind.Shared);
            box.Surface = RangeSurfaceKind.ThickWood;
            box.AddSolidBox(Vector3.zero, Vector3.one * size, ArtTile.WoodLight, 41);

            // 모서리를 감싼 테입니다. 상자 겉면보다 3mm만 나와 판정과 눈에 보이는 면이 어긋나지 않습니다.
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = side * (half - 0.034f);
                AddHoop(box.Mesh, new Vector3(edge, 0f, 0f), new Vector3(0.050f, size + 0.006f, size + 0.006f));
                AddHoop(box.Mesh, new Vector3(0f, edge, 0f), new Vector3(size + 0.006f, 0.050f, size + 0.006f));
            }

            ArtNode stand = root.AddMesh("Stand", new ArtMesh(), ArtMaterialKind.Shared);
            stand.Surface = RangeSurfaceKind.ThickWood;
            float floor = -RangeLayout.WoodBoxCenter.y;
            stand.AddSolidBox(
                new Vector3(0f, -half - 0.025f, 0f), new Vector3(0.70f, 0.050f, 0.70f), ArtTile.WoodDark, 42);
            for (int corner = 0; corner < 4; corner++)
            {
                float x = (corner & 1) == 0 ? -0.29f : 0.29f;
                float z = (corner & 2) == 0 ? -0.29f : 0.29f;
                float top = -half - 0.050f;
                stand.AddSolidBox(
                    new Vector3(x, (floor + top) * 0.5f, z), new Vector3(0.070f, top - floor, 0.070f), ArtTile.WoodDark, 43 + corner);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                stand.AddSolidBox(
                    new Vector3(0f, floor + 0.18f, side * 0.29f), new Vector3(0.51f, 0.060f, 0.040f), ArtTile.WoodDark, 48 + side);
                stand.AddSolidBox(
                    new Vector3(side * 0.29f, floor + 0.18f, 0f), new Vector3(0.040f, 0.060f, 0.51f), ArtTile.WoodDark, 51 + side);
            }

            return root;
        }

        private static void AddHoop(ArtMesh mesh, Vector3 center, Vector3 size)
        {
            mesh.AddBox(center, size, Quaternion.identity, ArtTile.WoodDark, 0.004f, 60);
        }

        // 여러 평면으로 깎은 덩어리라 항상 볼록합니다. 보이는 면과 충돌체가 똑같습니다.
        private static ArtMesh BuildRockMesh()
        {
            ArtMesh mesh = new ArtMesh();
            for (int i = 0; i < RockPlanes.Length; i++)
            {
                Vector3 normal = new Vector3(RockPlanes[i].x, RockPlanes[i].y, RockPlanes[i].z);
                List<Vector3> face = CutRockFace(i, normal);
                if (face.Count < 3)
                {
                    continue;
                }

                Vector3 side = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 rise = Vector3.Cross(side, normal);
                Vector2 shift = new Vector2(ArtNoise.Range(i, 75, 0.42f, 0.58f), ArtNoise.Range(i, 76, 0.42f, 0.58f));
                mesh.AddMappedFace(
                    face.ToArray(), normal,
                    (point, _) => ArtAtlas.Map(
                        ArtTile.Stone, shift.x + Vector3.Dot(point, side), shift.y + Vector3.Dot(point, rise)));
            }

            return mesh;
        }

        // 평면 위의 큰 사각형을 다른 평면으로 차례로 잘라 남은 면입니다.
        private static List<Vector3> CutRockFace(int index, Vector3 normal)
        {
            const float half = RangeLayout.RockSize * 0.5f;
            Vector3 side = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized * 2f;
            Vector3 rise = Vector3.Cross(side, normal);
            Vector3 center = normal * (RockPlanes[index].w * half);
            List<Vector3> face = new List<Vector3>
            {
                center - side - rise, center + side - rise, center + side + rise, center - side + rise
            };
            for (int i = 0; i < RockPlanes.Length && face.Count > 0; i++)
            {
                if (i == index)
                {
                    continue;
                }

                Vector4 plane = RockPlanes[i];
                List<Vector3> kept = new List<Vector3>();
                for (int p = 0; p < face.Count; p++)
                {
                    Vector3 a = face[p];
                    Vector3 b = face[(p + 1) % face.Count];
                    float insideA = plane.w * half - (plane.x * a.x + plane.y * a.y + plane.z * a.z);
                    float insideB = plane.w * half - (plane.x * b.x + plane.y * b.y + plane.z * b.z);
                    if (insideA >= 0f)
                    {
                        kept.Add(a);
                    }

                    if (insideA >= 0f != insideB >= 0f)
                    {
                        kept.Add(Vector3.Lerp(a, b, insideA / (insideA - insideB)));
                    }
                }

                face = kept;
            }

            return face;
        }

        private static Vector4[] BuildRockPlanes()
        {
            Vector3[] fixedPlanes = { Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.up, Vector3.down };
            Vector4[] planes = new Vector4[fixedPlanes.Length + 16];
            for (int i = 0; i < fixedPlanes.Length; i++)
            {
                planes[i] = new Vector4(fixedPlanes[i].x, fixedPlanes[i].y, fixedPlanes[i].z, 1f);
            }

            for (int i = 0; i < 16; i++)
            {
                float angle = (i % 8 + ArtNoise.Range(i, 71, -0.3f, 0.3f)) / 8f * ArtMath.Tau;
                float height = i < 8 ? ArtNoise.Range(i, 72, 0.5f, 1.1f) : ArtNoise.Range(i, 73, -0.7f, -0.2f);
                Vector3 normal = new Vector3(Mathf.Cos(angle), height, Mathf.Sin(angle)).normalized;
                float distance = ArtNoise.Range(i, 74, 1.05f, 1.22f);

                // 앞면(-Z)을 넓게 남겨 정면으로 맞힐 자리를 만듭니다.
                distance += normal.z < -0.35f ? 0.16f : 0f;
                planes[fixedPlanes.Length + i] = new Vector4(normal.x, normal.y, normal.z, distance);
            }

            return planes;
        }
    }
}

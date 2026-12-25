using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>표적 하나입니다. 원점은 앞면 중심 바로 아래의 바닥이고, 앞면은 정확히 Z=0에서 -Z를 봅니다.</summary>
    public static class TargetModel
    {
        public const string BodyName = "Body";

        private const int BodySides = 64;
        private const float LegSize = 0.07f;

        public static ArtNode Build(int index)
        {
            TargetSpec spec = RangeLayout.Targets[index];
            ArtNode root = new ArtNode("Target" + spec.DistanceMeters + "m")
            {
                IsStatic = true,
                Position = new Vector3(spec.FaceCenter.x, 0f, spec.FaceCenter.z)
            };

            ArtNode body = root.AddMesh(BodyName, BuildBody(spec), ArtMaterialKind.Shared);
            body.Surface = RangeSurfaceKind.Target;
            body.TargetIndex = index;
            body.Colliders.Add(ArtCollider.Convex(BuildHull(spec)));
            root.AddMesh("Face", BuildFace(spec), ArtMaterialKind.TargetFace, false);
            AddStand(root, spec);
            return root;
        }

        private static ArtMesh BuildBody(TargetSpec spec)
        {
            ArtMesh mesh = new ArtMesh();
            float radius = spec.BodyDiameter * 0.5f;
            float depth = RangeLayout.TargetThickness;

            // 짚을 새끼줄로 감은 층입니다. 앞면 가장자리는 충돌체와 정확히 같은 반지름입니다.
            const int coils = 5;
            List<Vector3[]> rings = new List<Vector3[]> { FaceRing(0f, radius) };
            for (int i = 0; i < coils; i++)
            {
                float start = depth * i / coils;
                float width = depth / coils;
                rings.Add(FaceRing(start + width * 0.5f, radius));
                rings.Add(FaceRing(start + width, i == coils - 1 ? radius - 0.012f : radius - 0.009f));
            }

            mesh.AddLoft(rings, ArtTile.Straw);
            mesh.AddCap(FaceRing(depth, radius - 0.012f), ArtTile.Straw, Vector3.forward);
            for (int i = 1; i < coils; i++)
            {
                float z = depth * i / coils;
                float cord = radius - 0.005f;
                mesh.AddLoft(new[] { FaceRing(z - 0.006f, cord), FaceRing(z + 0.006f, cord) }, ArtTile.Cord);
            }

            return mesh;
        }

        private static ArtMesh BuildFace(TargetSpec spec)
        {
            ArtMesh mesh = new ArtMesh();
            float span = spec.FaceDiameter * RangeLayout.FaceTextureSpan;
            mesh.AddMappedFace(
                FaceRing(0f, spec.BodyDiameter * 0.5f), Vector3.back,
                (point, _) => new Vector2(
                    0.5f + point.x / span, 0.5f + (point.y - RangeLayout.TargetCenterHeight) / span));
            return mesh;
        }

        private static ArtMesh BuildHull(TargetSpec spec)
        {
            ArtMesh mesh = new ArtMesh();
            Vector3[] front = FaceRing(0f, spec.BodyDiameter * 0.5f);
            Vector3[] back = FaceRing(RangeLayout.TargetThickness, spec.BodyDiameter * 0.5f);
            mesh.AddLoft(new[] { front, back }, ArtTile.Straw);
            mesh.AddCap(front, ArtTile.Straw, Vector3.back);
            mesh.AddCap(back, ArtTile.Straw, Vector3.forward);
            return mesh;
        }

        private static Vector3[] FaceRing(float z, float radius)
        {
            return ArtMesh.Ring(
                new Vector3(0f, RangeLayout.TargetCenterHeight, z), LongbowShape.RotateAroundX(Mathf.PI * 0.5f),
                BodySides, radius, radius, 2f);
        }

        // 받침은 모두 앞면보다 뒤나 아래에 있어 과녁을 가리지 않습니다.
        private static void AddStand(ArtNode root, TargetSpec spec)
        {
            float radius = spec.BodyDiameter * 0.5f;
            float legX = radius * 0.72f;
            float legZ = RangeLayout.TargetThickness + LegSize * 0.5f + 0.004f;
            float legTop = RangeLayout.TargetCenterHeight + radius * 0.62f;
            float seat = RangeLayout.TargetCenterHeight - radius;
            int seed = spec.DistanceMeters;

            ArtNode stand = root.AddMesh("Stand", new ArtMesh(), ArtMaterialKind.Shared);
            stand.Surface = RangeSurfaceKind.ThickWood;
            for (int side = -1; side <= 1; side += 2)
            {
                stand.AddSolidBox(
                    new Vector3(side * legX, legTop * 0.5f, legZ), new Vector3(LegSize, legTop, LegSize),
                    ArtTile.WoodWeathered, seed + side);
                stand.AddSolidBox(
                    new Vector3(side * legX, seat - 0.070f, 0.150f), new Vector3(0.050f, 0.070f, 0.240f),
                    ArtTile.WoodWeathered, seed + 3 + side);
                AddBrace(root, side * legX, legTop, legZ, seed + 6 + side);
            }

            float width = legX * 2f + LegSize + 0.10f;
            stand.AddSolidBox(
                new Vector3(0f, seat - 0.0175f, 0.150f), new Vector3(width, 0.035f, 0.260f), ArtTile.WoodWeathered, seed + 9);
            stand.AddSolidBox(
                new Vector3(0f, RangeLayout.TargetCenterHeight + radius * 0.35f, legZ + LegSize * 0.5f + 0.020f),
                new Vector3(width, 0.080f, 0.036f), ArtTile.WoodWeathered, seed + 10);
        }

        private static void AddBrace(ArtNode root, float x, float legTop, float legZ, int seed)
        {
            Vector3 top = new Vector3(x, legTop * 0.80f, legZ + LegSize * 0.5f);
            Vector3 foot = new Vector3(x, 0.02f, legZ + legTop * 0.42f);
            ArtNode brace = root.AddMesh(x < 0f ? "BraceLeft" : "BraceRight", new ArtMesh(), ArtMaterialKind.Shared);
            brace.Position = (top + foot) * 0.5f;
            brace.Rotation = ArtMath.AlignUp(top - foot);
            brace.Surface = RangeSurfaceKind.ThickWood;
            brace.AddSolidBox(
                Vector3.zero, new Vector3(0.050f, Vector3.Distance(top, foot), 0.050f), ArtTile.WoodWeathered, seed);
        }
    }
}

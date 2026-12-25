using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>화살통과 가슴 끈입니다. 원점은 통의 중심, +Y가 입구, +Z가 몸통 앞입니다.</summary>
    public static class QuiverModel
    {
        public const float StrapWidth = 0.04f;

        /// <summary>손잡이 띠의 위아래 끝입니다. 머리 중심 아래 31~51cm에 해당합니다.</summary>
        public const float BandTop = 0.07f;
        public const float BandBottom = -0.13f;

        private const float Radius = QuiverVisual.DiameterMeters * 0.5f;
        private const float HalfLength = QuiverVisual.LengthMeters * 0.5f;
        private const float InnerRadius = 0.0615f;
        private const int Sides = 28;

        /// <summary>등에 걸었을 때 화살통 원점에서 본 버클의 위치입니다.</summary>
        public static readonly Vector3 BucklePosition = new Vector3(0f, 0.03f, 0.34f);

        public static ArtMesh BuildBody()
        {
            ArtMesh mesh = new ArtMesh();
            mesh.AddLoft(
                new[] { YRing(-HalfLength + 0.018f, 0.0655f), YRing(BandBottom, 0.0670f) }, ArtTile.LeatherBrown, true, 1f, 0f, 0.5f);
            mesh.AddLoft(new[] { YRing(BandTop, 0.0670f), YRing(HalfLength - 0.02f, 0.0675f) }, ArtTile.LeatherBrown);
            AddRoll(mesh, BandBottom, BandTop, Radius, 0.0665f, ArtTile.LeatherAccent);
            AddRoll(mesh, HalfLength - 0.026f, HalfLength, Radius, InnerRadius, ArtTile.LeatherDark);
            AddRoll(mesh, -HalfLength, -HalfLength + 0.030f, Radius, 0.0640f, ArtTile.LeatherDark);
            AddRoll(mesh, BandTop + 0.004f, BandTop + 0.010f, 0.0692f, 0.0665f, ArtTile.Cord);
            AddRoll(mesh, BandBottom - 0.010f, BandBottom - 0.004f, 0.0692f, 0.0660f, ArtTile.Cord);
            mesh.AddLoft(
                new[] { YRing(-HalfLength + 0.02f, InnerRadius), YRing(HalfLength - 0.001f, InnerRadius) },
                ArtTile.LeatherDark, true, 1f, 0f, 1f, true);
            mesh.AddCap(YRing(-HalfLength + 0.021f, InnerRadius), ArtTile.LeatherDark, Vector3.up);
            mesh.AddCap(YRing(-HalfLength, 0.0640f), ArtTile.LeatherDark, Vector3.down);

            // 끈을 거는 금속 고리 자리입니다. 몸체 뒤로 튀어나오지 않게 몸 쪽(+Z)에 둡니다.
            AddLug(mesh, 0.225f);
            AddLug(mesh, -0.205f);
            AddArrowTails(mesh);
            return mesh;
        }

        /// <summary>왼쪽 어깨에서 버클을 지나 오른쪽 허리로 도는 끈과 버클입니다.</summary>
        public static ArtMesh BuildHarness()
        {
            ArtMesh mesh = new ArtMesh();
            Vector3[] path = ArtMath.Smooth(GetStrapPoints(), 5, false);
            AddStrap(mesh, path);
            Vector3 across = GetStrapSlope();
            float tilt = Mathf.Atan2(-across.y, across.x) * Mathf.Rad2Deg;
            BodyModel.AddBuckleFrame(mesh, BucklePosition, 0.06f, 0.05f, ArtMath.Rotate(Vector3.forward, -tilt));
            mesh.AddBox(
                BucklePosition + across * 0.055f + new Vector3(0f, 0f, -0.002f), new Vector3(0.012f, 0.050f, 0.008f),
                ArtMath.Rotate(Vector3.forward, -tilt), ArtTile.LeatherDark, 0.002f, 3);
            return mesh;
        }

        /// <summary>끈이 지나는 점입니다. 몸통 겉면을 따라갑니다.</summary>
        public static Vector3[] GetStrapPoints()
        {
            const int frontCount = 9;
            List<Vector3> points = new List<Vector3> { new Vector3(-0.022f, 0.222f, 0.073f), OnBody(-0.080f, 1.345f, false) };
            points.Add(OnBody(-0.120f, 1.362f, true, 0.014f));
            for (int i = 0; i < frontCount; i++)
            {
                float t = i / (float)(frontCount - 1);
                float x = Mathf.Lerp(-0.118f, 0.138f, t);
                float y = Mathf.Lerp(1.332f, 1.158f, t);

                // 버클 위치에서는 끈이 버클 가운데를 지나야 합니다.
                float near = Mathf.Max(0f, 1f - Mathf.Abs(x) / 0.09f);
                Vector3 point = OnBody(x, y + near * (1.25f - StrapHeightAtCenter()), true);
                point.z = Mathf.Lerp(point.z, BucklePosition.z - 0.003f, near);
                points.Add(point);
            }

            float side = BodyModel.GetHalfWidth(1.12f);
            points.Add(ToQuiver(new Vector3(side + 0.007f, 1.115f, 0.010f)));
            points.Add(OnBody(0.125f, 1.075f, false));
            points.Add(new Vector3(0.022f, -0.205f, 0.073f));
            return points.ToArray();
        }

        private static float StrapHeightAtCenter()
        {
            return Mathf.Lerp(1.332f, 1.158f, 0.118f / (0.118f + 0.138f));
        }

        private static Vector3 GetStrapSlope()
        {
            return new Vector3(0.138f + 0.118f, 1.158f - 1.332f, 0f).normalized;
        }

        private static Vector3 OnBody(float x, float bodyHeight, bool isFront, float lift = 0f)
        {
            float z = BodyModel.GetSurface(x, bodyHeight, isFront) + (isFront ? 0.006f : -0.006f);
            return ToQuiver(new Vector3(x, bodyHeight + lift, z));
        }

        private static Vector3 ToQuiver(Vector3 bodyPoint)
        {
            Vector3 head = new Vector3(0f, HologramBodyVisual.ModelEyeHeight, HologramBodyVisual.AxisBehindHead);
            return bodyPoint - head - QuiverVisual.BackOffsetFromHead;
        }

        private static void AddStrap(ArtMesh mesh, Vector3[] path)
        {
            Vector3 bodyCenter = ToQuiver(new Vector3(0f, 0f, 0.01f));
            List<Vector3[]> rings = new List<Vector3[]>();
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 along = (path[Mathf.Min(path.Length - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized;
                Vector3 outward = new Vector3(path[i].x - bodyCenter.x, 0f, path[i].z - bodyCenter.z);
                float overShoulder = Mathf.Clamp01((path[i].y - 0.095f) / 0.03f);
                outward = Vector3.Lerp(outward.normalized, Vector3.up, overShoulder * 0.85f);
                Vector3 across = Vector3.Cross(along, outward).normalized * (StrapWidth * 0.5f);
                Vector3 thick = Vector3.Cross(across, along).normalized;
                thick *= Vector3.Dot(thick, outward) < 0f ? -0.0018f : 0.0018f;
                rings.Add(new[]
                {
                    path[i] - across - thick * 0.4f, path[i] - across * 0.94f + thick, path[i] + across * 0.94f + thick,
                    path[i] + across - thick * 0.4f, path[i] + across * 0.94f - thick, path[i] - across * 0.94f - thick
                });
            }

            mesh.AddLoft(rings, ArtTile.LeatherDark);
        }

        private static Vector3[] YRing(float y, float radius)
        {
            return ArtMesh.Ring(new Vector3(0f, y, 0f), Quaternion.identity, Sides, radius, radius, 2f);
        }

        private static void AddRoll(ArtMesh mesh, float low, float high, float outer, float inner, ArtTile tile)
        {
            float bevel = Mathf.Min(0.004f, (high - low) * 0.3f);
            mesh.AddLoft(
                new[]
                {
                    YRing(low, inner), YRing(low, outer - bevel), YRing(low + bevel, outer),
                    YRing(high - bevel, outer), YRing(high, outer - bevel), YRing(high, inner)
                },
                tile);
        }

        private static void AddLug(ArtMesh mesh, float y)
        {
            mesh.AddBox(
                new Vector3(0f, y, 0.0705f), new Vector3(0.052f, 0.034f, 0.007f), Quaternion.identity, ArtTile.Metal, 0.002f, 9);
        }

        // 통 안에 꽂혀 보이는 장식용 화살 꼬리입니다. 실제 화살은 무제한이라 줄어들지 않습니다.
        private static void AddArrowTails(ArtMesh mesh)
        {
            for (int i = 0; i < 6; i++)
            {
                float angle = ArtMath.Tau * i / 5f + 0.5f;
                float radius = i == 5 ? 0.004f : 0.036f;
                Vector3 top = new Vector3(
                    Mathf.Cos(angle) * radius, HalfLength + ArtNoise.Range(i, 41, 0.085f, 0.115f), Mathf.Sin(angle) * radius);
                Vector3 bottom = new Vector3(top.x * 0.8f, -HalfLength + 0.03f, top.z * 0.8f);
                Vector3 down = (bottom - top).normalized;
                mesh.AddTube(new[] { top, bottom }, _ => 0.0038f, 6, ArtTile.WoodLight);
                for (int vane = 0; vane < 3; vane++)
                {
                    int marker = mesh.Vertices.Count;
                    ArtTile tile = vane == 0 ? ArtTile.FeatherAccent : ArtTile.Feather;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3[] points =
                        {
                            new Vector3(side * 0.0005f, 0.014f, 0.003f), new Vector3(side * 0.0005f, 0.018f, 0.0145f),
                            new Vector3(side * 0.0005f, 0.040f, 0.0155f), new Vector3(side * 0.0005f, 0.098f, 0.003f)
                        };
                        Vector2[] uvs =
                        {
                            ArtAtlas.Map(tile, 0f, 0f), ArtAtlas.Map(tile, 1f, 0.05f),
                            ArtAtlas.Map(tile, 1f, 0.35f), ArtAtlas.Map(tile, 0f, 1f)
                        };
                        mesh.AddFace(points, uvs, Vector3.right * side);
                    }

                    mesh.Transform(
                        marker, top, ArtMath.AlignUp(down) * ArtMath.Rotate(Vector3.up, vane * 120f + i * 37f));
                }
            }
        }
    }
}

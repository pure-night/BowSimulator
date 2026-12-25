using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>사격장 구역 밖을 둘러싼 숲입니다. 구역 안에는 나무도 가지도 들어오지 않습니다.</summary>
    public static class ForestModel
    {
        private const int ChunkCount = 12;
        private const float ForestDepth = 34f;

        // 이보다 가까운 나무만 자세히 만듭니다.
        private const float NearDistance = 11f;

        // 가장 넓은 나무의 반지름보다 넓게 띄웁니다.
        private const float ClearMargin = 3.4f;

        public static ArtNode Build()
        {
            ArtNode forest = new ArtNode("Forest") { IsStatic = true };
            ArtMesh[] chunks = new ArtMesh[ChunkCount];
            for (int i = 0; i < ChunkCount; i++)
            {
                chunks[i] = new ArtMesh();
            }

            Vector3 center = (RangeLayout.RangeMin + RangeLayout.RangeMax) * 0.5f;
            const float spacing = 4.6f;
            int seed = 0;
            for (float z = RangeLayout.RangeMin.z - ForestDepth; z <= RangeLayout.RangeMax.z + ForestDepth; z += spacing)
            {
                for (float x = RangeLayout.RangeMin.x - ForestDepth; x <= RangeLayout.RangeMax.x + ForestDepth; x += spacing)
                {
                    seed++;
                    Vector3 point = new Vector3(
                        x + ArtNoise.Range(seed, 201, -1.7f, 1.7f), 0f, z + ArtNoise.Range(seed, 202, -1.7f, 1.7f));
                    float outside = GetDistanceOutside(point);
                    bool isSparse = outside > 16f && seed % 2 == 0;
                    if (outside < ClearMargin || outside > ForestDepth || isSparse)
                    {
                        continue;
                    }

                    point.y = TerrainModel.GetGroundHeight(point.x, point.z) - 0.15f;
                    float angle = Mathf.Atan2(point.z - center.z, point.x - center.x) / ArtMath.Tau + 0.5f;
                    ArtMesh chunk = chunks[Mathf.Clamp((int)(angle * ChunkCount), 0, ChunkCount - 1)];
                    AddTree(chunk, point, outside, seed);
                }
            }

            for (int i = 0; i < ChunkCount; i++)
            {
                forest.AddMesh("Trees" + i, chunks[i], ArtMaterialKind.Distant, false);
            }

            return forest;
        }

        /// <summary>사격장 구역 경계에서 바깥으로 떨어진 거리입니다. 안쪽이면 0 이하입니다.</summary>
        public static float GetDistanceOutside(Vector3 point)
        {
            float dx = Mathf.Max(RangeLayout.RangeMin.x - point.x, point.x - RangeLayout.RangeMax.x);
            float dz = Mathf.Max(RangeLayout.RangeMin.z - point.z, point.z - RangeLayout.RangeMax.z);
            return Mathf.Max(dx, dz);
        }

        private static void AddTree(ArtMesh mesh, Vector3 foot, float outside, int seed)
        {
            int marker = mesh.Vertices.Count;
            float kind = ArtNoise.Hash(seed, 1, 211);
            if (outside < 7f && kind < 0.22f)
            {
                AddBush(mesh, seed);
            }
            else if (kind < 0.66f)
            {
                AddConifer(mesh, seed, outside < NearDistance);
            }
            else
            {
                AddBroadleaf(mesh, seed, outside < NearDistance);
            }

            mesh.Transform(
                marker, foot, ArtMath.Rotate(Vector3.up, ArtNoise.Range(seed, 212, 0f, 360f)), ArtNoise.Range(seed, 213, 0.82f, 1.12f));
        }

        private static void AddConifer(ArtMesh mesh, int seed, bool isNear)
        {
            float height = ArtNoise.Range(seed, 221, 7.5f, 12f);
            int layers = isNear ? 5 : 3;
            int sides = isNear ? 7 : 5;
            AddTrunk(mesh, height * 0.5f, 0.17f, isNear);
            float bottom = height * 0.14f;
            for (int i = 0; i < layers; i++)
            {
                float t = i / (float)layers;
                float low = Mathf.Lerp(bottom, height, t);
                float high = Mathf.Min(height, low + (height - bottom) / layers * 1.75f);
                float radius = Mathf.Lerp(2.3f, 0.55f, Mathf.Pow(t, 0.85f));
                Vector3[] skirt = new Vector3[sides * 2];
                Vector3[] shoulder = new Vector3[sides * 2];
                Vector3[] tip = new Vector3[sides * 2];
                for (int s = 0; s < skirt.Length; s++)
                {
                    float angle = ArtMath.Tau * (s + i * 0.5f) / skirt.Length;
                    float reach = radius * (s % 2 == 0 ? 1f : 0.74f) * (0.88f + ArtNoise.Hash(s, i, seed) * 0.24f);
                    float droop = s % 2 == 0 ? -0.22f : 0.10f;
                    Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    skirt[s] = direction * reach + Vector3.up * (low + droop);
                    shoulder[s] = direction * (radius * 0.42f) + Vector3.up * Mathf.Lerp(low, high, 0.42f);
                    tip[s] = Vector3.up * high;
                }

                // 아래에서 올려다볼 때 속이 비어 보이지 않게 안쪽으로 접어 닫습니다.
                Vector3[] under = new Vector3[skirt.Length];
                for (int s = 0; s < under.Length; s++)
                {
                    under[s] = Vector3.up * (low + 0.25f);
                }

                mesh.AddLoft(new[] { under, skirt, shoulder, tip }, ArtTile.LeafDark, true, 1f, 0.05f, 0.95f);
            }
        }

        private static void AddBroadleaf(ArtMesh mesh, int seed, bool isNear)
        {
            float height = ArtNoise.Range(seed, 231, 5.5f, 9f);
            AddTrunk(mesh, height * 0.62f, 0.19f, isNear);
            int clumps = isNear ? 4 : 3;
            for (int i = 0; i < clumps; i++)
            {
                float angle = ArtMath.Tau * i / (clumps - 1f) + seed;
                float spread = i == 0 ? 0f : 1.15f;
                Vector3 center = new Vector3(
                    Mathf.Cos(angle) * spread, height * (i == 0 ? 0.84f : ArtNoise.Range(seed + i, 232, 0.58f, 0.74f)),
                    Mathf.Sin(angle) * spread);
                float radius = i == 0 ? 1.55f : ArtNoise.Range(seed + i, 233, 1.15f, 1.5f);
                AddLeafClump(mesh, center, radius, seed * 7 + i, isNear);
            }
        }

        private static void AddBush(ArtMesh mesh, int seed)
        {
            for (int i = 0; i < 3; i++)
            {
                float angle = ArtMath.Tau * i / 3f;
                float radius = ArtNoise.Range(seed + i, 241, 0.55f, 0.95f);
                AddLeafClump(
                    mesh, new Vector3(Mathf.Cos(angle) * 0.65f, radius * 0.55f, Mathf.Sin(angle) * 0.65f), radius, seed * 5 + i, true);
            }
        }

        private static void AddLeafClump(ArtMesh mesh, Vector3 center, float radius, int seed, bool isNear)
        {
            mesh.AddBlob(
                center, new Vector3(radius, radius * 0.86f, radius), isNear ? 9 : 6, isNear ? 5 : 4, ArtTile.LeafLight,
                direction => 0.82f + 0.32f * ArtNoise.Value(
                    direction.x * 2.6f + 20f, direction.y * 2.6f + direction.z * 3.1f + 20f, 64, 64, seed));
        }

        private static void AddTrunk(ArtMesh mesh, float height, float radius, bool isNear)
        {
            int sides = isNear ? 8 : 5;
            List<Vector3[]> rings = new List<Vector3[]>
            {
                ArtMesh.Ring(Vector3.zero, Quaternion.identity, sides, radius * 1.5f, radius * 1.5f, 2f),
                ArtMesh.Ring(Vector3.up * 0.5f, Quaternion.identity, sides, radius, radius, 2f),
                ArtMesh.Ring(Vector3.up * height, Quaternion.identity, sides, radius * 0.55f, radius * 0.55f, 2f)
            };
            mesh.AddLoft(rings, ArtTile.Bark);
        }
    }
}

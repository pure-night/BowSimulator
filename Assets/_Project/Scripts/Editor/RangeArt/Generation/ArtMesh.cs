using System;
using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>
    /// 메시를 쌓는 버퍼입니다. 앞면은 cross(b-a, c-a)가 바깥을 보는 순서입니다.
    /// 모양 함수들은 바깥 방향을 스스로 맞춥니다.
    /// </summary>
    public sealed class ArtMesh
    {
        public List<Vector3> Vertices { get; } = new List<Vector3>();
        public List<Vector3> Normals { get; } = new List<Vector3>();
        public List<Vector2> Uvs { get; } = new List<Vector2>();
        public List<int> Triangles { get; } = new List<int>();

        /// <summary>표시용 메시에만 있습니다. 비어 있으면 흰색입니다.</summary>
        public List<Color> Colors { get; } = new List<Color>();

        /// <summary>뼈가 있는 메시에만 있습니다.</summary>
        public List<BoneWeight> Weights { get; } = new List<BoneWeight>();

        public int TriangleCount => Triangles.Count / 3;

        public int AddVertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            Vertices.Add(position);
            Normals.Add(normal);
            Uvs.Add(uv);
            return Vertices.Count - 1;
        }

        public void AddTriangle(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        /// <summary>marker 이후 추가된 정점에 같은 뼈 가중치를 줍니다.</summary>
        public void AssignBone(int marker, int boneIndex)
        {
            for (int i = marker; i < Vertices.Count; i++)
            {
                Weights.Add(new BoneWeight { boneIndex0 = boneIndex, weight0 = 1f });
            }
        }

        /// <summary>marker 이후 추가된 정점에 같은 색을 줍니다.</summary>
        public void AssignColor(int marker, Color color)
        {
            for (int i = marker; i < Vertices.Count; i++)
            {
                Colors.Add(color);
            }
        }

        /// <summary>marker 이후 추가된 정점을 옮깁니다. scale은 옮기기 전에 곱합니다.</summary>
        public void Transform(int marker, Vector3 position, Quaternion rotation, float scale = 1f)
        {
            for (int i = marker; i < Vertices.Count; i++)
            {
                Vertices[i] = position + rotation * (Vertices[i] * scale);
                Normals[i] = rotation * Normals[i];
            }
        }

        /// <summary>좌우(X)를 뒤집은 복사본입니다. 오른손과 왼손에 씁니다.</summary>
        public ArtMesh MirrorX()
        {
            ArtMesh result = new ArtMesh();
            for (int i = 0; i < Vertices.Count; i++)
            {
                Vector3 vertex = Vertices[i];
                Vector3 normal = Normals[i];
                result.AddVertex(
                    new Vector3(-vertex.x, vertex.y, vertex.z), new Vector3(-normal.x, normal.y, normal.z), Uvs[i]);
            }

            for (int i = 0; i < Triangles.Count; i += 3)
            {
                result.AddTriangle(Triangles[i], Triangles[i + 2], Triangles[i + 1]);
            }

            result.Colors.AddRange(Colors);
            return result;
        }

        /// <summary>볼록 다각형 한 면입니다. 순서와 관계없이 outward 쪽이 앞면이 됩니다.</summary>
        public void AddFace(Vector3[] points, Vector2[] uvs, Vector3 outward)
        {
            Vector3 normal = Vector3.zero;
            for (int i = 1; i < points.Length - 1; i++)
            {
                normal += Vector3.Cross(points[i] - points[0], points[i + 1] - points[0]);
            }

            normal = ArtMath.Direction(normal);
            bool isFlipped = Vector3.Dot(normal, outward) < 0f;
            normal = isFlipped ? -normal : normal;
            int first = Vertices.Count;
            for (int i = 0; i < points.Length; i++)
            {
                AddVertex(points[i], normal, uvs[i]);
            }

            for (int i = 1; i < points.Length - 1; i++)
            {
                AddTriangle(first, first + (isFlipped ? i + 1 : i), first + (isFlipped ? i : i + 1));
            }
        }

        /// <summary>
        /// 고리를 이어 만든 면입니다. 각 고리의 점 수는 같아야 합니다.
        /// 한 점으로 모인 고리로 끝을 둥글게 닫을 수 있습니다.
        /// </summary>
        public void AddLoft(
            IReadOnlyList<Vector3[]> rings, ArtTile tile, bool isLoop = true, float uScale = 1f,
            float vStart = 0f, float vEnd = 1f, bool isInside = false)
        {
            AddLoft(rings, _ => tile, isLoop, uScale, vStart, vEnd, isInside);
        }

        /// <summary>열(column)마다 다른 칸을 쓰는 AddLoft입니다. 활대의 겉과 안쪽 나무색에 씁니다.</summary>
        public void AddLoft(
            IReadOnlyList<Vector3[]> rings, Func<int, ArtTile> tileAt, bool isLoop, float uScale,
            float vStart, float vEnd, bool isInside)
        {
            int rows = rings.Count;
            int points = rings[0].Length;
            int columns = isLoop ? points : points - 1;
            Vector3[] centers = new Vector3[rows];
            float[] lengths = new float[rows];
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < points; c++)
                {
                    centers[r] += rings[r][c] / points;
                }

                lengths[r] = r == 0 ? 0f : lengths[r - 1] + Vector3.Distance(centers[r], centers[r - 1])
                    + Mathf.Abs(MeanRadius(rings[r], centers[r]) - MeanRadius(rings[r - 1], centers[r - 1]));
            }

            Vector3[,] normals = new Vector3[rows, points];
            float outwardSum = 0f;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int next = (c + 1) % points;
                    Vector3 a = rings[r][c];
                    Vector3 b = rings[r + 1][c];
                    Vector3 d = rings[r + 1][next];
                    Vector3 e = rings[r][next];
                    Vector3 face = Vector3.Cross(d - a, e - b);
                    normals[r, c] += face;
                    normals[r + 1, c] += face;
                    normals[r + 1, next] += face;
                    normals[r, next] += face;
                    outwardSum += Vector3.Dot(face, (a + b + d + e) * 0.25f - (centers[r] + centers[r + 1]) * 0.5f);
                }
            }

            bool isFlipped = outwardSum < 0f != isInside;
            for (int r = 0; r < rows; r++)
            {
                if (MeanRadius(rings[r], centers[r]) < 0.000001f)
                {
                    Vector3 shared = Vector3.zero;
                    for (int c = 0; c < points; c++)
                    {
                        shared += normals[r, c];
                    }

                    for (int c = 0; c < points; c++)
                    {
                        normals[r, c] = shared;
                    }
                }
            }

            float totalLength = Mathf.Max(lengths[rows - 1], 0.000001f);
            for (int start = 0; start < columns;)
            {
                ArtTile tile = tileAt(start);
                int end = start + 1;
                while (end < columns && tileAt(end) == tile)
                {
                    end++;
                }

                int first = Vertices.Count;
                int width = end - start + 1;
                for (int r = 0; r < rows; r++)
                {
                    for (int i = 0; i < width; i++)
                    {
                        int c = (start + i) % points;
                        Vector3 normal = ArtMath.Direction(normals[r, c]);
                        float v = Mathf.Lerp(vStart, vEnd, lengths[r] / totalLength);
                        AddVertex(
                            rings[r][c], isFlipped ? -normal : normal,
                            ArtAtlas.Map(tile, i / (float)(width - 1) * uScale, v));
                    }
                }

                for (int r = 0; r < rows - 1; r++)
                {
                    for (int i = 0; i < width - 1; i++)
                    {
                        int a = first + r * width + i;
                        AddQuadIfVisible(a, a + width, a + width + 1, a + 1, isFlipped);
                    }
                }

                start = end;
            }
        }

        /// <summary>고리 모양의 납작한 끝면입니다.</summary>
        public void AddCap(Vector3[] ring, ArtTile tile, Vector3 outward)
        {
            Vector3 center = Vector3.zero;
            float radius = 0f;
            for (int i = 0; i < ring.Length; i++)
            {
                center += ring[i] / ring.Length;
            }

            for (int i = 0; i < ring.Length; i++)
            {
                radius = Mathf.Max(radius, Vector3.Distance(center, ring[i]));
            }

            Quaternion toFlat = ArtMath.AlignUp(outward);
            toFlat = new Quaternion(-toFlat.x, -toFlat.y, -toFlat.z, toFlat.w);
            Vector2[] uvs = new Vector2[ring.Length];
            for (int i = 0; i < ring.Length; i++)
            {
                Vector3 local = toFlat * (ring[i] - center) / (radius * 2f);
                uvs[i] = ArtAtlas.Map(tile, local.x + 0.5f, local.z + 0.5f);
            }

            AddFace(ring, uvs, outward);
        }

        /// <summary>경로를 따라가는 둥근 관입니다. 양 끝은 평평하게 닫습니다.</summary>
        public void AddTube(
            Vector3[] path, Func<float, float> radiusAt, int sides, ArtTile tile,
            bool isClosed = false, bool hasCaps = true)
        {
            List<Vector3[]> rings = new List<Vector3[]>();
            Quaternion frame = Quaternion.identity;
            Vector3 previous = Vector3.up;
            int count = path.Length;
            for (int i = 0; i < (isClosed ? count + 1 : count); i++)
            {
                int index = i % count;
                Vector3 before = path[isClosed ? (index - 1 + count) % count : Mathf.Max(0, index - 1)];
                Vector3 after = path[isClosed ? (index + 1) % count : Mathf.Min(count - 1, index + 1)];
                Vector3 direction = (after - before).normalized;
                frame = i == 0 ? ArtMath.AlignUp(direction) : AlignBetween(previous, direction) * frame;
                previous = direction;
                float radius = radiusAt(i / (float)(isClosed ? count : count - 1));
                rings.Add(Ring(path[index], frame, sides, radius, radius, 2f));
            }

            if (isClosed)
            {
                rings[rings.Count - 1] = (Vector3[])rings[0].Clone();
            }

            AddLoft(rings, tile);
            if (hasCaps && !isClosed)
            {
                AddCap(rings[0], tile, path[0] - path[1]);
                AddCap(rings[rings.Count - 1], tile, path[count - 1] - path[count - 2]);
            }
        }

        /// <summary>모서리를 깎은 상자입니다. 나무는 가장 긴 변이 결 방향이고 양 끝은 나이테입니다.</summary>
        public void AddBox(
            Vector3 center, Vector3 size, Quaternion rotation, ArtTile tile, float bevel = 0.006f, int seed = 0,
            float tileMeters = 1f)
        {
            Vector3 half = size * 0.5f;
            float cut = Mathf.Min(bevel, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.6f);
            int grainAxis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            int first = Vertices.Count;
            for (int axis = 0; axis < 3; axis++)
            {
                int uAxis = (axis + 1) % 3;
                int vAxis = (axis + 2) % 3;
                if (uAxis == grainAxis)
                {
                    (uAxis, vAxis) = (vAxis, uAxis);
                }

                bool isEnd = axis == grainAxis && ArtAtlas.IsWood(tile);
                float uLength = Mathf.Min(1f, size[uAxis] / tileMeters);
                float vLength = Mathf.Min(1f, size[vAxis] / tileMeters);
                for (int side = 0; side < 2; side++)
                {
                    float sign = side == 0 ? -1f : 1f;
                    float uOffset = ArtNoise.Hash(axis * 2 + side, seed, 11) * (1f - uLength);
                    float vOffset = ArtNoise.Hash(axis * 2 + side, seed, 12) * (1f - vLength);
                    Vector3 normal = Vector3.zero;
                    normal[axis] = sign;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        float uSign = (corner & 1) == 0 ? -1f : 1f;
                        float vSign = (corner & 2) == 0 ? -1f : 1f;
                        Vector3 point = Vector3.zero;
                        point[axis] = half[axis] * sign;
                        point[uAxis] = (half[uAxis] - cut) * uSign;
                        point[vAxis] = (half[vAxis] - cut) * vSign;
                        Vector2 uv = ArtAtlas.Map(
                            isEnd ? ArtTile.WoodEnd : tile,
                            uOffset + (uSign * 0.5f + 0.5f) * uLength, vOffset + (vSign * 0.5f + 0.5f) * vLength);
                        AddVertex(point, normal, uv);
                    }
                }
            }

            Vector3[] local = Vertices.GetRange(first, 24).ToArray();
            Vector3[] localNormals = Normals.GetRange(first, 24).ToArray();
            for (int a = 0; a < 24; a += 4)
            {
                AddOriented(first, local, localNormals[a], a, a + 1, a + 3, a + 2);
            }

            AddBevels(first, local, localNormals);
            Transform(first, center, rotation);
        }

        /// <summary>한 축을 따라 늘인 볼록 단면입니다. profile은 (Z, Y)이고 X로 늘입니다.</summary>
        public void AddPrism(
            Vector2[] profile, float minX, float maxX, Func<Vector3, Vector3, Vector2> uvAt, bool hasEnds = true)
        {
            Vector2 middle = Vector2.zero;
            for (int i = 0; i < profile.Length; i++)
            {
                middle += profile[i] / profile.Length;
            }

            for (int i = 0; i < profile.Length; i++)
            {
                Vector2 a = profile[i];
                Vector2 b = profile[(i + 1) % profile.Length];
                Vector2 outward = (a + b) * 0.5f - middle;
                Vector3[] points =
                {
                    new Vector3(minX, a.y, a.x), new Vector3(minX, b.y, b.x),
                    new Vector3(maxX, b.y, b.x), new Vector3(maxX, a.y, a.x)
                };
                AddMappedFace(points, new Vector3(0f, outward.y, outward.x), uvAt);
            }

            if (!hasEnds)
            {
                return;
            }

            for (int side = 0; side < 2; side++)
            {
                Vector3[] points = new Vector3[profile.Length];
                for (int i = 0; i < profile.Length; i++)
                {
                    points[i] = new Vector3(side == 0 ? minX : maxX, profile[i].y, profile[i].x);
                }

                AddMappedFace(points, side == 0 ? Vector3.left : Vector3.right, uvAt);
            }
        }

        public void AddMappedFace(Vector3[] points, Vector3 outward, Func<Vector3, Vector3, Vector2> uvAt)
        {
            Vector2[] uvs = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                uvs[i] = uvAt(points[i], outward);
            }

            AddFace(points, uvs, outward);
        }

        /// <summary>위아래가 둥근 덩어리입니다. radiusAt으로 표면을 울퉁불퉁하게 할 수 있습니다.</summary>
        public void AddBlob(
            Vector3 center, Vector3 radii, int sides, int rows, ArtTile tile, Func<Vector3, float> radiusAt = null)
        {
            List<Vector3[]> rings = new List<Vector3[]>();
            for (int r = 0; r <= rows; r++)
            {
                float latitude = Mathf.PI * r / rows;
                Vector3[] ring = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float longitude = ArtMath.Tau * s / sides;
                    float flat = r == 0 || r == rows ? 0f : Mathf.Sin(latitude);
                    Vector3 direction = new Vector3(
                        Mathf.Cos(longitude) * flat, -Mathf.Cos(latitude), Mathf.Sin(longitude) * flat);
                    float scale = radiusAt == null ? 1f : radiusAt(direction);
                    ring[s] = center + new Vector3(
                        direction.x * radii.x, direction.y * radii.y, direction.z * radii.z) * scale;
                }

                rings.Add(ring);
            }

            AddLoft(rings, tile);
        }

        /// <summary>면마다 각이 진 덩어리입니다. 바위와 흙덩이에 씁니다.</summary>
        public void AddFacetedBlob(
            Vector3 center, float radius, int sides, int rows, ArtTile tile, Func<Vector3, float> radiusAt)
        {
            ArtMesh source = new ArtMesh();
            source.AddBlob(Vector3.zero, Vector3.one * radius, sides, rows, tile, radiusAt);
            for (int i = 0; i < source.Triangles.Count; i += 3)
            {
                Vector3[] points = new Vector3[3];
                Vector3 middle = Vector3.zero;
                for (int j = 0; j < 3; j++)
                {
                    points[j] = source.Vertices[source.Triangles[i + j]];
                    middle += points[j] / 3f;
                }

                Vector2[] uvs = new Vector2[3];
                for (int j = 0; j < 3; j++)
                {
                    uvs[j] = MapFacet(points[j] / (radius * 2.6f), middle, tile);
                    points[j] += center;
                }

                AddFace(points, uvs, middle);
            }
        }

        // 면이 가장 많이 향한 축으로 그림을 비춰, 늘어난 자국이 생기지 않게 합니다.
        private static Vector2 MapFacet(Vector3 point, Vector3 facing, ArtTile tile)
        {
            float x = Mathf.Abs(facing.x);
            float y = Mathf.Abs(facing.y);
            float z = Mathf.Abs(facing.z);
            if (z >= x && z >= y)
            {
                return ArtAtlas.Map(tile, point.x + 0.5f, point.y + 0.5f);
            }

            return x >= y
                ? ArtAtlas.Map(tile, point.z + 0.5f, point.y + 0.5f)
                : ArtAtlas.Map(tile, point.x + 0.5f, point.z + 0.5f);
        }

        public static Vector3[] Ring(
            Vector3 center, Quaternion rotation, int sides, float halfX, float halfZ, float exponent)
        {
            Vector3[] ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                Vector2 point = ArtMath.Superellipse(ArtMath.Tau * i / sides, halfX, halfZ, exponent);
                ring[i] = center + rotation * new Vector3(point.x, 0f, point.y);
            }

            return ring;
        }

        private static float MeanRadius(Vector3[] ring, Vector3 center)
        {
            float sum = 0f;
            for (int i = 0; i < ring.Length; i++)
            {
                sum += Vector3.Distance(ring[i], center);
            }

            return sum / ring.Length;
        }

        private static Quaternion AlignBetween(Vector3 from, Vector3 to)
        {
            Vector3 axis = Vector3.Cross(from, to);
            float w = 1f + Vector3.Dot(from, to);
            if (w < 0.0001f)
            {
                return Quaternion.identity;
            }

            float scale = 1f / Mathf.Sqrt(axis.sqrMagnitude + w * w);
            return new Quaternion(axis.x * scale, axis.y * scale, axis.z * scale, w * scale);
        }

        private void AddQuadIfVisible(int a, int b, int c, int d, bool isFlipped)
        {
            if (HasArea(a, b, c))
            {
                AddTriangle(a, isFlipped ? c : b, isFlipped ? b : c);
            }

            if (HasArea(a, c, d))
            {
                AddTriangle(a, isFlipped ? d : c, isFlipped ? c : d);
            }
        }

        private bool HasArea(int a, int b, int c)
        {
            return Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]).sqrMagnitude > 1e-20f;
        }

        private void AddBevels(int first, Vector3[] local, Vector3[] normals)
        {
            for (int x = 0; x < 2; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    for (int z = 0; z < 2; z++)
                    {
                        Vector3 outward = new Vector3(x * 2 - 1, y * 2 - 1, z * 2 - 1);
                        int a = FindCorner(local, normals, 0, outward);
                        int b = FindCorner(local, normals, 1, outward);
                        int c = FindCorner(local, normals, 2, outward);
                        AddOriented(first, local, outward, a, b, c);
                    }
                }
            }

            for (int axis = 0; axis < 3; axis++)
            {
                int second = (axis + 1) % 3;
                int along = (axis + 2) % 3;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 near = Vector3.zero;
                    near[axis] = (i & 1) * 2 - 1;
                    near[second] = (i & 2) - 1;
                    Vector3 far = near;
                    near[along] = -1f;
                    far[along] = 1f;
                    AddOriented(
                        first, local, near + far,
                        FindCorner(local, normals, axis, near), FindCorner(local, normals, axis, far),
                        FindCorner(local, normals, second, far), FindCorner(local, normals, second, near));
                }
            }
        }

        private static int FindCorner(Vector3[] local, Vector3[] normals, int axis, Vector3 signs)
        {
            for (int i = 0; i < local.Length; i++)
            {
                if (normals[i][axis] * signs[axis] > 0.5f && local[i].x * signs.x > 0f
                    && local[i].y * signs.y > 0f && local[i].z * signs.z > 0f)
                {
                    return i;
                }
            }

            throw new InvalidOperationException("상자 모서리를 찾지 못했습니다.");
        }

        private void AddOriented(int first, Vector3[] local, Vector3 outward, int a, int b, int c, int d = -1)
        {
            Vector3 normal = Vector3.Cross(local[b] - local[a], local[c] - local[a]);
            bool isFlipped = Vector3.Dot(normal, outward) < 0f;
            AddTriangle(first + a, first + (isFlipped ? c : b), first + (isFlipped ? b : c));
            if (d >= 0)
            {
                AddTriangle(first + a, first + (isFlipped ? d : c), first + (isFlipped ? c : d));
            }
        }
    }
}

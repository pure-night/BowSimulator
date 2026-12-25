using System;
using System.Collections.Generic;
using BowSimulator.RangeArt.Generation;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.RangeArt
{
    /// <summary>프리팹을 만들지 않고 설계 메시를 바로 검사하는 도구입니다.</summary>
    internal static class DesignProbe
    {
        /// <summary>모든 칸을 월드 위치, 회전, 이름 경로와 함께 방문합니다.</summary>
        public static void Visit(ArtNode node, Action<ArtNode, Vector3, Quaternion, string> visit)
        {
            Visit(node, Vector3.zero, Quaternion.identity, string.Empty, visit);
        }

        /// <summary>선이 처음 닿는 보이는 면입니다. 닿지 않으면 이름이 null입니다.</summary>
        public static (string Path, float Distance) Raycast(ArtNode root, Vector3 from, Vector3 to)
        {
            Vector3 direction = (to - from).normalized;
            string hitPath = null;
            float nearest = float.MaxValue;
            Visit(root, (node, position, rotation, path) =>
            {
                if (node.Mesh == null)
                {
                    return;
                }

                Quaternion inverse = new Quaternion(-rotation.x, -rotation.y, -rotation.z, rotation.w);
                float distance = Raycast(node.Mesh, inverse * (from - position), inverse * direction);
                if (distance < nearest)
                {
                    nearest = distance;
                    hitPath = path;
                }
            });
            return (hitPath, nearest);
        }

        public static void AssertValid(ArtMesh mesh, string name)
        {
            Assert.That(mesh.TriangleCount, Is.GreaterThan(0), name);
            Assert.That(mesh.Triangles.Count % 3, Is.Zero, name);
            Assert.That(mesh.Normals.Count, Is.EqualTo(mesh.Vertices.Count), name);
            Assert.That(mesh.Uvs.Count, Is.EqualTo(mesh.Vertices.Count), name);
            for (int i = 0; i < mesh.Triangles.Count; i++)
            {
                Assert.That(mesh.Triangles[i] >= 0 && mesh.Triangles[i] < mesh.Vertices.Count, name);
            }

            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                Vector3 vertex = mesh.Vertices[i];
                Assert.That(float.IsFinite(vertex.x + vertex.y + vertex.z), name);
                Assert.That(mesh.Normals[i].magnitude, Is.EqualTo(1f).Within(0.01f), name + " 법선 " + i);
            }
        }

        public static Bounds GetBounds(ArtMesh mesh)
        {
            Vector3 min = mesh.Vertices[0];
            Vector3 max = min;
            foreach (Vector3 vertex in mesh.Vertices)
            {
                min = Vector3.Min(min, vertex);
                max = Vector3.Max(max, vertex);
            }

            return new Bounds((min + max) * 0.5f, max - min);
        }

        /// <summary>볼록 충돌체용 메시가 스스로 볼록하면 모든 점이 모든 면의 안쪽에 있습니다.</summary>
        public static float GetConcavity(ArtMesh mesh)
        {
            float worst = 0f;
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                Vector3 a = mesh.Vertices[mesh.Triangles[i]];
                Vector3 normal = Vector3.Cross(
                    mesh.Vertices[mesh.Triangles[i + 1]] - a, mesh.Vertices[mesh.Triangles[i + 2]] - a);
                if (normal.magnitude < 0.000001f)
                {
                    continue;
                }

                normal /= normal.magnitude;
                foreach (Vector3 vertex in mesh.Vertices)
                {
                    worst = Mathf.Max(worst, Vector3.Dot(vertex - a, normal));
                }
            }

            return worst;
        }

        /// <summary>겹친 정점을 합쳐 센 꼭짓점 수입니다. 볼록 충돌체는 255개가 한계입니다.</summary>
        public static int CountCorners(ArtMesh mesh)
        {
            HashSet<Vector3Int> corners = new HashSet<Vector3Int>();
            foreach (Vector3 vertex in mesh.Vertices)
            {
                corners.Add(new Vector3Int(
                    Mathf.RoundToInt(vertex.x * 10000f), Mathf.RoundToInt(vertex.y * 10000f), Mathf.RoundToInt(vertex.z * 10000f)));
            }

            return corners.Count;
        }

        private static void Visit(
            ArtNode node, Vector3 position, Quaternion rotation, string parentPath,
            Action<ArtNode, Vector3, Quaternion, string> visit)
        {
            position += rotation * node.Position;
            rotation *= node.Rotation;
            string path = parentPath + "/" + node.Name;
            visit(node, position, rotation, path);
            foreach (ArtNode child in node.Children)
            {
                Visit(child, position, rotation, path, visit);
            }
        }

        private static float Raycast(ArtMesh mesh, Vector3 origin, Vector3 direction)
        {
            // Project shared vertices identically on both sides of a seam. At 50 m
            // two independent float barycentric sums can both reject the centre ray.
            int z = Mathf.Abs(direction.x) > Mathf.Abs(direction.y) ? 0 : 1;
            if (Mathf.Abs(direction.z) > Mathf.Abs(direction[z])) z = 2;
            if (direction[z] == 0f) return float.MaxValue;
            int x = (z + 1) % 3;
            int y = (z + 2) % 3;
            double inverse = 1d / direction[z];
            (double X, double Y, double T) Project(Vector3 point)
            {
                double t = ((double)point[z] - origin[z]) * inverse;
                return ((double)point[x] - origin[x] - t * direction[x],
                        (double)point[y] - origin[y] - t * direction[y], t);
            }
            float nearest = float.MaxValue;
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                var a = Project(mesh.Vertices[mesh.Triangles[i]]);
                var b = Project(mesh.Vertices[mesh.Triangles[i + 1]]);
                var c = Project(mesh.Vertices[mesh.Triangles[i + 2]]);
                double u = b.X * c.Y - b.Y * c.X;
                double v = c.X * a.Y - c.Y * a.X;
                double w = a.X * b.Y - a.Y * b.X;
                if ((u < 0 || v < 0 || w < 0) && (u > 0 || v > 0 || w > 0)) continue;
                double sum = u + v + w;
                if (sum == 0) continue;
                double distance = (u * a.T + v * b.T + w * c.T) / sum;
                if (distance > 0.001 && distance < nearest) nearest = (float)distance;
            }

            return nearest;
        }
    }
}

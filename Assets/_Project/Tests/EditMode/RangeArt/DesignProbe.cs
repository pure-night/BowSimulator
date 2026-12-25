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
            float nearest = float.MaxValue;
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                Vector3 a = mesh.Vertices[mesh.Triangles[i]];
                Vector3 edge1 = mesh.Vertices[mesh.Triangles[i + 1]] - a;
                Vector3 edge2 = mesh.Vertices[mesh.Triangles[i + 2]] - a;
                Vector3 p = Vector3.Cross(direction, edge2);
                float determinant = Vector3.Dot(edge1, p);
                if (Mathf.Abs(determinant) < 1e-10f)
                {
                    continue;
                }

                Vector3 offset = origin - a;
                float u = Vector3.Dot(offset, p) / determinant;
                Vector3 q = Vector3.Cross(offset, edge1);
                float v = Vector3.Dot(direction, q) / determinant;
                float distance = Vector3.Dot(edge2, q) / determinant;
                if (u >= 0f && v >= 0f && u + v <= 1f && distance > 0.001f)
                {
                    nearest = Mathf.Min(nearest, distance);
                }
            }

            return nearest;
        }
    }
}

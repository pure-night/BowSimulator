using System.Collections.Generic;
using BowSimulator.RangeArt;
using BowSimulator.RangeArt.Generation;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.RangeArt
{
    public sealed class RangeDesignTests
    {
        private ArtNode _range;

        [OneTimeSetUp]
        public void BuildOnce()
        {
            _range = RangeModel.Build();
        }

        [TestCase(0, 5, -4f, 0.40f, 0.50f)]
        [TestCase(1, 10, -2f, 0.40f, 0.50f)]
        [TestCase(2, 20, 0f, 0.60f, 0.70f)]
        [TestCase(3, 30, 3f, 0.80f, 0.90f)]
        [TestCase(4, 50, 8f, 1.22f, 1.32f)]
        public void TargetMeshMatchesSpecifiedPlaceAndSize(int index, int distance, float x, float face, float body)
        {
            ArtNode target = _range.Find("Target" + distance + "m");
            Bounds faceBounds = DesignProbe.GetBounds(target.Find("Face").Mesh);
            Bounds hull = DesignProbe.GetBounds(target.Find(TargetModel.BodyName).Colliders[0].Mesh);
            Assert.That(Vector3.Distance(target.Position + faceBounds.center, new Vector3(x, 1.3f, distance)), Is.LessThan(0.001f));
            Assert.That(faceBounds.size.x, Is.EqualTo(body).Within(0.001f));
            Assert.That(hull.size.y, Is.EqualTo(body).Within(0.001f));
            Assert.That(hull.min.z, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(hull.size.z, Is.EqualTo(0.25f).Within(0.0001f));
            Assert.That(RangeLayout.Targets[index].GetRingRadius(1), Is.EqualTo(face * 0.5f).Within(0.0001f));
            Assert.That(RangeLayout.Targets[index].GetRingRadius(10), Is.EqualTo(face * 0.05f).Within(0.0001f));
        }

        [Test]
        public void EveryTargetIsVisibleFromItsLaneAndFromPerformancePoint()
        {
            for (int i = 0; i < RangeLayout.Targets.Count; i++)
            {
                TargetSpec target = RangeLayout.Targets[i];
                Vector3[] eyes = { new Vector3(target.FaceCenter.x, 1.6f, -0.5f), new Vector3(0f, 1.6f, -6f) };
                foreach (Vector3 eye in eyes)
                {
                    for (int corner = 0; corner < 5; corner++)
                    {
                        float angle = corner * Mathf.PI * 0.5f;
                        float radius = corner == 4 ? 0f : target.FaceDiameter * 0.49f;
                        Vector3 point = target.FaceCenter + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
                        Assert.That(
                            DesignProbe.Raycast(_range, eye, point).Path,
                            Is.EqualTo("/Range/Target" + target.DistanceMeters + "m/Face"), eye + " → " + point);
                    }
                }
            }
        }

        [Test]
        public void ScoreboardScreenIsReadableFromFiringLine()
        {
            Vector3 center = RangeLayout.ScoreboardCenter;
            ArtNode board = _range.Find("Scoreboard");
            Vector3 right = board.Rotation * Vector3.right;
            foreach (Vector3 eye in new[] { new Vector3(0f, 1.6f, -1f), new Vector3(0f, 1.6f, -6f), new Vector3(-2f, 1.6f, -4.2f) })
            {
                for (int side = -1; side <= 1; side++)
                {
                    Vector3 point = center + right * (side * 1.15f) + Vector3.up * (side * 0.75f);
                    (string path, float distance) = DesignProbe.Raycast(_range, eye, point);
                    Assert.That(path, Is.EqualTo("/Range/Scoreboard/Frame"));
                    Assert.That(distance, Is.GreaterThanOrEqualTo(Vector3.Distance(eye, point)), "화면을 가리는 것이 없어야 합니다.");
                }
            }
        }

        [TestCase("Rock", RangeSurfaceKind.StoneMetal, 0f)]
        [TestCase("Board", RangeSurfaceKind.ThinWood, 0.01f)]
        [TestCase("Box", RangeSurfaceKind.ThickWood, 0f)]
        [TestCase("Ground", RangeSurfaceKind.Soil, 0f)]
        [TestCase("Berm4", RangeSurfaceKind.Soil, 0f)]
        public void SurfaceKindsAreAssigned(string name, RangeSurfaceKind kind, float thickness)
        {
            ArtNode node = _range.Find(name);
            Assert.That(node.Colliders, Is.Not.Empty);
            Assert.That(node.Surface, Is.EqualTo(kind));
            Assert.That(node.ThicknessMeters, Is.EqualTo(thickness));
        }

        [Test]
        public void OnlyFiveTargetBodiesScore()
        {
            List<int> indices = new List<int>();
            DesignProbe.Visit(_range, (node, position, rotation, path) =>
            {
                if (node.Surface == RangeSurfaceKind.Target)
                {
                    indices.Add(node.TargetIndex);
                }
            });
            Assert.That(indices, Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
        }

        [Test]
        public void ConvexCollidersAreConvexAndWithinPhysicsLimit()
        {
            DesignProbe.Visit(_range, (node, position, rotation, path) =>
            {
                foreach (ArtCollider collider in node.Colliders)
                {
                    if (collider.Mesh != null)
                    {
                        Assert.That(DesignProbe.GetConcavity(collider.Mesh), Is.LessThan(0.001f), path);
                        Assert.That(DesignProbe.CountCorners(collider.Mesh), Is.LessThanOrEqualTo(255), path);
                    }
                }
            });
        }

        [Test]
        public void RockFitsSpecifiedCube()
        {
            ArtNode rock = _range.Find("Rock");
            Bounds bounds = DesignProbe.GetBounds(rock.Mesh);
            Assert.That(bounds.size.x, Is.EqualTo(0.8f).Within(0.02f));
            Assert.That(bounds.size.y, Is.EqualTo(0.8f).Within(0.02f));
            Assert.That(bounds.size.z, Is.EqualTo(0.8f).Within(0.02f));
            Assert.That(rock.Position.y + bounds.min.y, Is.EqualTo(0f).Within(0.02f));
        }

        [Test]
        public void ForestStaysOutsideAndGroundInsideIsFlat()
        {
            DesignProbe.Visit(_range.Find("Forest"), (node, position, rotation, path) =>
            {
                if (node.Mesh != null)
                {
                    foreach (Vector3 vertex in node.Mesh.Vertices)
                    {
                        Assert.That(ForestModel.GetDistanceOutside(position + vertex), Is.GreaterThan(0f), path);
                    }
                }
            });
            foreach (Vector3 vertex in _range.Find("Ground").Mesh.Vertices)
            {
                if (ForestModel.GetDistanceOutside(vertex) <= 6f)
                {
                    Assert.That(vertex.y, Is.Zero);
                }
            }
        }

        [Test]
        public void MeshNamesAreUniqueAndMeshesAreValid()
        {
            HashSet<string> paths = new HashSet<string>();
            int triangles = 0;
            DesignProbe.Visit(_range, (node, position, rotation, path) =>
            {
                Assert.That(paths.Add(path), "같은 이름이 겹치면 메시 에셋을 덮어씁니다: " + path);
                if (node.Mesh != null)
                {
                    DesignProbe.AssertValid(node.Mesh, path);
                    triangles += node.Mesh.TriangleCount;
                }
            });
            Assert.That(triangles, Is.LessThan(100000));
        }

        [Test]
        public void FenceHasNoColliderAndPropsFaceFiringLine()
        {
            Assert.That(_range.Find("Fence").Colliders, Is.Empty);
            foreach ((string name, Vector3 center) in new[]
            {
                ("/Range/Rock", RangeLayout.RockCenter),
                ("/Range/ThinBoard/Board", RangeLayout.ThinBoardCenter),
                ("/Range/WoodBox/Box", RangeLayout.WoodBoxCenter)
            })
            {
                Assert.That(DesignProbe.Raycast(_range, new Vector3(center.x, 1.6f, -0.5f), center).Path, Is.EqualTo(name));
            }
        }
    }
}

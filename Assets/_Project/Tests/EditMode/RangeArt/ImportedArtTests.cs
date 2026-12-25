using BowSimulator.RangeArt;
using BowSimulator.RangeArt.Generation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.RangeArt
{
    public sealed class ImportedArtTests
    {
        [Test]
        public void ImportedPrefabsHaveResolvedScriptsMeshesAndShaders()
        {
            var paths = AssetDatabase.FindAssets("t:Prefab", new[] { RangeArtPaths.Prefabs });
            Assert.That(paths.Length, Is.GreaterThanOrEqualTo(15));
            foreach (var id in paths)
            {
                var path = AssetDatabase.GUIDToAssetPath(id);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.NotNull(asset, path);
                foreach (var component in asset.GetComponentsInChildren<Component>(true))
                    Assert.NotNull(component, path);
                foreach (var filter in asset.GetComponentsInChildren<MeshFilter>(true))
                    Assert.NotNull(filter.sharedMesh, path);
                foreach (var renderer in asset.GetComponentsInChildren<Renderer>(true))
                {
                    Assert.NotNull(renderer.sharedMaterial, path + "/" + renderer.name);
                    foreach (var material in renderer.sharedMaterials)
                    {
                        Assert.NotNull(material, path);
                        Assert.NotNull(material.shader, path);
                        Assert.AreNotEqual("Hidden/InternalErrorShader", material.shader.name, path);
                        Assert.IsFalse(ShaderUtil.ShaderHasError(material.shader), path);
                    }
                }
            }
        }

        [Test]
        public void ScoringFacesAreOnTheFrontAndCarryTheirOwnSurfaceId()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RangeArtPaths.Prefabs + "/Range.prefab");
            var range = prefab.GetComponent<RangeVisual>();
            Assert.AreEqual(5, range.TargetCount);
            var targets = new bool[5];
            foreach (var collider in prefab.GetComponentsInChildren<Collider>(true))
            {
                var surface = collider.GetComponent<RangeSurface>();
                Assert.NotNull(surface, collider.name);
                if (surface.Kind == RangeSurfaceKind.Target)
                    targets[surface.TargetIndex] = true;
            }
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(targets[i]);
                var anchor = range.GetTargetFace(i);
                Assert.That(Vector3.Distance(anchor.position, RangeLayout.Targets[i].FaceCenter), Is.LessThan(0.001f));
                Assert.That(Vector3.Dot(anchor.forward, Vector3.back), Is.GreaterThan(0.999f));
                Assert.That(Vector3.Dot(anchor.right, Vector3.left), Is.GreaterThan(0.999f));
            }
            var screen = range.ScoreboardScreenAnchor;
            Assert.That(Vector3.Dot(screen.forward,
                (screen.position - RangeLayout.ScoreboardLookPoint).normalized), Is.GreaterThan(0.999f));
        }
    }
}

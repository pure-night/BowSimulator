using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BowSimulator.Tests.EditMode.Foundation
{
    public sealed class ProjectConfigurationTests
    {
        [Test]
        public void WindowsPlayerHasValidStartupSceneAndTextAssets()
        {
            Assert.That(EditorSettings.serializationMode, Is.EqualTo(SerializationMode.ForceText));
            Assert.That(EditorUserBuildSettings.activeBuildTarget, Is.EqualTo(BuildTarget.StandaloneWindows64));
            var first = EditorBuildSettings.scenes.FirstOrDefault(scene => scene.enabled);
            Assert.That(first, Is.Not.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(first.path), Is.Not.Null);
        }

        [Test]
        public void ActiveQualityLevelUsesUniversalRenderPipeline()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline;
            Assert.That(pipeline, Is.Not.Null);
            Assert.That(pipeline.GetType().Name, Is.EqualTo("UniversalRenderPipelineAsset"));
        }
    }
}

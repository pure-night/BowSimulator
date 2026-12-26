using System;
using System.IO;
using BowSimulator.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.SceneManagement;

namespace BowSimulator.Tests.EditMode.Core
{
    public sealed class RangeSceneTests
    {
        [Test]
        public void InspectAndRemigratePreserveSceneGuidAndBytes()
        {
            const string path = RangeSceneBuilder.ScenePath;
            var before = File.ReadAllBytes(path);
            var stamp = File.GetLastWriteTimeUtc(path);
            var scene = SceneManager.GetActiveScene();
            RangeSceneBuilder.Inspect();
            RangeSceneBuilder.Migrate();
            Assert.AreEqual(scene, SceneManager.GetActiveScene());
            Assert.AreEqual("49f6f0c883f70fd4c97b3cc70421062c", AssetDatabase.AssetPathToGUID(path));
            Assert.AreEqual(stamp, File.GetLastWriteTimeUtc(path));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
        }

        [Test]
        public void NewSceneCommandRefusesExistingPath()
        {
            Assert.Throws<InvalidOperationException>(RangeSceneBuilder.Build);
        }
    }
}

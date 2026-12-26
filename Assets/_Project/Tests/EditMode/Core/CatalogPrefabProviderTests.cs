using System;
using System.Threading;
using BowSimulator.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Core
{
    public sealed class CatalogPrefabProviderTests
    {
        private const string Data = "Assets/_Project/ScriptableObjects/";
        private RangePrefabCatalog _catalog;
        private RangeGameConfig _config;

        [SetUp]
        public void SetUp()
        {
            _catalog = AssetDatabase.LoadAssetAtPath<RangePrefabCatalog>(Data + "RangePrefabCatalog.asset");
            _config = AssetDatabase.LoadAssetAtPath<RangeGameConfig>(Data + "RangeGameConfig.asset");
            Assert.IsNotNull(_catalog);
            Assert.IsNotNull(_config);
        }

        [Test]
        public void DirectReferencesCompleteImmediatelyAndSurviveIndependentReturns()
        {
            IPrefabProvider provider = new CatalogPrefabProvider(_catalog, _config);
            var pending = provider.PrepareAsync(CancellationToken.None);
            Assert.IsTrue(pending.IsCompletedSuccessfully);
            using var first = pending.Result;
            using var second = provider.PrepareAsync(CancellationToken.None).Result;
            Assert.AreSame(_catalog, first.Catalog);
            Assert.AreSame(_config, first.Config);
            first.Dispose();
            first.Dispose();
            Assert.Throws<ObjectDisposedException>(() => _ = first.Catalog);
            Assert.Throws<ObjectDisposedException>(() => _ = first.Config);
            Assert.AreSame(_catalog, second.Catalog);
            Assert.IsTrue(second.Catalog.Range && second.Config.Environment);
            Assert.AreEqual(72, second.Config.InitialArrowCount);
        }

        [Test]
        public void ReleaseCallbackRunsOnceEvenOnReentry()
        {
            int count = 0;
            PrefabLease lease = null;
            lease = new PrefabLease(_catalog, _config, () =>
            {
                if (++count == 1) lease.Dispose();
            });
            lease.Dispose();
            lease.Dispose();
            Assert.AreEqual(1, count);
        }

        [Test]
        public void CanceledRequestDoesNotPublishLeaseAndCanRetry()
        {
            var provider = new CatalogPrefabProvider(_catalog, _config);
            using var source = new CancellationTokenSource();
            source.Cancel();
            var canceled = provider.PrepareAsync(source.Token);
            Assert.IsTrue(canceled.IsCanceled);
            var error = Assert.Catch<OperationCanceledException>(() => canceled.GetAwaiter().GetResult());
            Assert.AreEqual(source.Token, error.CancellationToken);
            using var lease = provider.PrepareAsync(CancellationToken.None).Result;
            Assert.AreSame(_catalog, lease.Catalog);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MissingRootFailsBeforeUse(bool isCatalogMissing)
        {
            var provider = new CatalogPrefabProvider(isCatalogMissing ? null : _catalog, isCatalogMissing ? _config : null);
            var result = provider.PrepareAsync(CancellationToken.None);
            Assert.IsTrue(result.IsFaulted);
            Assert.Throws<ArgumentNullException>(() => result.GetAwaiter().GetResult());
        }

        [TestCase("_range", "Range")]
        [TestCase("_lateMorning", "LateMorning")]
        [TestCase("_rig", "Rig")]
        [TestCase("_body", "Body")]
        [TestCase("_leftGlove", "LeftGlove")]
        [TestCase("_rightGlove", "RightGlove")]
        [TestCase("_leftGhost", "LeftGhost")]
        [TestCase("_rightGhost", "RightGhost")]
        [TestCase("_bow", "Bow")]
        [TestCase("_quiver", "Quiver")]
        [TestCase("_arrow", "Arrow")]
        [TestCase("_impact", "Impact")]
        [TestCase("_returnRing", "ReturnRing")]
        [TestCase("_dropWarning", "DropWarning")]
        [TestCase("_teleportDenied", "TeleportDenied")]
        [TestCase("_lockMarker", "LockMarker")]
        public void MissingPrefabReportsSlot(string field, string name)
        {
            var copy = UnityEngine.Object.Instantiate(_catalog);
            try
            {
                SetReference(copy, field, null);
                Reject(copy, _config, name);
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        [TestCase("_movement", "Movement")]
        [TestCase("_equipment", "Equipment")]
        [TestCase("_flight", "Flight")]
        [TestCase("_recovery", "Recovery")]
        [TestCase("_longbow", "Longbow")]
        [TestCase("_interaction", "Interaction")]
        [TestCase("_panel", "Panel")]
        [TestCase("_guide", "Guide")]
        [TestCase("_environment", "Environment")]
        public void MissingConfigReportsSlot(string field, string name)
        {
            var copy = UnityEngine.Object.Instantiate(_config);
            try
            {
                SetReference(copy, field, null);
                Reject(_catalog, copy, name);
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        [TestCase("_leftGlove", "_rightGlove", "LeftGlove")]
        [TestCase("_leftGhost", "_rightGhost", "GhostControllerLeft")]
        [TestCase("_returnRing", "_lockMarker", "ReturnRing")]
        public void ReversedRolesAreRejected(string first, string second, string name)
        {
            var copy = UnityEngine.Object.Instantiate(_catalog);
            try
            {
                var so = new SerializedObject(copy);
                var a = so.FindProperty(first);
                var b = so.FindProperty(second);
                var temp = a.objectReferenceValue;
                a.objectReferenceValue = b.objectReferenceValue;
                b.objectReferenceValue = temp;
                so.ApplyModifiedPropertiesWithoutUndo();
                Reject(copy, _config, name);
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        [Test]
        public void MissingSkyboxFailsBeforeSpawning()
        {
            var config = UnityEngine.Object.Instantiate(_config);
            var profile = UnityEngine.Object.Instantiate(config.Environment);
            try
            {
                SetReference(profile, "_skybox", null);
                SetReference(config, "_environment", profile);
                Reject(_catalog, config, "Skybox");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        private static void SetReference(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Reject(RangePrefabCatalog catalog, RangeGameConfig config, string name)
        {
            var result = new CatalogPrefabProvider(catalog, config).PrepareAsync(CancellationToken.None);
            Assert.IsTrue(result.IsFaulted);
            var failure = Assert.Throws<InvalidOperationException>(() => result.GetAwaiter().GetResult());
            StringAssert.Contains(name, failure.Message);
        }
    }
}

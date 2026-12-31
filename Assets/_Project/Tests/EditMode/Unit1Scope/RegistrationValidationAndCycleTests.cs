using System;
using System.Collections.Generic;
using System.Linq;
using BowSimulator.Composition;
using BowSimulator.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Tests.EditMode.Unit1Scope
{
    public sealed class RegistrationValidationAndCycleTests
    {
        private const string DataRoot = "Assets/_Project/ScriptableObjects/";
        private RangePrefabCatalog _catalog;
        private RangeGameConfig _config;
        private readonly List<UnityEngine.Object> _objectsToClean = new List<UnityEngine.Object>();

        private sealed class CycleTwoA
        {
            [Inject]
            public CycleTwoA(CycleTwoB b) { }
        }

        private sealed class CycleTwoB
        {
            [Inject]
            public CycleTwoB(CycleTwoA a) { }
        }

        private sealed class CycleThreeA
        {
            [Inject]
            public CycleThreeA(CycleThreeB b) { }
        }

        private sealed class CycleThreeB
        {
            [Inject]
            public CycleThreeB(CycleThreeC c) { }
        }

        private sealed class CycleThreeC
        {
            [Inject]
            public CycleThreeC(CycleThreeA a) { }
        }

        private sealed class DelegateInstaller : IInstaller
        {
            private readonly Action<IContainerBuilder> _install;

            public DelegateInstaller(Action<IContainerBuilder> install)
            {
                _install = install;
            }

            public void Install(IContainerBuilder builder) => _install(builder);
        }

        [SetUp]
        public void SetUp()
        {
            ScopeGenerationLedger.ResetStaticGuardsForTests();
            MapScopeLoader.TestMapInstallerTransform = null;
            _catalog = AssetDatabase.LoadAssetAtPath<RangePrefabCatalog>(DataRoot + "RangePrefabCatalog.asset");
            _config = AssetDatabase.LoadAssetAtPath<RangeGameConfig>(DataRoot + "RangeGameConfig.asset");
        }

        [TearDown]
        public void TearDown()
        {
            MapScopeLoader.TestMapInstallerTransform = null;
            for (int i = _objectsToClean.Count - 1; i >= 0; i--)
            {
                if (_objectsToClean[i]) UnityEngine.Object.DestroyImmediate(_objectsToClean[i]);
            }
            _objectsToClean.Clear();
            ScopeGenerationLedger.ResetStaticGuardsForTests();
        }

        private GameObject TrackRoot(string name)
        {
            var go = new GameObject(name);
            _objectsToClean.Add(go);
            return go;
        }

        [Test]
        public void DuplicateInstallerRegistration_InMapAndFacility_IsRejectedBeforePublish()
        {
            GameObject root = TrackRoot("DupRoot");
            var ledger = new ScopeGenerationLedger("DupMap");
            var options = new MapStartupOptions(ledger.Generation, true, "DupMap");

            IInstaller[] dupMapInstallers =
            {
                new MapInstaller(options, _catalog, _config),
                new MapInstaller(options, _catalog, _config)
            };

            Assert.Throws<InvalidOperationException>(() =>
                MapScopeLoader.BuildMapScope(ledger, root.transform, "MapScopeHost", dupMapInstallers));
            Assert.IsNotNull(ledger.ParentScope);
            Assert.IsFalse(ledger.ParentScope.Scope.IsBuilt);
            ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.IsTrue(!ledger.ParentScope.Host);

            var ledger2 = new ScopeGenerationLedger("DupFacilityMap");
            MapScopeLoader.BuildMapScope(
                ledger2,
                root.transform,
                "MapScopeHost_2",
                ProductionInstallerFactory.CreateMapInstallers(
                    new MapStartupOptions(ledger2.Generation, true, "DupFacilityMap"),
                    _catalog,
                    _config,
                    null));

            var desc = new FacilityOpeningDescriptor("FacilityA", "A#1", ledger2.Generation);
            IInstaller[] dupFacilityInstallers =
            {
                new FacilityInstaller(desc),
                new FacilityInstaller(desc)
            };

            Assert.Throws<InvalidOperationException>(() =>
                MapScopeLoader.BuildChildScope(ledger2, root.transform, "FacilityHost_Dup", dupFacilityInstallers));
            ledger2.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.AreEqual(0, root.transform.childCount);
        }

        [TestCase(0, "MapInstaller")]
        [TestCase(1, "SaveInstaller")]
        [TestCase(2, "InputInstaller")]
        [TestCase(3, "WeaponInstaller")]
        [TestCase(4, "GearInstaller")]
        [TestCase(5, "ProjectileInstaller")]
        [TestCase(6, "UIInstaller")]
        public void MissingAnySingleProductionInstaller_FailsProductionFlowCreation(int omitIndex, string expectedName)
        {
            GameObject root = TrackRoot("MissingModuleRoot_" + expectedName);
            var ledger = new ScopeGenerationLedger("MissingModule_" + expectedName);
            var options = new MapStartupOptions(ledger.Generation, true, "MissingModuleMap");
            IInstaller[] full = ProductionInstallerFactory.CreateMapInstallers(options, _catalog, _config, null);
            Assert.AreEqual(expectedName, full[omitIndex].GetType().Name);

            IInstaller[] omitted = full.Where((_, idx) => idx != omitIndex).ToArray();
            TrackedScopeEntry mapEntry = MapScopeLoader.BuildMapScope(ledger, root.transform, "MapHost", omitted);

            Assert.Throws<VContainerException>(() => MapScopeLoader.CreateExternalFlowForTest(mapEntry, out _, out _));

            ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.IsTrue(!mapEntry.Host);
            Assert.AreEqual(0, root.transform.childCount);
        }

        [Test]
        public void RoleCrossAndSharedObjectAcrossRoles_FailProductionFlowCreationBeforePublish()
        {
            // 1. 좌우 장갑 교차 -> GearStartupValidator에서 기동 차단
            RangePrefabCatalog swappedGloves = UnityEngine.Object.Instantiate(_catalog);
            _objectsToClean.Add(swappedGloves);
            var soSwap = new SerializedObject(swappedGloves);
            var left = soSwap.FindProperty("_leftGlove").objectReferenceValue;
            var right = soSwap.FindProperty("_rightGlove").objectReferenceValue;
            soSwap.FindProperty("_leftGlove").objectReferenceValue = right;
            soSwap.FindProperty("_rightGlove").objectReferenceValue = left;
            soSwap.ApplyModifiedPropertiesWithoutUndo();

            GameObject swapRoot = TrackRoot("SwapRoleRoot");
            var swapLedger = new ScopeGenerationLedger("SwapRoleMap");
            TrackedScopeEntry swapEntry = MapScopeLoader.BuildMapScope(
                swapLedger,
                swapRoot.transform,
                "MapHost_Swap",
                ProductionInstallerFactory.CreateMapInstallers(
                    new MapStartupOptions(swapLedger.Generation, true, "SwapRoleMap"),
                    swappedGloves,
                    _config,
                    null));
            Assert.Throws<InvalidOperationException>(() => MapScopeLoader.CreateExternalFlowForTest(swapEntry, out _, out _));
            Assert.AreEqual(0, swapEntry.Scope.Container.Resolve<IMapGameFlowFactory>().CreatedCount);
            swapLedger.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.IsTrue(!swapEntry.Host);

            // 2. 동일 실물을 서로 다른 두 역할에 공유 지정 -> UIStartupValidator / CompositionRoleValidator에서 기동 차단
            RangePrefabCatalog sharedMarker = UnityEngine.Object.Instantiate(_catalog);
            _objectsToClean.Add(sharedMarker);
            var soDup = new SerializedObject(sharedMarker);
            soDup.FindProperty("_dropWarning").objectReferenceValue = soDup.FindProperty("_returnRing").objectReferenceValue;
            soDup.ApplyModifiedPropertiesWithoutUndo();

            GameObject dupRoot = TrackRoot("SharedRoleRoot");
            var dupLedger = new ScopeGenerationLedger("SharedRoleMap");
            TrackedScopeEntry dupEntry = MapScopeLoader.BuildMapScope(
                dupLedger,
                dupRoot.transform,
                "MapHost_Shared",
                ProductionInstallerFactory.CreateMapInstallers(
                    new MapStartupOptions(dupLedger.Generation, true, "SharedRoleMap"),
                    sharedMarker,
                    _config,
                    null));
            Assert.Throws<InvalidOperationException>(() => MapScopeLoader.CreateExternalFlowForTest(dupEntry, out _, out _));
            Assert.AreEqual(0, dupEntry.Scope.Container.Resolve<IMapGameFlowFactory>().CreatedCount);
            dupLedger.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.IsTrue(!dupEntry.Host);
        }

        [TestCase(2)]
        [TestCase(3)]
        public void CircularDependency_IsRejectedDuringBuildAndReclaimsHost(int cycleLength)
        {
            GameObject root = TrackRoot("CycleRoot_" + cycleLength);
            var ledger = new ScopeGenerationLedger("CycleMap_" + cycleLength);

            IInstaller cycleInstaller = cycleLength == 2
                ? new DelegateInstaller(b =>
                {
                    b.Register<CycleTwoA>(Lifetime.Singleton);
                    b.Register<CycleTwoB>(Lifetime.Singleton);
                })
                : new DelegateInstaller(b =>
                {
                    b.Register<CycleThreeA>(Lifetime.Singleton);
                    b.Register<CycleThreeB>(Lifetime.Singleton);
                    b.Register<CycleThreeC>(Lifetime.Singleton);
                });

            VContainerException error = Assert.Throws<VContainerException>(() =>
                MapScopeLoader.BuildMapScope(ledger, root.transform, "MapHost_Cycle", new[] { cycleInstaller }));
            StringAssert.Contains("Circular dependency", error.Message);
            Assert.IsNotNull(ledger.ParentScope);
            Assert.IsFalse(ledger.ParentScope.Scope.IsBuilt);

            ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.IsTrue(!ledger.ParentScope.Host);
            Assert.AreEqual(0, root.transform.childCount);
        }
    }
}

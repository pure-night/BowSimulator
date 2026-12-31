using System;
using System.Collections.Generic;
using System.Reflection;
using BowSimulator.Composition;
using BowSimulator.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Tests.EditMode.Unit1Scope
{
    public sealed class ProductionContainerLifetimeTests
    {
        private const string DataRoot = "Assets/_Project/ScriptableObjects/";
        private RangePrefabCatalog _catalog;
        private RangeGameConfig _config;
        private readonly List<GameObject> _rootsToClean = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            ScopeGenerationLedger.ResetStaticGuardsForTests();
            ScopeLifecycleTelemetry.Reset();
            MapScopeLoader.TestMapInstallerTransform = null;
            _catalog = AssetDatabase.LoadAssetAtPath<RangePrefabCatalog>(DataRoot + "RangePrefabCatalog.asset");
            _config = AssetDatabase.LoadAssetAtPath<RangeGameConfig>(DataRoot + "RangeGameConfig.asset");
            Assert.IsNotNull(_catalog);
            Assert.IsNotNull(_config);
        }

        [TearDown]
        public void TearDown()
        {
            MapScopeLoader.TestMapInstallerTransform = null;
            for (int i = _rootsToClean.Count - 1; i >= 0; i--)
            {
                if (_rootsToClean[i]) UnityEngine.Object.DestroyImmediate(_rootsToClean[i]);
            }
            _rootsToClean.Clear();
            ScopeGenerationLedger.ResetStaticGuardsForTests();
            ScopeLifecycleTelemetry.Reset();
        }

        private GameObject CreateEntryContainer(string name)
        {
            var go = new GameObject(name);
            _rootsToClean.Add(go);
            return go;
        }

        [Test]
        public void ParentSingleton_FirstResolvedByChild_SharedWithSibling_SurvivesChildClose_AndDisposesOnceOnParentClose()
        {
            GameObject entryRoot = CreateEntryContainer("EntryRoot_Map1");
            var ledger = new ScopeGenerationLedger("Unit1TestMap1");
            var options = new MapStartupOptions(ledger.Generation, isManual: true, mapKey: "Unit1TestMap1");
            IInstaller[] mapInstallers = ProductionInstallerFactory.CreateMapInstallers(options, _catalog, _config, null);

            TrackedScopeEntry mapEntry = MapScopeLoader.BuildMapScope(
                ledger,
                entryRoot.transform,
                "MapScopeHost",
                mapInstallers);

            // 부모에서 먼저 Resolve하지 않고 자식 A에서 최초 조회한다 (§2.1).
            var descA = new FacilityOpeningDescriptor("FacilityA", "A#1", ledger.Generation);
            TrackedScopeEntry childA = MapScopeLoader.BuildChildScope(
                ledger,
                entryRoot.transform,
                "FacilityScopeHost_A1",
                ProductionInstallerFactory.CreateFacilityInstallers(descA));

            IFacilityOpeningHandle handleA = childA.Scope.Container.Resolve<IFacilityOpeningHandle>();
            handleA.Publish();
            IMapSharedContext contextFromA = childA.Scope.Container.Resolve<IMapSharedContext>();
            IMapOpeningObserver observerFromA = childA.Scope.Container.Resolve<IMapOpeningObserver>();
            MapSharedRegistry concreteFromA = childA.Scope.Container.Resolve<MapSharedRegistry>();

            // 동일 계약의 여러 별칭은 하나의 생성·하나의 해제를 공유한다.
            Assert.AreSame(contextFromA, observerFromA);
            Assert.AreSame(contextFromA, concreteFromA);
            Assert.AreSame(contextFromA, handleA.MapContext);
            Assert.IsTrue(observerFromA.HasOpening("A#1"));
            Assert.AreEqual(1, observerFromA.ActiveOpeningCount);

            // 형제 자식 B는 같은 부모 Singleton을 공유하고 별도 Scoped 개장 핸들을 가진다.
            var descB = new FacilityOpeningDescriptor("FacilityB", "B#1", ledger.Generation);
            TrackedScopeEntry childB = MapScopeLoader.BuildChildScope(
                ledger,
                entryRoot.transform,
                "FacilityScopeHost_B1",
                ProductionInstallerFactory.CreateFacilityInstallers(descB));

            IFacilityOpeningHandle handleB = childB.Scope.Container.Resolve<IFacilityOpeningHandle>();
            handleB.Publish();
            IMapSharedContext contextFromB = childB.Scope.Container.Resolve<IMapSharedContext>();

            Assert.AreSame(contextFromA, contextFromB);
            Assert.AreNotSame(handleA, handleB);
            Assert.AreEqual(2, observerFromA.ActiveOpeningCount);

            // 자식 A 닫기: A의 Scoped만 해제되고 부모 Singleton은 살아 있어야 한다.
            var concreteA = (FacilityOpeningHandle)handleA;
            ledger.CloseChildScopeSync(childA);
            Assert.IsTrue(childA.IsDisposed);
            Assert.IsTrue(concreteA.IsClosed);
            Assert.AreEqual(1, concreteA.DisposeCount);
            Assert.IsFalse(concreteFromA.IsDisposed);
            Assert.AreEqual(0, concreteFromA.DisposeCount);
            Assert.IsFalse(observerFromA.HasOpening("A#1"));
            Assert.IsTrue(observerFromA.HasOpening("B#1"));
            Assert.AreEqual(1, observerFromA.ActiveOpeningCount);

            // 부모에서 재조회·사용 시 동일 인스턴스 유지
            IMapSharedContext contextFromParent = mapEntry.Scope.Container.Resolve<IMapSharedContext>();
            Assert.AreSame(contextFromA, contextFromParent);

            // 새 자식 A2 개장: 같은 부모 Singleton, 다른 Scoped 개장 핸들
            var descA2 = new FacilityOpeningDescriptor("FacilityA", "A#2", ledger.Generation);
            TrackedScopeEntry childA2 = MapScopeLoader.BuildChildScope(
                ledger,
                entryRoot.transform,
                "FacilityScopeHost_A2",
                ProductionInstallerFactory.CreateFacilityInstallers(descA2));

            IFacilityOpeningHandle handleA2 = childA2.Scope.Container.Resolve<IFacilityOpeningHandle>();
            handleA2.Publish();
            Assert.AreSame(contextFromA, handleA2.MapContext);
            Assert.AreNotSame(handleA, handleA2);
            Assert.AreEqual(2, observerFromA.ActiveOpeningCount);

            // 부모 종료: 모든 자식과 부모 Singleton이 각각 1회만 해제된다.
            var concreteB = (FacilityOpeningHandle)handleB;
            var concreteA2 = (FacilityOpeningHandle)handleA2;
            ShutdownCompletionHandle shutdown = ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.IsTrue(shutdown.IsT0Complete);
            Assert.AreEqual(1, concreteA.DisposeCount);
            Assert.AreEqual(1, concreteB.DisposeCount);
            Assert.AreEqual(1, concreteA2.DisposeCount);
            Assert.IsTrue(concreteFromA.IsDisposed);
            Assert.AreEqual(1, concreteFromA.DisposeCount);
            Assert.AreEqual(0, concreteFromA.ActiveOpeningCount);
        }

        [Test]
        public void ScopeManagedGameFlowFactory_CreatesExactlyOneFlow_AndExternalLedgerDisposesOnceWithoutScopeDoubleDispose()
        {
            GameObject entryRoot = CreateEntryContainer("EntryRoot_FlowFactory");
            var ledger = new ScopeGenerationLedger("FlowFactoryMap");
            var options = new MapStartupOptions(ledger.Generation, isManual: true, mapKey: "FlowFactoryMap");
            IInstaller[] mapInstallers = ProductionInstallerFactory.CreateMapInstallers(options, _catalog, _config, null);

            TrackedScopeEntry mapEntry = MapScopeLoader.BuildMapScope(
                ledger,
                entryRoot.transform,
                "MapScopeHost",
                mapInstallers);

            IMapGameFlowFactory factory = mapEntry.Scope.Container.Resolve<IMapGameFlowFactory>();
            Assert.IsFalse(factory.HasCreatedFlow);
            Assert.AreEqual(0, factory.CreatedCount);

            IGameManager flow = MapScopeLoader.CreateExternalFlowForTest(mapEntry, out var liveScore, out var readDisposeCount);
            Assert.IsNotNull(flow);
            Assert.IsTrue(factory.HasCreatedFlow);
            Assert.AreEqual(1, factory.CreatedCount);
            Assert.AreEqual(6, factory.ValidationPassCount);

            // 같은 스코프에서 두 번째 GameFlow 생성은 거부된다.
            Assert.Throws<InvalidOperationException>(() =>
                MapScopeLoader.CreateExternalFlowForTest(mapEntry, out _, out _));
            Assert.AreEqual(1, factory.CreatedCount);

            // 스코프를 먼저 Dispose해도 GameFlow는 컨테이너 자동 폐기 대상이 아니므로 DisposeCount는 0이어야 한다 (§7.1).
            mapEntry.Scope.DisposeScopeAndDestroyHost();
            Assert.AreEqual(0, readDisposeCount());
            Assert.IsFalse(liveScore.IsShutdownBlocked);

            // 외부 원장 단독 소유 단위가 GameFlow를 정확히 1회 정리한다.
            ledger.RegisterExternalOwnershipUnit(_ => flow.Dispose());
            ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.AreEqual(1, readDisposeCount());
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            Assert.IsTrue(liveScore.IsShutdownBlocked);
        }

        [Test]
        public void SeparateMaps_HaveDistinctParentSingletons_AndIndependentLifetimes()
        {
            GameObject root1 = CreateEntryContainer("EntryRoot_Separate1");
            GameObject root2 = CreateEntryContainer("EntryRoot_Separate2");

            var ledger1 = new ScopeGenerationLedger("SeparateMap1");
            var ledger2 = new ScopeGenerationLedger("SeparateMap2");

            var map1 = MapScopeLoader.BuildMapScope(
                ledger1,
                root1.transform,
                "MapScopeHost_1",
                ProductionInstallerFactory.CreateMapInstallers(
                    new MapStartupOptions(ledger1.Generation, true, "SeparateMap1"),
                    _catalog,
                    _config,
                    null));

            var map2 = MapScopeLoader.BuildMapScope(
                ledger2,
                root2.transform,
                "MapScopeHost_2",
                ProductionInstallerFactory.CreateMapInstallers(
                    new MapStartupOptions(ledger2.Generation, false, "SeparateMap2"),
                    _catalog,
                    _config,
                    null));

            var reg1 = map1.Scope.Container.Resolve<MapSharedRegistry>();
            var reg2 = map2.Scope.Container.Resolve<MapSharedRegistry>();

            Assert.AreNotSame(reg1, reg2);
            Assert.AreEqual(ledger1.Generation, reg1.Generation);
            Assert.AreEqual(ledger2.Generation, reg2.Generation);

            ledger1.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.IsTrue(reg1.IsDisposed);
            Assert.AreEqual(1, reg1.DisposeCount);
            Assert.IsFalse(reg2.IsDisposed);
            Assert.AreEqual(0, reg2.DisposeCount);

            ledger2.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.IsTrue(reg2.IsDisposed);
            Assert.AreEqual(1, reg2.DisposeCount);
        }

        [Test]
        public void ReversedProductionInstallerOrder_ResolvesEveryConsumerAndCreatesFlowIdentically()
        {
            Type[] consumerTypes =
            {
                typeof(IMapSharedContext),
                typeof(IMapOpeningObserver),
                typeof(ISaveStartupSelector),
                typeof(IInputStartupValidator),
                typeof(IWeaponStartupValidator),
                typeof(IGearStartupValidator),
                typeof(IProjectileStartupValidator),
                typeof(IUIStartupValidator),
                typeof(MapPlayerReadinessValidator),
                typeof(MapWorldReadinessValidator),
                typeof(IMapGameFlowFactory)
            };

            foreach (bool isReversed in new[] { false, true })
            {
                foreach (Type firstConsumer in consumerTypes)
                {
                    GameObject entryRoot = CreateEntryContainer($"Entry_{isReversed}_{firstConsumer.Name}");
                    var ledger = new ScopeGenerationLedger($"OrderTest_{isReversed}_{firstConsumer.Name}");
                    var options = new MapStartupOptions(ledger.Generation, true, "OrderMap");
                    IInstaller[] installers = ProductionInstallerFactory.CreateMapInstallers(options, _catalog, _config, null);
                    if (isReversed) Array.Reverse(installers);

                    TrackedScopeEntry mapEntry = MapScopeLoader.BuildMapScope(
                        ledger,
                        entryRoot.transform,
                        "MapScopeHost",
                        installers);

                    object first = mapEntry.Scope.Container.Resolve(firstConsumer);
                    Assert.IsNotNull(first, firstConsumer.Name);
                    for (int i = 0; i < consumerTypes.Length; i++)
                    {
                        Assert.IsNotNull(mapEntry.Scope.Container.Resolve(consumerTypes[i]), consumerTypes[i].Name);
                    }

                    IGameManager flow = MapScopeLoader.CreateExternalFlowForTest(mapEntry, out _, out var readDisposeCount);
                    ledger.RegisterExternalOwnershipUnit(_ => flow.Dispose());
                    Assert.IsNotNull(flow);

                    ledger.ExecuteT0(isWholeHierarchyDestroying: false);
                    Assert.AreEqual(1, readDisposeCount());
                }
            }
        }

        [Test]
        public void DedicatedHosts_HaveNoChildren_AndExplicitDiParentWithoutTransformNesting()
        {
            GameObject entryRoot = CreateEntryContainer("EntryRoot_HostLayout");
            var ledger = new ScopeGenerationLedger("HostLayoutMap");
            var mapEntry = MapScopeLoader.BuildMapScope(
                ledger,
                entryRoot.transform,
                "MapScopeHost",
                ProductionInstallerFactory.CreateMapInstallers(
                    new MapStartupOptions(ledger.Generation, true, "HostLayoutMap"),
                    _catalog,
                    _config,
                    null));

            var childEntry = MapScopeLoader.OpenAndPublishFacilityScope(
                ledger,
                entryRoot.transform,
                "FacilityScopeHost_A",
                ProductionInstallerFactory.CreateFacilityInstallers(
                    new FacilityOpeningDescriptor("FacilityA", "A#1", ledger.Generation)));

            Assert.AreSame(entryRoot.transform, mapEntry.Host.transform.parent);
            Assert.AreSame(entryRoot.transform, childEntry.Host.transform.parent);
            Assert.AreEqual(0, mapEntry.Host.transform.childCount);
            Assert.AreEqual(0, childEntry.Host.transform.childCount);
            Assert.AreSame(mapEntry.Scope, childEntry.Scope.Parent);
            Assert.IsFalse(mapEntry.Scope.autoRun);
            Assert.IsFalse(childEntry.Scope.autoRun);

            ledger.ExecuteT0(isWholeHierarchyDestroying: false);
        }

        [Test]
        public void Unit1_DoesNotExposeUnit2PartialFacilityCloseApiOnEntryPoint()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
            foreach (Type entryType in new[] { typeof(RangeGame), typeof(GameManager) })
            {
                foreach (MethodInfo method in entryType.GetMethods(flags))
                {
                    Assert.IsFalse(
                        method.Name.IndexOf("Facility", StringComparison.OrdinalIgnoreCase) >= 0,
                        $"Unexpected facility partial-close API on {entryType.Name}: {method.Name}");
                }
            }

            // 종료 오류·미결 읽기 전용 관찰 창구(ShutdownHandle)는 노출하되 원장 변경/부분폐장 메서드는 없다.
            PropertyInfo shutdownProp = typeof(GameManager).GetProperty("ShutdownHandle", flags);
            Assert.IsNotNull(shutdownProp);
            Assert.AreEqual(typeof(ShutdownCompletionHandle), shutdownProp.PropertyType);
            Assert.IsNull(shutdownProp.SetMethod);
            MethodInfo closeChild = typeof(ScopeGenerationLedger).GetMethod("CloseChildScopeSync", flags | BindingFlags.NonPublic);
            Assert.IsNotNull(closeChild);
            Assert.AreEqual(typeof(void), closeChild.ReturnType);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using BowSimulator.Composition;
using BowSimulator.Core;
using BowSimulator.Tests.EditMode.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Tests.EditMode.Unit1Scope
{
    public sealed class PartialBuildAndTeardownLedgerTests
    {
        private const string DataRoot = "Assets/_Project/ScriptableObjects/";
        private RangePrefabCatalog _catalog;
        private RangeGameConfig _config;
        private readonly List<GameObject> _rootsToClean = new List<GameObject>();

        private sealed class TrackedManagedService : IDisposable
        {
            public static int CreatedCount { get; private set; }
            public static int DisposedCount { get; private set; }
            public bool IsDisposed { get; private set; }

            [Inject]
            public TrackedManagedService()
            {
                CreatedCount++;
            }

            public static void ResetCounters()
            {
                CreatedCount = 0;
                DisposedCount = 0;
            }

            public void Dispose()
            {
                if (IsDisposed) return;
                IsDisposed = true;
                DisposedCount++;
            }
        }

        private sealed class FailingDependentService
        {
            [Inject]
            public FailingDependentService(TrackedManagedService dependency)
            {
                if (dependency == null) throw new ArgumentNullException(nameof(dependency));
                throw new InvalidOperationException("SimulatedMidBuildConstructorFailure");
            }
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
            ScopeLifecycleTelemetry.Reset();
            TrackedManagedService.ResetCounters();
            _catalog = AssetDatabase.LoadAssetAtPath<RangePrefabCatalog>(DataRoot + "RangePrefabCatalog.asset");
            _config = AssetDatabase.LoadAssetAtPath<RangeGameConfig>(DataRoot + "RangeGameConfig.asset");
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _rootsToClean.Count - 1; i >= 0; i--)
            {
                if (_rootsToClean[i]) UnityEngine.Object.DestroyImmediate(_rootsToClean[i]);
            }
            _rootsToClean.Clear();
            ScopeGenerationLedger.ResetStaticGuardsForTests();
            ScopeLifecycleTelemetry.Reset();
        }

        private GameObject TrackRoot(string name)
        {
            var go = new GameObject(name);
            _rootsToClean.Add(go);
            return go;
        }

        [Test]
        public void PartialBuildFailure_BeforeDuringAndAfterBuild_ReclaimsActualCreatedProductsAndHost()
        {
            // 1. Before Build (Install 중 실패)
            GameObject rootBefore = TrackRoot("BeforeBuildRoot");
            var ledgerBefore = new ScopeGenerationLedger("BeforeBuildMap");
            int beforeLeaseReleases = 0;
            ledgerBefore.TrackAcquiredLease("LeaseBefore", false, new PrefabLease(_catalog, _config, () => beforeLeaseReleases++));

            Assert.Throws<InvalidOperationException>(() =>
                MapScopeLoader.BuildMapScope(
                    ledgerBefore,
                    rootBefore.transform,
                    "MapHost_Before",
                    new IInstaller[]
                    {
                        new DelegateInstaller(_ => throw new InvalidOperationException("BeforeBuildFault"))
                    }));

            ShutdownCompletionHandle handleBefore = ledgerBefore.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.IsTrue(handleBefore.IsT0Complete);
            Assert.IsTrue(handleBefore.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, handleBefore.State);
            Assert.IsTrue(!ledgerBefore.ParentScope.Host);
            Assert.AreEqual(1, beforeLeaseReleases);

            // 2. During Build (Build 콜백 중 S1 실제 생성 후 S2 생성자 예외)
            TrackedManagedService.ResetCounters();
            GameObject rootDuring = TrackRoot("DuringBuildRoot");
            var ledgerDuring = new ScopeGenerationLedger("DuringBuildMap");
            int duringLeaseReleases = 0;
            ledgerDuring.TrackAcquiredLease("LeaseDuring", false, new PrefabLease(_catalog, _config, () => duringLeaseReleases++));

            TargetInvocationException duringError = Assert.Throws<TargetInvocationException>(() =>
                MapScopeLoader.BuildMapScope(
                    ledgerDuring,
                    rootDuring.transform,
                    "MapHost_During",
                    new IInstaller[]
                    {
                        new DelegateInstaller(b =>
                        {
                            b.Register<TrackedManagedService>(Lifetime.Singleton);
                            b.Register<FailingDependentService>(Lifetime.Singleton);
                            b.RegisterBuildCallback(resolver => resolver.Resolve<FailingDependentService>());
                        })
                    }));
            Assert.IsInstanceOf<InvalidOperationException>(duringError.InnerException);
            StringAssert.Contains("SimulatedMidBuildConstructorFailure", duringError.InnerException.Message);

            // S1이 실제로 생성됐음을 확인한 뒤, 원장 T0 정리가 컨테이너 관리 생성물 S1을 1회 회수함을 입증한다 (§7.2.3).
            Assert.AreEqual(1, TrackedManagedService.CreatedCount);
            Assert.AreEqual(0, TrackedManagedService.DisposedCount);

            ShutdownCompletionHandle handleDuring = ledgerDuring.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.AreEqual(1, TrackedManagedService.DisposedCount);
            Assert.IsTrue(handleDuring.IsT0Complete);
            Assert.IsTrue(handleDuring.IsT1Complete);
            Assert.IsTrue(!ledgerDuring.ParentScope.Host);
            Assert.AreEqual(1, duringLeaseReleases);

            // 3. After Build (Build 성공 및 S1 생성 뒤 공개 전 검증 실패)
            TrackedManagedService.ResetCounters();
            GameObject rootAfter = TrackRoot("AfterBuildRoot");
            var ledgerAfter = new ScopeGenerationLedger("AfterBuildMap");
            int externalDisposeCount = 0;
            int afterLeaseReleases = 0;
            ledgerAfter.TrackAcquiredLease("LeaseAfter", false, new PrefabLease(_catalog, _config, () => afterLeaseReleases++));
            ledgerAfter.RegisterExternalOwnershipUnit(_ => externalDisposeCount++);

            TrackedScopeEntry builtEntry = MapScopeLoader.BuildMapScope(
                ledgerAfter,
                rootAfter.transform,
                "MapHost_After",
                new IInstaller[]
                {
                    new DelegateInstaller(b => b.Register<TrackedManagedService>(Lifetime.Singleton))
                });
            TrackedManagedService createdService = builtEntry.Scope.Container.Resolve<TrackedManagedService>();
            Assert.AreEqual(1, TrackedManagedService.CreatedCount);
            Assert.IsFalse(createdService.IsDisposed);

            ShutdownCompletionHandle handleAfter = ledgerAfter.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.IsTrue(createdService.IsDisposed);
            Assert.AreEqual(1, TrackedManagedService.DisposedCount);
            Assert.AreEqual(1, externalDisposeCount);
            Assert.AreEqual(1, afterLeaseReleases);
            Assert.IsTrue(!builtEntry.Host);
            Assert.AreEqual(ScopeTeardownState.Completed, handleAfter.State);
        }

        [Test]
        public void ReentrantDispose_FromExternalUnitAndLeaseCallback_RunsEachOnceAndSharesHandle()
        {
            GameObject root = TrackRoot("ReentryRoot");
            var ledger = new ScopeGenerationLedger("ReentryMap");
            int externalDisposes = 0;
            int leaseReleases = 0;
            ShutdownCompletionHandle reentrantFromExternal = null;
            ShutdownCompletionHandle reentrantFromLease = null;

            ledger.TrackAcquiredLease("ReentryLease", false, new PrefabLease(_catalog, _config, () =>
            {
                leaseReleases++;
                reentrantFromLease = ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            }));

            ledger.RegisterExternalOwnershipUnit(_ =>
            {
                externalDisposes++;
                reentrantFromExternal = ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            });

            MapScopeLoader.BuildMapScope(
                ledger,
                root.transform,
                "MapHost_Reentry",
                ProductionInstallerFactory.CreateMapInstallers(
                    new MapStartupOptions(ledger.Generation, true, "ReentryMap"),
                    _catalog,
                    _config,
                    null));

            ShutdownCompletionHandle first = ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            ShutdownCompletionHandle second = ledger.ExecuteT0(isWholeHierarchyDestroying: false);

            Assert.AreSame(first, second);
            Assert.AreSame(first, reentrantFromExternal);
            Assert.AreSame(first, reentrantFromLease);
            Assert.AreEqual(1, externalDisposes);
            Assert.AreEqual(1, leaseReleases);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            Assert.AreEqual(ScopeTeardownState.Completed, first.State);
        }

        [Test]
        public void ErrorIsolation_PreservesFaults_CompletesIndependentCleanups_AndBlocksOverlapOpen()
        {
            GameObject root = TrackRoot("FaultRoot");
            const string mapKey = "FaultIsolatedMap";
            var ledger = new ScopeGenerationLedger(mapKey);
            int lease1Attempts = 0;
            int lease2Releases = 0;

            ledger.TrackAcquiredLease("FaultyLease", isChildLease: true, new PrefabLease(_catalog, _config, () =>
            {
                lease1Attempts++;
                throw new InvalidOperationException("SimulatedLeaseReturnError");
            }));
            ledger.TrackAcquiredLease("HealthyLease", isChildLease: false, new PrefabLease(_catalog, _config, () =>
            {
                lease2Releases++;
            }));
            ledger.RegisterExternalOwnershipUnit(_ => throw new InvalidOperationException("SimulatedExternalUnitError"));

            TrackedScopeEntry mapEntry = MapScopeLoader.BuildMapScope(
                ledger,
                root.transform,
                "MapHost_Fault",
                ProductionInstallerFactory.CreateMapInstallers(
                    new MapStartupOptions(ledger.Generation, true, mapKey),
                    _catalog,
                    _config,
                    null));
            MapSharedRegistry singleton = mapEntry.Scope.Container.Resolve<MapSharedRegistry>();

            ShutdownCompletionHandle handle = ledger.ExecuteT0(isWholeHierarchyDestroying: false);

            // 독립 정리 항목이 모두 끝까지 수행되고, 실패 원문은 덮이지 않는다.
            Assert.IsTrue(handle.IsT0Complete);
            Assert.IsTrue(handle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Faulted, handle.State);
            Assert.AreEqual(2, handle.Faults.Count);
            Assert.AreEqual(1, lease1Attempts);
            Assert.AreEqual(1, lease2Releases);
            Assert.IsTrue(singleton.IsDisposed);
            Assert.AreEqual(1, singleton.DisposeCount);

            // 미반환 실패가 남은 키는 복구 전 중복 개장을 차단한다 (§7.4).
            Assert.IsTrue(ScopeGenerationLedger.IsKeyBlockedByUnreturnedFault(mapKey));
            Assert.Throws<InvalidOperationException>(() => new ScopeGenerationLedger(mapKey));

            // 명시적 복구 해제 후에는 재개장 가능
            ScopeGenerationLedger.ClearBlockedFaultKeyForRecovery(mapKey);
            ScopeGenerationLedger.ClearBlockedFaultKeyForRecovery("FaultyLease");
            var recovered = new ScopeGenerationLedger(mapKey);
            Assert.Greater(recovered.Generation, ledger.Generation);
        }

        [Test]
        public void PendingCancellation_StaysPendingUntilLateLeaseReturnsOnce()
        {
            var ledger = new ScopeGenerationLedger("PendingCancelMap");
            var cts = new CancellationTokenSource();
            CancellationToken token = ledger.RegisterCancellationSource(cts);
            ledger.BeginPendingPrepare();

            ShutdownCompletionHandle handle = ledger.ExecuteT0(isWholeHierarchyDestroying: false);

            Assert.IsTrue(token.IsCancellationRequested);
            Assert.IsTrue(handle.IsT0Complete);
            Assert.IsFalse(handle.IsT1Complete);
            Assert.IsFalse(handle.HasFaults);
            Assert.AreEqual(ScopeTeardownState.PendingCancellation, handle.State);

            int lateReleases = 0;
            var lateLease = new PrefabLease(_catalog, _config, () => lateReleases++);
            ledger.ReturnLateLease("LateMapLease", lateLease);
            ledger.EndPendingPrepare();

            Assert.AreEqual(1, lateReleases);
            Assert.IsTrue(handle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, handle.State);
        }

        [Test]
        public void NormalT1LeaseReturnFailure_PreservesUnreturnedCount_EmitsZeroSuccess_BlocksSameKey_AndCompletesFaultedWithoutRetry()
        {
            const string mapKey = "T1LeaseFaultAuditMap";
            GameObject root = TrackRoot("T1LeaseFaultRoot");
            var ledger = new ScopeGenerationLedger(mapKey);
            var expectedError = new InvalidOperationException("SimulatedT1LeaseReturnFailure");
            int faultyAttempts = 0;
            int healthyReleases = 0;
            int faultyReleasedEvents = 0;
            int healthyReleasedEvents = 0;
            int lateSuccessEvents = 0;
            int t1CompleteEvents = 0;

            ScopeLifecycleTelemetry.OnRecord += record =>
            {
                if (record.Kind == ScopeLifecycleEventKind.LeaseReleased && record.ScopeKey == "FaultyChildLease")
                    faultyReleasedEvents++;
                else if (record.Kind == ScopeLifecycleEventKind.LeaseReleased && record.ScopeKey == "HealthyParentLease")
                    healthyReleasedEvents++;
                else if (record.Kind == ScopeLifecycleEventKind.LateLeaseReturned)
                    lateSuccessEvents++;
                else if (record.Kind == ScopeLifecycleEventKind.T1Complete)
                    t1CompleteEvents++;
            };

            TrackedLeaseEntry faultyEntry = ledger.TrackAcquiredLease("FaultyChildLease", isChildLease: true, new PrefabLease(_catalog, _config, () =>
            {
                faultyAttempts++;
                throw expectedError;
            }));
            TrackedLeaseEntry healthyEntry = ledger.TrackAcquiredLease("HealthyParentLease", isChildLease: false, new PrefabLease(_catalog, _config, () =>
            {
                healthyReleases++;
            }));

            MapScopeLoader.BuildMapScope(
                ledger,
                root.transform,
                "MapHost_T1LeaseFault",
                ProductionInstallerFactory.CreateMapInstallers(
                    new MapStartupOptions(ledger.Generation, true, mapKey),
                    _catalog,
                    _config,
                    null));

            ShutdownCompletionHandle handle = ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            ShutdownCompletionHandle duplicate = ledger.ExecuteT0(isWholeHierarchyDestroying: false);

            Assert.AreSame(handle, duplicate);
            Assert.IsTrue(handle.IsT0Complete);
            Assert.IsTrue(handle.IsT1Complete);
            Assert.IsFalse(handle.IsQuitWithoutNextFrame);
            Assert.AreEqual(ScopeTeardownState.Faulted, handle.State);
            Assert.IsTrue(handle.CompletionTask.IsCompleted);
            Assert.AreEqual(ScopeTeardownState.Faulted, handle.CompletionTask.Result);
            Assert.AreEqual(1, handle.UnreturnedLeaseCount);
            Assert.IsFalse(faultyEntry.HasReturned);
            Assert.IsTrue(faultyEntry.HasFaulted);
            Assert.AreSame(expectedError, faultyEntry.FaultException);
            Assert.IsTrue(healthyEntry.HasReturned);
            Assert.IsFalse(healthyEntry.HasFaulted);
            Assert.AreEqual(1, faultyAttempts);
            Assert.AreEqual(1, healthyReleases);
            Assert.AreEqual(0, faultyReleasedEvents);
            Assert.AreEqual(1, healthyReleasedEvents);
            Assert.AreEqual(0, lateSuccessEvents);
            Assert.AreEqual(1, t1CompleteEvents);
            Assert.AreEqual(1, handle.Faults.Count);
            Assert.AreEqual("FaultyChildLease", handle.Faults[0].ResourceId);
            Assert.AreEqual(ledger.Generation, handle.Faults[0].Generation);
            Assert.AreSame(expectedError, handle.Faults[0].Exception);
            Assert.IsTrue(ScopeGenerationLedger.IsKeyBlockedByUnreturnedFault("FaultyChildLease"));
            Assert.IsTrue(ScopeGenerationLedger.IsKeyBlockedByUnreturnedFault(mapKey));
            Assert.Throws<InvalidOperationException>(() => new ScopeGenerationLedger(mapKey));
        }

        [Test]
        public void PostCancelLateLeaseReturnFailure_StaysPendingUntilSettled_EmitsZeroLateSuccess_PreservesUnreturnedCount_AndFinishesFaulted()
        {
            const string mapKey = "LateLeaseFaultAuditMap";
            var ledger = new ScopeGenerationLedger(mapKey);
            var expectedError = new InvalidOperationException("SimulatedLateLeaseReturnFailure");
            int healthyReleases = 0;
            int lateAttempts = 0;
            int lateSuccessEvents = 0;
            int lateReleasedEvents = 0;
            int healthyReleasedEvents = 0;
            int t1CompleteEvents = 0;

            ScopeLifecycleTelemetry.OnRecord += record =>
            {
                if (record.Kind == ScopeLifecycleEventKind.LateLeaseReturned)
                    lateSuccessEvents++;
                else if (record.Kind == ScopeLifecycleEventKind.LeaseReleased && record.ScopeKey == "LateFaultyLease")
                    lateReleasedEvents++;
                else if (record.Kind == ScopeLifecycleEventKind.LeaseReleased && record.ScopeKey == "HealthyParentLease")
                    healthyReleasedEvents++;
                else if (record.Kind == ScopeLifecycleEventKind.T1Complete)
                    t1CompleteEvents++;
            };

            ledger.TrackAcquiredLease("HealthyParentLease", isChildLease: false, new PrefabLease(_catalog, _config, () => healthyReleases++));
            var cts = new CancellationTokenSource();
            CancellationToken token = ledger.RegisterCancellationSource(cts);
            ledger.BeginPendingPrepare();

            ShutdownCompletionHandle handle = ledger.ExecuteT0(isWholeHierarchyDestroying: false);

            Assert.IsTrue(token.IsCancellationRequested);
            Assert.IsTrue(handle.IsT0Complete);
            Assert.IsFalse(handle.IsT1Complete);
            Assert.IsFalse(handle.IsQuitWithoutNextFrame);
            Assert.AreEqual(ScopeTeardownState.PendingCancellation, handle.State);
            Assert.IsFalse(handle.CompletionTask.IsCompleted);
            Assert.AreEqual(1, healthyReleases);
            Assert.AreEqual(1, healthyReleasedEvents);
            Assert.AreEqual(0, t1CompleteEvents);

            var lateLease = new PrefabLease(_catalog, _config, () =>
            {
                lateAttempts++;
                throw expectedError;
            });
            ledger.ReturnLateLease("LateFaultyLease", lateLease);

            // 준비 미종료 동안은 PendingCancellation 유지, 실패분은 성공 통지 0 및 미반환 수 1 보존
            Assert.AreEqual(ScopeTeardownState.PendingCancellation, handle.State);
            Assert.IsFalse(handle.IsT1Complete);
            Assert.IsFalse(handle.CompletionTask.IsCompleted);
            Assert.AreEqual(1, handle.UnreturnedLeaseCount);
            Assert.AreEqual(0, lateSuccessEvents);
            Assert.AreEqual(0, lateReleasedEvents);

            // 준비 종결 후 유한하게 Faulted로 끝나되 미반환 수 1과 원문을 보존하며 중복 호출에도 재시도·중복 통지 0
            ledger.EndPendingPrepare();
            ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            ledger.ReturnLateLease("LateFaultyLease", lateLease);
            ledger.EndPendingPrepare();

            Assert.IsTrue(handle.IsT1Complete);
            Assert.IsFalse(handle.IsQuitWithoutNextFrame);
            Assert.AreEqual(ScopeTeardownState.Faulted, handle.State);
            Assert.IsTrue(handle.CompletionTask.IsCompleted);
            Assert.AreEqual(ScopeTeardownState.Faulted, handle.CompletionTask.Result);
            Assert.AreEqual(1, handle.UnreturnedLeaseCount);
            Assert.AreEqual(1, lateAttempts);
            Assert.AreEqual(1, healthyReleases);
            Assert.AreEqual(0, lateSuccessEvents);
            Assert.AreEqual(0, lateReleasedEvents);
            Assert.AreEqual(1, healthyReleasedEvents);
            Assert.AreEqual(1, t1CompleteEvents);
            Assert.AreEqual(1, handle.Faults.Count);
            Assert.AreEqual("LateFaultyLease", handle.Faults[0].ResourceId);
            Assert.AreEqual(ledger.Generation, handle.Faults[0].Generation);
            Assert.AreSame(expectedError, handle.Faults[0].Exception);
            Assert.IsTrue(ScopeGenerationLedger.IsKeyBlockedByUnreturnedFault("LateFaultyLease"));
            Assert.IsTrue(ScopeGenerationLedger.IsKeyBlockedByUnreturnedFault(mapKey));
            Assert.Throws<InvalidOperationException>(() => new ScopeGenerationLedger(mapKey));
        }

        [Test]
        public void PostCancelLateLeaseReturnSuccess_Contrast_EmitsLateSuccessOnce_ZeroUnreturned_AndCompletesCleanly()
        {
            const string mapKey = "LateLeaseSuccessContrastMap";
            var ledger = new ScopeGenerationLedger(mapKey);
            int healthyReleases = 0;
            int lateReleases = 0;
            int lateSuccessEvents = 0;
            int lateReleasedEvents = 0;
            int t1CompleteEvents = 0;

            ScopeLifecycleTelemetry.OnRecord += record =>
            {
                if (record.Kind == ScopeLifecycleEventKind.LateLeaseReturned)
                    lateSuccessEvents++;
                else if (record.Kind == ScopeLifecycleEventKind.LeaseReleased && record.ScopeKey == "LateHealthyLease")
                    lateReleasedEvents++;
                else if (record.Kind == ScopeLifecycleEventKind.T1Complete)
                    t1CompleteEvents++;
            };

            ledger.TrackAcquiredLease("HealthyParentLease", isChildLease: false, new PrefabLease(_catalog, _config, () => healthyReleases++));
            ledger.BeginPendingPrepare();

            ShutdownCompletionHandle handle = ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            Assert.IsFalse(handle.IsQuitWithoutNextFrame);
            Assert.AreEqual(ScopeTeardownState.PendingCancellation, handle.State);
            Assert.IsFalse(handle.CompletionTask.IsCompleted);

            var lateLease = new PrefabLease(_catalog, _config, () => lateReleases++);
            ledger.ReturnLateLease("LateHealthyLease", lateLease);
            ledger.EndPendingPrepare();
            ledger.ExecuteT0(isWholeHierarchyDestroying: false);
            ledger.EndPendingPrepare();

            Assert.IsTrue(handle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, handle.State);
            Assert.IsTrue(handle.CompletionTask.IsCompleted);
            Assert.AreEqual(ScopeTeardownState.Completed, handle.CompletionTask.Result);
            Assert.AreEqual(0, handle.UnreturnedLeaseCount);
            Assert.IsFalse(handle.HasFaults);
            Assert.AreEqual(1, healthyReleases);
            Assert.AreEqual(1, lateReleases);
            Assert.AreEqual(1, lateSuccessEvents);
            Assert.AreEqual(1, lateReleasedEvents);
            Assert.AreEqual(1, t1CompleteEvents);
            Assert.IsFalse(ScopeGenerationLedger.IsKeyBlockedByUnreturnedFault(mapKey));
        }

        [Test]
        public void ReentrantEndPendingPrepareInsideLeaseCallback_DoesNotDuplicateLeaseReturnOrT1Complete()
        {
            const string mapKey = "ReentrantLeaseCallbackMap";
            var ledger = new ScopeGenerationLedger(mapKey);
            int childReleases = 0;
            int parentReleases = 0;
            int t1CompleteEvents = 0;

            ScopeLifecycleTelemetry.OnRecord += record =>
            {
                if (record.Kind == ScopeLifecycleEventKind.T1Complete)
                    t1CompleteEvents++;
            };

            ledger.BeginPendingPrepare();
            ledger.TrackAcquiredLease("ChildLease", isChildLease: true, new PrefabLease(_catalog, _config, () =>
            {
                childReleases++;
                ledger.ExecuteT0(isWholeHierarchyDestroying: false);
                ledger.EndPendingPrepare();
            }));
            ledger.TrackAcquiredLease("ParentLease", isChildLease: false, new PrefabLease(_catalog, _config, () =>
            {
                parentReleases++;
            }));

            ShutdownCompletionHandle handle = ledger.ExecuteT0(isWholeHierarchyDestroying: false);

            Assert.IsTrue(handle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, handle.State);
            Assert.AreEqual(0, handle.UnreturnedLeaseCount);
            Assert.AreEqual(1, childReleases);
            Assert.AreEqual(1, parentReleases);
            Assert.AreEqual(1, t1CompleteEvents);
        }

        [Test]
        public void StaticArchitectureGuards_EnforceVContainerBoundary_NoFrameResolve_ArityAndBoolRules()
        {
            Assembly runtimeAssembly = typeof(RangeGame).Assembly;

            // 1. BowSimulator.Composition 외 런타임 코드에서 VContainer 타입 참조 금지 (§2.7)
            foreach (Type type in runtimeAssembly.GetTypes())
            {
                if (type.Namespace == "BowSimulator.Composition") continue;
                foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    Assert.IsFalse(
                        field.FieldType.Namespace != null && field.FieldType.Namespace.StartsWith("VContainer", StringComparison.Ordinal),
                        $"Forbidden VContainer field in {type.FullName}.{field.Name}");
                }
            }

            // 2. 프레임 경로(GameManager.Update) 내 VContainer 호출 0건 (§10) 및 GameManager 직접 new GameFlow() 금지 (§2.6)
            MethodInfo updateMethod = typeof(GameManager).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(updateMethod);
            foreach (MethodBase called in MethodCalls.Read(updateMethod))
            {
                Assert.IsFalse(
                    called.DeclaringType?.Namespace?.StartsWith("VContainer", StringComparison.Ordinal) == true,
                    $"Forbidden VContainer call in Update: {called.DeclaringType?.FullName}.{called.Name}");
            }

            foreach (Type nestedOrSelf in typeof(GameManager).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).Concat(new[] { typeof(GameManager), typeof(RangeGame) }))
            {
                foreach (MethodBase method in nestedOrSelf.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                             .Cast<MethodBase>()
                             .Concat(nestedOrSelf.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)))
                {
                    if (method.GetMethodBody() == null) continue;
                    foreach (MethodBase called in MethodCalls.Read(method))
                    {
                        Assert.IsFalse(
                            called.IsConstructor && called.DeclaringType?.Name == "GameFlow",
                            $"Direct new GameFlow() forbidden outside MapGameFlowFactory: {nestedOrSelf.Name}.{method.Name}");
                    }
                }
            }

            // 3. BowSimulator.Composition 신규 생성자·팩터리 인자 상한(<= 5) 및 bool is/has/can 규칙
            foreach (Type type in runtimeAssembly.GetTypes())
            {
                if (type.Namespace != "BowSimulator.Composition") continue;
                foreach (ConstructorInfo ctor in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    Assert.LessOrEqual(ctor.GetParameters().Length, 5, $"{type.Name} constructor exceeds 5 params");
                }
                foreach (PropertyInfo prop in type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    if (prop.PropertyType != typeof(bool)) continue;
                    Assert.IsTrue(
                        prop.Name.StartsWith("Is", StringComparison.Ordinal) ||
                        prop.Name.StartsWith("Has", StringComparison.Ordinal) ||
                        prop.Name.StartsWith("Can", StringComparison.Ordinal),
                        $"Bool property violates is/has/can rule: {type.Name}.{prop.Name}");
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using BowSimulator.Core;
using BowSimulator.Scoring;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Composition
{
    /// <summary>
    /// §2.7·§7.2 조립 순서에 따라 전용 호스트 생성→원장 등록→수동 Build→단일 GameFlow 생성→시설 게시를 수행한다.
    /// 호스트는 기존 진입점 아래에 두되 게임 실물이나 다른 스코프 호스트를 자식으로 두지 않는다.
    /// </summary>
    public static class MapScopeLoader
    {
#if UNITY_INCLUDE_TESTS
        /// <summary>테스트 한정: 생산 경로에서 역순·모듈 누락·오배선 주입 검증용 변환 훅.</summary>
        public static Func<IReadOnlyList<IInstaller>, IReadOnlyList<IInstaller>> TestMapInstallerTransform { get; set; }
#endif

        public static TrackedScopeEntry BuildMapScope(
            ScopeGenerationLedger ledger,
            Transform hostContainer,
            string scopeKey,
            IReadOnlyList<IInstaller> installers)
        {
            IReadOnlyList<IInstaller> effectiveInstallers = installers;
#if UNITY_INCLUDE_TESTS
            if (TestMapInstallerTransform != null)
            {
                effectiveInstallers = TestMapInstallerTransform(installers);
            }
#endif
            return BuildScopeInternal(ledger, hostContainer, scopeKey, explicitParent: null, effectiveInstallers);
        }

        /// <summary>
        /// 부모 MapLifetimeScope가 관리하는 MapGameFlowFactory를 통해 실제 GameFlow 1개를 생성한다.
        /// 생성된 GameFlow는 컨테이너 자동 폐기 대상이 아니며 호출 즉시 외부 원장이 단독 소유한다 (§2.6, §7.1).
        /// </summary>
        internal static GameFlow CreateSingleExternalGameFlow(TrackedScopeEntry mapEntry)
        {
            if (mapEntry == null || !mapEntry.HasScopeComponent || !mapEntry.Scope.IsBuilt)
                throw new InvalidOperationException("Parent MapLifetimeScope must be built before creating GameFlow");

            MapGameFlowFactory factory = mapEntry.Scope.Container.Resolve<MapGameFlowFactory>();
            return factory.CreateSingleFlow();
        }

#if UNITY_INCLUDE_TESTS
        public static IGameManager CreateExternalFlowForTest(
            TrackedScopeEntry mapEntry,
            out ScoreSession liveScore,
            out Func<int> readDisposeCount)
        {
            GameFlow flow = CreateSingleExternalGameFlow(mapEntry);
            liveScore = flow.LiveScore;
            readDisposeCount = () => flow.DisposeCount;
            return flow;
        }
#endif

        public static TrackedScopeEntry BuildChildScope(
            ScopeGenerationLedger ledger,
            Transform hostContainer,
            string scopeKey,
            IReadOnlyList<IInstaller> installers)
        {
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            if (ledger.ParentScope == null || !ledger.ParentScope.HasScopeComponent || !ledger.ParentScope.Scope.IsBuilt)
                throw new InvalidOperationException("Parent MapLifetimeScope must be built before opening child scope");
            if (!ledger.CanOpenChildKey(scopeKey))
                throw new InvalidOperationException("Cannot open child scope key: " + scopeKey);

            return BuildScopeInternal(
                ledger,
                hostContainer,
                scopeKey,
                explicitParent: ledger.ParentScope.Scope,
                installers);
        }

        /// <summary>자식 시설 스코프를 Build하고 개장 핸들을 검증·게시한다(조립 경계 내부에서만 Resolve 수행).</summary>
        public static TrackedScopeEntry OpenAndPublishFacilityScope(
            ScopeGenerationLedger ledger,
            Transform hostContainer,
            string scopeKey,
            IReadOnlyList<IInstaller> installers)
        {
            TrackedScopeEntry entry = BuildChildScope(ledger, hostContainer, scopeKey, installers);
            IFacilityOpeningHandle openingHandle = entry.Scope.Container.Resolve<IFacilityOpeningHandle>();
            openingHandle.Publish();
            return entry;
        }

        private static TrackedScopeEntry BuildScopeInternal(
            ScopeGenerationLedger ledger,
            Transform hostContainer,
            string scopeKey,
            ManualLifetimeScope explicitParent,
            IReadOnlyList<IInstaller> installers)
        {
            bool isChild = explicitParent != null;
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            if (string.IsNullOrEmpty(scopeKey)) throw new ArgumentException("ScopeKey required", nameof(scopeKey));
            if (installers == null) throw new ArgumentNullException(nameof(installers));
            if (ledger.IsClosingOrClosed)
                throw new InvalidOperationException("Cannot build scope on closing generation: " + scopeKey);

            long startTicks = ScopeLifecycleTelemetry.CaptureTimestamp();
            long startBytes = ScopeLifecycleTelemetry.CaptureAllocatedBytes();
            ScopeLifecycleTelemetry.Emit(
                isChild ? ScopeLifecycleEventKind.ChildOpenStart : ScopeLifecycleEventKind.RootBuildStart,
                ledger.Generation,
                scopeKey);

            // 1. 스코프 전용 빈 호스트를 기존 진입점 아래에 생성하고, AddComponent·Build 전에 즉시 외부 원장에 기록한다.
            var host = new GameObject(scopeKey);
            if (hostContainer)
            {
                host.transform.SetParent(hostContainer, false);
            }

            TrackedScopeEntry entry = ledger.TrackDedicatedHostBeforeBuild(scopeKey, isChild, host);

            // 2. 수동 Build 전용 스코프 부착 (Awake에서 자동 Build 미실행)
            ManualLifetimeScope scope = host.AddComponent<ManualLifetimeScope>();
            scope.PrepareManualBuild(
                ledger.Generation,
                scopeKey,
                explicitParent,
                _ => HandleScopeEngineDestroy(ledger, entry));
            entry.AttachScope(scope);
            scope.SetInstallers(installers);

            // 3. 명시적 수동 Build 실행. 부분 실패 시 이미 생성된 관리 객체는 호출자/원장의 Dispose가 회수한다.
            scope.Build();

            ScopeLifecycleTelemetry.Emit(
                isChild ? ScopeLifecycleEventKind.ChildOpenComplete : ScopeLifecycleEventKind.RootBuildComplete,
                ledger.Generation,
                scopeKey,
                startTicks,
                startBytes);

            return entry;
        }

        private static void HandleScopeEngineDestroy(ScopeGenerationLedger ledger, TrackedScopeEntry entry)
        {
            entry.MarkEngineDestroying();
            // 실제 씬 언로드인지 개별 호스트 강제 파괴인지 구분해 나머지 형제 호스트·루트 방치를 차단한다.
            bool isSceneUnloading = !entry.Host || !entry.Host.scene.isLoaded;
            if (!ledger.IsClosingOrClosed)
            {
                ledger.ExecuteT0(isWholeHierarchyDestroying: isSceneUnloading);
            }
        }
    }
}

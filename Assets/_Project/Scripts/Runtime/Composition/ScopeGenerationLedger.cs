using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BowSimulator.Core;
using UnityEngine;

namespace BowSimulator.Composition
{
    /// <summary>
    /// 파괴될 호스트 밖에서 세대별 호스트·스코프·외부 소유 단위·사용권·T0/T1 완료를 단일 추적하는 외부 원장.
    /// </summary>
    public sealed class ScopeGenerationLedger
    {
        private static int _nextGeneration;
        private static readonly HashSet<string> BlockedFaultKeys = new HashSet<string>(StringComparer.Ordinal);

        private readonly List<TrackedScopeEntry> _childScopes = new List<TrackedScopeEntry>(4);
        private readonly List<TrackedLeaseEntry> _leases = new List<TrackedLeaseEntry>(4);
        private readonly List<CancellationTokenSource> _cancellationSources = new List<CancellationTokenSource>(4);
        private readonly List<Transform> _trackedRoots = new List<Transform>(4);
        private readonly List<bool> _isTrackedRootOwnedForEngineReclaim = new List<bool>(4);
        private readonly List<bool> _trackedRootDestroyRequested = new List<bool>(4);
        private readonly List<int> _trackedRootDestroyRequestCounts = new List<int>(4);
        private readonly List<Component> _trackedComponents = new List<Component>(4);
        private readonly List<bool> _trackedComponentDestroyRequested = new List<bool>(4);
        private readonly List<int> _trackedComponentDestroyRequestCounts = new List<int>(4);

        private TrackedScopeEntry _parentScope;
        private Action<bool> _beforeT0Action;
        private Action<bool> _externalUnitDisposeAction;
        private ShutdownCompletionHandle _shutdownHandle;
        private int _pendingPrepareCount;
        private int _externalUnitDisposeCount;
        private int _explicitHostDestroyRequestCount;
        private int _reclaimedTargetDestroyRequestCount;
        private int _externalTargetDestroyRequestCount;
        private bool _hasStartedT0;
        private bool _hasStartedT1;
        private bool _hasFinalizedT1;
        private bool _isPendingEngineDestroyReclaim;
        private bool _isApplicationQuitting;
        private bool _isPlayModeAtT0Start;
        private bool _isDisposingCancellationSources;
        private bool _isReleasingLeases;

        public int Generation { get; }
        public string OwnerKey { get; }
        public bool IsClosingOrClosed => _hasStartedT0;
        public bool HasPendingPrepare => _pendingPrepareCount > 0;
        public int PendingPrepareCount => _pendingPrepareCount;
        public int ExternalUnitDisposeCount => _externalUnitDisposeCount;
        public ShutdownCompletionHandle ShutdownHandle => _shutdownHandle;
        public TrackedScopeEntry ParentScope => _parentScope;
        public IReadOnlyList<TrackedScopeEntry> ChildScopes => _childScopes;
        public IReadOnlyList<TrackedLeaseEntry> Leases => _leases;
#if UNITY_INCLUDE_TESTS
        public int ExplicitHostDestroyRequestCount => _explicitHostDestroyRequestCount;
        public int ReclaimedTargetDestroyRequestCount => _reclaimedTargetDestroyRequestCount;
        public int ExternalTargetDestroyRequestCount => _externalTargetDestroyRequestCount;
        public int TotalDestroyRequestCount =>
            _explicitHostDestroyRequestCount + _reclaimedTargetDestroyRequestCount + _externalTargetDestroyRequestCount;

        public int GetRuntimeRootDestroyRequestCount(Transform root)
        {
            if (ReferenceEquals(root, null)) return 0;
            for (int i = 0; i < _trackedRoots.Count; i++)
            {
                if (ReferenceEquals(_trackedRoots[i], root))
                    return _trackedRootDestroyRequestCounts[i];
            }
            return 0;
        }

        public int GetRuntimeComponentDestroyRequestCount(Component component)
        {
            if (ReferenceEquals(component, null)) return 0;
            for (int i = 0; i < _trackedComponents.Count; i++)
            {
                if (ReferenceEquals(_trackedComponents[i], component))
                    return _trackedComponentDestroyRequestCounts[i];
            }
            return 0;
        }
#endif

        public ScopeGenerationLedger(string ownerKey)
        {
            if (string.IsNullOrEmpty(ownerKey)) throw new ArgumentException("OwnerKey required", nameof(ownerKey));
            if (IsKeyBlockedByUnreturnedFault(ownerKey))
                throw new InvalidOperationException("Cannot overlap open while unreturned lease fault remains: " + ownerKey);
            OwnerKey = ownerKey;
            Generation = Interlocked.Increment(ref _nextGeneration);
        }

        public static bool IsKeyBlockedByUnreturnedFault(string key)
        {
            return !string.IsNullOrEmpty(key) && BlockedFaultKeys.Contains(key);
        }

#if UNITY_INCLUDE_TESTS
        public static void ClearBlockedFaultKeyForRecovery(string key)
        {
            if (!string.IsNullOrEmpty(key)) BlockedFaultKeys.Remove(key);
        }

        public static void ResetStaticGuardsForTests()
        {
            BlockedFaultKeys.Clear();
        }
#endif

        public bool CanOpenChildKey(string childKey)
        {
            if (_hasStartedT0) return false;
            if (string.IsNullOrEmpty(childKey)) return false;
            if (IsKeyBlockedByUnreturnedFault(childKey)) return false;
            for (int i = 0; i < _childScopes.Count; i++)
            {
                TrackedScopeEntry entry = _childScopes[i];
                if (!entry.IsDisposed && string.Equals(entry.ScopeKey, childKey, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        public CancellationToken RegisterCancellationSource(CancellationTokenSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (_hasStartedT0)
            {
                CancelSafely(source, "RegisterCancellationSource");
                return source.Token;
            }
            _cancellationSources.Add(source);
            return source.Token;
        }

        public void BeginPendingPrepare()
        {
            _pendingPrepareCount++;
        }

        public void EndPendingPrepare()
        {
            if (_pendingPrepareCount > 0) _pendingPrepareCount--;
            TryAdvanceT1AfterPendingSettled();
        }

        public void RegisterBeforeT0Hook(Action<bool> beforeT0Action)
        {
            _beforeT0Action = beforeT0Action;
        }

        /// <summary>§7.1 단일 외부 소유 단위(GameFlow + SpawnManager)를 스코프 밖에서 1회 해제 대상으로 등록한다.</summary>
        public void RegisterExternalOwnershipUnit(Action<bool> disposeExternalUnit)
        {
            if (disposeExternalUnit == null) throw new ArgumentNullException(nameof(disposeExternalUnit));
            if (_externalUnitDisposeAction != null)
                throw new InvalidOperationException("External ownership unit already registered");
            _externalUnitDisposeAction = disposeExternalUnit;
        }

        /// <summary>원장 보유 사용권에 의존하는 단순 소멸 대기 대상을 등록한다(원장이 임의로 파괴하지 않음).</summary>
        public void TrackRuntimeRoot(Transform root)
        {
            TrackRuntimeRootInternal(root, isOwnedForEngineReclaim: false);
        }

        /// <summary>엔진 파괴 후 실제 잔류 시에만 원장이 회수할 자기 소유 런타임 루트를 등록한다.</summary>
        internal void TrackOwnedRuntimeRoot(Transform root)
        {
            TrackRuntimeRootInternal(root, isOwnedForEngineReclaim: true);
        }

        private void TrackRuntimeRootInternal(Transform root, bool isOwnedForEngineReclaim)
        {
            if (!root) return;
            for (int i = 0; i < _trackedRoots.Count; i++)
            {
                if (!ReferenceEquals(_trackedRoots[i], root)) continue;
                if (isOwnedForEngineReclaim)
                {
                    _isTrackedRootOwnedForEngineReclaim[i] = true;
                }
                return;
            }

            _trackedRoots.Add(root);
            _isTrackedRootOwnedForEngineReclaim.Add(isOwnedForEngineReclaim);
            _trackedRootDestroyRequested.Add(false);
            _trackedRootDestroyRequestCounts.Add(0);
        }

        internal void TrackRuntimeComponent(Component component)
        {
            if (component && !_trackedComponents.Contains(component))
            {
                _trackedComponents.Add(component);
                _trackedComponentDestroyRequested.Add(false);
                _trackedComponentDestroyRequestCounts.Add(0);
            }
        }

        internal void MarkRuntimeRootDestroyRequested(Transform root)
        {
            _externalTargetDestroyRequestCount++;
            if (ReferenceEquals(root, null)) return;
            for (int i = 0; i < _trackedRoots.Count; i++)
            {
                if (!ReferenceEquals(_trackedRoots[i], root)) continue;
                _trackedRootDestroyRequested[i] = true;
                _trackedRootDestroyRequestCounts[i]++;
                return;
            }
        }

        internal void MarkRuntimeComponentDestroyRequested(Component component)
        {
            _externalTargetDestroyRequestCount++;
            if (ReferenceEquals(component, null)) return;
            for (int i = 0; i < _trackedComponents.Count; i++)
            {
                if (!ReferenceEquals(_trackedComponents[i], component)) continue;
                _trackedComponentDestroyRequested[i] = true;
                _trackedComponentDestroyRequestCounts[i]++;
                return;
            }
        }

        /// <summary>호스트 생성 직후, AddComponent와 Build보다 먼저 외부 원장에 등록한다 (§7.2.2).</summary>
        public TrackedScopeEntry TrackDedicatedHostBeforeBuild(string scopeKey, bool isChild, GameObject host)
        {
            if (!host) throw new ArgumentNullException(nameof(host));
            if (_hasStartedT0)
                throw new InvalidOperationException("Cannot track host after shutdown started: " + scopeKey);

            var entry = new TrackedScopeEntry(scopeKey, Generation, isChild, host);
            if (isChild)
            {
                _childScopes.Add(entry);
            }
            else
            {
                if (_parentScope != null)
                    throw new InvalidOperationException("Parent scope host already tracked");
                _parentScope = entry;
            }
            return entry;
        }

        public TrackedLeaseEntry TrackAcquiredLease(string resourceId, bool isChildLease, PrefabLease lease)
        {
            if (lease == null) throw new ArgumentNullException(nameof(lease));
            var entry = new TrackedLeaseEntry(resourceId, Generation, isChildLease, lease);
            _leases.Add(entry);
            return entry;
        }

        /// <summary>취소/종료 이후 늦게 도착한 사용권은 새 실물 생성 없이 자기 자원만 1회 반환한다.</summary>
        public void ReturnLateLease(string resourceId, PrefabLease lease)
        {
            if (lease == null) return;
            if (FindTrackedLeaseEntry(lease) != null) return;

            TrackedLeaseEntry entry = TrackAcquiredLease(resourceId, isChildLease: false, lease);
            ReleaseSingleLeaseIsolated(entry, "LateLeaseReturn");
            if (_shutdownHandle != null)
            {
                _shutdownHandle.UpdatePendingCounts(CountAliveDestroyTargets(), CountUnreturnedLeases());
            }

            if (entry.HasReturned)
            {
                ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.LateLeaseReturned, Generation, resourceId);
            }
        }

        private TrackedLeaseEntry FindTrackedLeaseEntry(PrefabLease lease)
        {
            for (int i = 0; i < _leases.Count; i++)
            {
                if (ReferenceEquals(_leases[i].Lease, lease))
                    return _leases[i];
            }
            return null;
        }

        /// <summary>
        /// 격리된 자식 스코프 단독 닫기(테스트 및 조립 경계 내부 전용; 단위 1 비개발 공개 진입점에는 미노출).
        /// 상태는 childEntry.IsDisposed 및 대상 핸들의 IsClosed로 관찰한다.
        /// </summary>
#if UNITY_INCLUDE_TESTS
        public void CloseChildScopeSync(TrackedScopeEntry childEntry, bool isEngineUnload = false)
#else
        internal void CloseChildScopeSync(TrackedScopeEntry childEntry, bool isEngineUnload = false)
#endif
        {
            if (childEntry == null || !childEntry.IsChild) return;
            if (childEntry.IsClosing || childEntry.IsDisposed) return;

            long startTicks = ScopeLifecycleTelemetry.CaptureTimestamp();
            long startBytes = ScopeLifecycleTelemetry.CaptureAllocatedBytes();
            ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.ChildCloseStart, Generation, childEntry.ScopeKey);

            childEntry.MarkClosing();
            if (isEngineUnload) childEntry.MarkEngineDestroying();
            DisposeScopeEntryIsolated(childEntry, isWholeHierarchyDestroying: isEngineUnload, "ChildClose");

            ScopeLifecycleTelemetry.Emit(
                ScopeLifecycleEventKind.ChildCloseComplete,
                Generation,
                childEntry.ScopeKey,
                startTicks,
                startBytes);
        }

        /// <summary>
        /// 전체 맵 종료의 동기 구간 T0를 시작하고 공유 완료 핸들을 반환한다.
        /// 첫 await/yield/다음 프레임 이전, 호출 반환 전에 모든 동기 정리를 마친다 (§7.3).
        /// </summary>
        public ShutdownCompletionHandle ExecuteT0(bool isWholeHierarchyDestroying, bool isApplicationQuitting = false)
        {
            if (_hasStartedT0)
            {
                if (isApplicationQuitting)
                {
                    _isApplicationQuitting = true;
                    TryMarkQuitUnresolvedIfPending();
                }
                return _shutdownHandle;
            }

            _hasStartedT0 = true;
            _isApplicationQuitting = isApplicationQuitting;
            _isPlayModeAtT0Start = Application.isPlaying;
            _shutdownHandle = new ShutdownCompletionHandle(Generation);
            _shutdownHandle.TransitionState(ScopeTeardownState.ClosingT0);

            long t0Ticks = ScopeLifecycleTelemetry.CaptureTimestamp();
            long t0Bytes = ScopeLifecycleTelemetry.CaptureAllocatedBytes();
            ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.T0Start, Generation, OwnerKey);

            // 1. 취소 콜백 실행 전 공개·Tick·입력·활성 구독을 먼저 즉시 차단한다 (§7.3.1).
            if (_beforeT0Action != null)
            {
                Action<bool> hook = _beforeT0Action;
                _beforeT0Action = null;
                RunIsolated(OwnerKey, "BeforeT0", () => hook(isWholeHierarchyDestroying));
            }

            // 2. 준비 취소 요청 (콜백 내 중첩 Dispose/CloseAsync/EndPendingPrepare 시에도 T0 완료 전 T1 진입 차단)
            CancelAllSources();

            // 3. 자식 스코프 역순 동기 종료 (이미 닫히는 자식은 중복 정리 없이 합류)
            for (int i = _childScopes.Count - 1; i >= 0; i--)
            {
                TrackedScopeEntry child = _childScopes[i];
                if (child.IsDisposed) continue;
                if (isWholeHierarchyDestroying) child.MarkEngineDestroying();
                child.MarkClosing();
                DisposeScopeEntryIsolated(child, isWholeHierarchyDestroying, "T0ChildScope");
            }

            // 4. §7.1 외부 소유 단위(GameFlow + SpawnManager + 환경 복원) 단 1회 동기 정리
            if (_externalUnitDisposeAction != null)
            {
                Action<bool> disposeExternal = _externalUnitDisposeAction;
                _externalUnitDisposeAction = null;
                _externalUnitDisposeCount++;
                RunIsolated(OwnerKey, "T0ExternalUnit", () => disposeExternal(isWholeHierarchyDestroying));
            }

            // 5. 부모 스코프 동기 종료 (자식→부모 순서)
            if (_parentScope != null && !_parentScope.IsDisposed)
            {
                if (isWholeHierarchyDestroying) _parentScope.MarkEngineDestroying();
                _parentScope.MarkClosing();
                DisposeScopeEntryIsolated(_parentScope, isWholeHierarchyDestroying, "T0ParentScope");
            }

            DisposeCancellationSources();

            _isPendingEngineDestroyReclaim = isWholeHierarchyDestroying || HasDeferredEngineDestroyEntry();

            _shutdownHandle.MarkT0Complete();
            _shutdownHandle.UpdatePendingCounts(CountAliveDestroyTargets(), CountUnreturnedLeases());
            if (_pendingPrepareCount > 0)
            {
                _shutdownHandle.TransitionState(ScopeTeardownState.PendingCancellation);
            }
            else if (HasAliveDestroyTargets())
            {
                _shutdownHandle.TransitionState(ScopeTeardownState.PendingDeferredDestroy);
            }

            ScopeLifecycleTelemetry.Emit(
                ScopeLifecycleEventKind.T0Complete,
                Generation,
                OwnerKey,
                t0Ticks,
                t0Bytes);

            StartT1IfNeeded();
            return _shutdownHandle;
        }

        private void StartT1IfNeeded()
        {
            if (_hasStartedT1) return;
            _hasStartedT1 = true;
            RunT1Async();
        }

        private async void RunT1Async()
        {
            long t1Ticks = ScopeLifecycleTelemetry.CaptureTimestamp();
            long t1Bytes = ScopeLifecycleTelemetry.CaptureAllocatedBytes();
            ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.T1Start, Generation, OwnerKey);

            // 엔진 파괴 경로로 T0 파괴 요청을 보류한 경우, 현재 프레임의 엔진 파괴 패스가 끝난 뒤 실제 생존 대상만 회수한다.
            if (_isPendingEngineDestroyReclaim)
            {
                if (Application.isPlaying && !_isApplicationQuitting && HasAliveDestroyTargets())
                {
                    await Task.Yield();
                }

                if (_hasFinalizedT1 || _shutdownHandle.IsT1Complete || _shutdownHandle.IsQuitWithoutNextFrame)
                    return;

                bool isQuitAfterEnginePass = _isApplicationQuitting || (_isPlayModeAtT0Start && !Application.isPlaying);
                if (!isQuitAfterEnginePass)
                {
                    _isPendingEngineDestroyReclaim = false;
                    ReclaimRemainingTargetsAfterEngineDestroy();
                    _shutdownHandle.UpdatePendingCounts(CountAliveDestroyTargets(), CountUnreturnedLeases());
                }
            }

            // 자식 호스트 실제 소멸 대기 (다음 프레임이 없는 앱 종료에서는 무한 대기 없이 빠져나오되 미소멸 반환을 꾸미지 않는다)
            while (HasAliveChildDestroyTargets() && Application.isPlaying && !_isApplicationQuitting)
            {
                await Task.Yield();
                if (_hasFinalizedT1 || _shutdownHandle.IsT1Complete || _shutdownHandle.IsQuitWithoutNextFrame)
                    return;
                _shutdownHandle.UpdatePendingCounts(CountAliveDestroyTargets(), CountUnreturnedLeases());
            }
            if (_hasFinalizedT1 || _shutdownHandle.IsT1Complete || _shutdownHandle.IsQuitWithoutNextFrame)
                return;
            if (!HasAliveChildDestroyTargets())
            {
                ReleaseLeasesByKind(isChildLease: true);
            }

            // 부모 호스트 및 런타임 루트 실제 소멸 대기
            while (HasAliveParentDestroyTargets() && Application.isPlaying && !_isApplicationQuitting)
            {
                await Task.Yield();
                if (_hasFinalizedT1 || _shutdownHandle.IsT1Complete || _shutdownHandle.IsQuitWithoutNextFrame)
                    return;
                _shutdownHandle.UpdatePendingCounts(CountAliveDestroyTargets(), CountUnreturnedLeases());
            }
            if (_hasFinalizedT1 || _shutdownHandle.IsT1Complete || _shutdownHandle.IsQuitWithoutNextFrame)
                return;
            if (!HasAliveParentDestroyTargets())
            {
                ReleaseLeasesByKind(isChildLease: false);
            }

            int aliveTargets = CountAliveDestroyTargets();
            int unreturnedLeases = CountUnreturnedLeases();
            int unsettledLeases = CountUnsettledLeases();
            _shutdownHandle.UpdatePendingCounts(aliveTargets, unreturnedLeases);

            // 실제 앱 종료 또는 PlayMode 이탈로 다음 프레임이 없는 경우만 미결로 기록하고, EditMode는 앱 종료로 오인하지 않는다 (§7.4).
            bool isQuitWithoutNextFrame = _isApplicationQuitting || (_isPlayModeAtT0Start && !Application.isPlaying);
            if (isQuitWithoutNextFrame)
            {
                if (aliveTargets > 0 || unsettledLeases > 0 || _pendingPrepareCount > 0)
                {
                    _shutdownHandle.MarkQuitUnresolved(ResolveQuitUnresolvedState(), aliveTargets, unreturnedLeases);
                    return;
                }
            }

            if (_pendingPrepareCount > 0)
            {
                _shutdownHandle.TransitionState(ScopeTeardownState.PendingCancellation);
                return;
            }

            if (aliveTargets == 0 && unsettledLeases == 0)
            {
                FinalizeT1(t1Ticks, t1Bytes);
            }
        }

        private void TryMarkQuitUnresolvedIfPending()
        {
            if (_shutdownHandle == null || _shutdownHandle.IsT1Complete || _shutdownHandle.IsQuitWithoutNextFrame)
                return;

            int aliveTargets = CountAliveDestroyTargets();
            int unsettledLeases = CountUnsettledLeases();
            if (aliveTargets == 0 && _pendingPrepareCount == 0 && unsettledLeases == 0)
                return;

            _shutdownHandle.MarkQuitUnresolved(ResolveQuitUnresolvedState(), aliveTargets, CountUnreturnedLeases());
        }

        private ScopeTeardownState ResolveQuitUnresolvedState()
        {
            if (_shutdownHandle.HasFaults)
                return ScopeTeardownState.Faulted;
            return _pendingPrepareCount > 0
                ? ScopeTeardownState.PendingCancellation
                : ScopeTeardownState.PendingDeferredDestroy;
        }

        private void TryAdvanceT1AfterPendingSettled()
        {
            // T0 완료·T1 시작 전이거나 이미 종결·앱종료 미결·사용권 반환 진행 중이면 조기 진입하지 않는다.
            if (!_hasStartedT0 ||
                _shutdownHandle == null ||
                !_shutdownHandle.IsT0Complete ||
                !_hasStartedT1 ||
                _isPendingEngineDestroyReclaim ||
                _hasFinalizedT1 ||
                _shutdownHandle.IsT1Complete ||
                _shutdownHandle.IsQuitWithoutNextFrame ||
                _isReleasingLeases)
            {
                return;
            }

            if (_pendingPrepareCount > 0) return;

            if (!HasAliveChildDestroyTargets())
            {
                ReleaseLeasesByKind(isChildLease: true);
            }

            if (!HasAliveParentDestroyTargets())
            {
                ReleaseLeasesByKind(isChildLease: false);
            }

            int aliveTargets = CountAliveDestroyTargets();
            int unreturnedLeases = CountUnreturnedLeases();
            int unsettledLeases = CountUnsettledLeases();
            _shutdownHandle.UpdatePendingCounts(aliveTargets, unreturnedLeases);

            if (aliveTargets == 0 && unsettledLeases == 0)
            {
                FinalizeT1(0L, 0L);
            }
        }

        private void FinalizeT1(long t1Ticks, long t1Bytes)
        {
            if (_hasFinalizedT1 || _shutdownHandle == null || _shutdownHandle.IsT1Complete || _shutdownHandle.IsQuitWithoutNextFrame)
                return;
            _hasFinalizedT1 = true;

            int aliveTargets = CountAliveDestroyTargets();
            int unreturnedLeases = CountUnreturnedLeases();
            ScopeTeardownState finalState = (_shutdownHandle.HasFaults || unreturnedLeases > 0)
                ? ScopeTeardownState.Faulted
                : ScopeTeardownState.Completed;
            _shutdownHandle.MarkT1Finished(finalState, aliveTargets, unreturnedLeases);
            ScopeLifecycleTelemetry.Emit(
                ScopeLifecycleEventKind.T1Complete,
                Generation,
                OwnerKey,
                t1Ticks,
                t1Bytes);
        }

        private void ReleaseLeasesByKind(bool isChildLease)
        {
            if (_isReleasingLeases) return;
            _isReleasingLeases = true;
            try
            {
                for (int i = 0; i < _leases.Count; i++)
                {
                    TrackedLeaseEntry entry = _leases[i];
                    if (entry.IsChildLease != isChildLease) continue;
                    if (entry.HasAttemptedReturn || entry.HasReturned || entry.HasFaulted) continue;
                    ReleaseSingleLeaseIsolated(entry, isChildLease ? "T1ChildLeaseReturn" : "T1ParentLeaseReturn");
                }
            }
            finally
            {
                _isReleasingLeases = false;
            }
        }

        private void ReleaseSingleLeaseIsolated(TrackedLeaseEntry entry, string stage)
        {
            if (entry.HasAttemptedReturn || entry.HasReturned || entry.HasFaulted) return;
            entry.MarkReturnAttempted();
            try
            {
                entry.Lease.Dispose();
                entry.MarkReturned();
                ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.LeaseReleased, Generation, entry.ResourceId);
            }
            catch (Exception error)
            {
                entry.MarkFaulted(error);
                BlockedFaultKeys.Add(entry.ResourceId);
                BlockedFaultKeys.Add(OwnerKey);
                RecordFault(entry.ResourceId, stage, error);
            }
        }

        private void DisposeScopeEntryIsolated(TrackedScopeEntry entry, bool isWholeHierarchyDestroying, string stage)
        {
            if (entry.IsDisposed) return;
            entry.MarkDisposed();

            bool isThisEntryDestroyingByEngine = isWholeHierarchyDestroying || entry.IsEngineDestroying ||
                (entry.HasScopeComponent && entry.Scope.IsEngineDestroying);

            RunIsolated(entry.ScopeKey, stage, () =>
            {
                if (entry.HasScopeComponent)
                {
                    if (isThisEntryDestroyingByEngine)
                    {
                        entry.Scope.DisposeScopeOnly();
                    }
                    else
                    {
                        entry.MarkHostDestroyRequested();
                        _explicitHostDestroyRequestCount++;
                        entry.Scope.DisposeScopeAndDestroyHost();
                    }
                }
                else if (entry.Host && !isThisEntryDestroyingByEngine)
                {
                    // 호스트만 확보하고 스코프 컴포넌트를 붙이지 못한 경우만 원장이 직접 파괴한다 (§7.2.4).
                    entry.MarkHostDestroyRequested();
                    _explicitHostDestroyRequestCount++;
                    if (Application.isPlaying)
                    {
                        UnityEngine.Object.Destroy(entry.Host);
                    }
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(entry.Host);
                    }
                }
            });
        }

        private bool HasDeferredEngineDestroyEntry()
        {
            for (int i = 0; i < _childScopes.Count; i++)
            {
                TrackedScopeEntry child = _childScopes[i];
                if (child.IsEngineDestroying && !child.HasRequestedHostDestroy && child.Host) return true;
            }
            if (_parentScope != null && _parentScope.IsEngineDestroying && !_parentScope.HasRequestedHostDestroy && _parentScope.Host)
                return true;
            return false;
        }

        private void ReclaimRemainingTargetsAfterEngineDestroy()
        {
            for (int i = _childScopes.Count - 1; i >= 0; i--)
            {
                ReclaimSurvivingScopeHost(_childScopes[i]);
            }

            if (_parentScope != null)
            {
                ReclaimSurvivingScopeHost(_parentScope);
            }

            for (int i = 0; i < _trackedComponents.Count; i++)
            {
                if (_trackedComponentDestroyRequested[i]) continue;
                Component component = _trackedComponents[i];
                if (!component || !component.gameObject || !component.gameObject.scene.isLoaded) continue;
                _trackedComponentDestroyRequested[i] = true;
                _trackedComponentDestroyRequestCounts[i]++;
                _reclaimedTargetDestroyRequestCount++;
                RunIsolated(OwnerKey, "T1ReclaimComponent", () => UnityEngine.Object.Destroy(component));
            }

            for (int i = 0; i < _trackedRoots.Count; i++)
            {
                if (!_isTrackedRootOwnedForEngineReclaim[i] || _trackedRootDestroyRequested[i]) continue;
                Transform root = _trackedRoots[i];
                if (!root || !root.gameObject.scene.isLoaded) continue;
                _trackedRootDestroyRequested[i] = true;
                _trackedRootDestroyRequestCounts[i]++;
                _reclaimedTargetDestroyRequestCount++;
                RunIsolated(OwnerKey, "T1ReclaimRoot", () => UnityEngine.Object.Destroy(root.gameObject));
            }
        }

        private void ReclaimSurvivingScopeHost(TrackedScopeEntry entry)
        {
            if (entry == null || entry.HasRequestedHostDestroy) return;
            if (!entry.Host || !entry.Host.scene.isLoaded) return;
            entry.MarkHostDestroyRequested();
            _reclaimedTargetDestroyRequestCount++;
            RunIsolated(entry.ScopeKey, "T1ReclaimHost", () => UnityEngine.Object.Destroy(entry.Host));
        }

        private bool HasAliveDestroyTargets()
        {
            return HasAliveChildDestroyTargets() || HasAliveParentDestroyTargets();
        }

        private bool HasAliveChildDestroyTargets()
        {
            for (int i = 0; i < _childScopes.Count; i++)
            {
                if (_childScopes[i].Host) return true;
            }
            return false;
        }

        private bool HasAliveParentDestroyTargets()
        {
            if (_parentScope != null && _parentScope.Host) return true;
            for (int i = 0; i < _trackedRoots.Count; i++)
            {
                if (_trackedRoots[i]) return true;
            }
            for (int i = 0; i < _trackedComponents.Count; i++)
            {
                if (_trackedComponents[i]) return true;
            }
            return false;
        }

        private int CountAliveDestroyTargets()
        {
            int count = 0;
            for (int i = 0; i < _childScopes.Count; i++)
            {
                if (_childScopes[i].Host) count++;
            }
            if (_parentScope != null && _parentScope.Host) count++;
            for (int i = 0; i < _trackedRoots.Count; i++)
            {
                if (_trackedRoots[i]) count++;
            }
            for (int i = 0; i < _trackedComponents.Count; i++)
            {
                if (_trackedComponents[i]) count++;
            }
            return count;
        }

        private int CountUnreturnedLeases()
        {
            int count = 0;
            for (int i = 0; i < _leases.Count; i++)
            {
                if (!_leases[i].HasReturned) count++;
            }
            return count;
        }

        private int CountUnsettledLeases()
        {
            int count = 0;
            for (int i = 0; i < _leases.Count; i++)
            {
                if (!_leases[i].IsSettled) count++;
            }
            return count;
        }

        private void CancelAllSources()
        {
            for (int i = 0; i < _cancellationSources.Count; i++)
            {
                CancelSafely(_cancellationSources[i], "T0Cancel");
            }
        }

        private void CancelSafely(CancellationTokenSource source, string stage)
        {
            if (source == null) return;
            RunIsolated(OwnerKey, stage, () =>
            {
                if (!source.IsCancellationRequested) source.Cancel();
            });
        }

        private void DisposeCancellationSources()
        {
            if (_isDisposingCancellationSources) return;
            _isDisposingCancellationSources = true;
            for (int i = 0; i < _cancellationSources.Count; i++)
            {
                CancellationTokenSource source = _cancellationSources[i];
                RunIsolated(OwnerKey, "T0DisposeCts", () => source.Dispose());
            }
            _cancellationSources.Clear();
        }

        public void RecordFault(string resourceId, string stage, Exception error)
        {
            if (error == null) return;
            var fault = new ScopeTeardownFault(resourceId, Generation, stage, error);
            if (_shutdownHandle != null)
            {
                _shutdownHandle.AddFault(fault);
            }
            else
            {
                ScopeLifecycleTelemetry.EmitFault(fault);
            }
        }

        private void RunIsolated(string resourceId, string stage, Action action)
        {
            try
            {
                action();
            }
            catch (Exception error)
            {
                RecordFault(resourceId, stage, error);
            }
        }
    }
}

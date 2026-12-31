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

        private TrackedScopeEntry _parentScope;
        private Action<bool> _beforeT0Action;
        private Action<bool> _externalUnitDisposeAction;
        private ShutdownCompletionHandle _shutdownHandle;
        private int _pendingPrepareCount;
        private int _externalUnitDisposeCount;
        private bool _hasStartedT0;
        private bool _hasStartedT1;
        private bool _isDisposingCancellationSources;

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

        public static void ClearBlockedFaultKeyForRecovery(string key)
        {
            if (!string.IsNullOrEmpty(key)) BlockedFaultKeys.Remove(key);
        }

        public static void ResetStaticGuardsForTests()
        {
            BlockedFaultKeys.Clear();
        }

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

        public void TrackRuntimeRoot(Transform root)
        {
            if (root && !_trackedRoots.Contains(root))
                _trackedRoots.Add(root);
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
            var entry = TrackAcquiredLease(resourceId, isChildLease: false, lease);
            ReleaseSingleLeaseIsolated(entry, "LateLeaseReturn");
            ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.LateLeaseReturned, Generation, resourceId);
        }

        /// <summary>격리된 자식 스코프 단독 닫기(테스트 및 단위 2 이후용. 단위 1 게임 진입점에는 미노출).</summary>
        public bool CloseChildScopeSync(TrackedScopeEntry childEntry, bool isEngineUnload = false)
        {
            if (childEntry == null || !childEntry.IsChild) return false;
            if (childEntry.IsClosing || childEntry.IsDisposed) return false;

            long startTicks = ScopeLifecycleTelemetry.CaptureTimestamp();
            long startBytes = ScopeLifecycleTelemetry.CaptureAllocatedBytes();
            ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.ChildCloseStart, Generation, childEntry.ScopeKey);

            childEntry.MarkClosing();
            if (isEngineUnload) childEntry.MarkEngineDestroying();
            DisposeScopeEntryIsolated(childEntry, isEngineUnload, "ChildClose");

            ScopeLifecycleTelemetry.Emit(
                ScopeLifecycleEventKind.ChildCloseComplete,
                Generation,
                childEntry.ScopeKey,
                startTicks,
                startBytes);
            return true;
        }

        /// <summary>
        /// 전체 맵 종료의 동기 구간 T0를 시작하고 공유 완료 핸들을 반환한다.
        /// 첫 await/yield/다음 프레임 이전, 호출 반환 전에 모든 동기 정리를 마친다 (§7.3).
        /// </summary>
        public ShutdownCompletionHandle ExecuteT0(bool isEngineUnload)
        {
            if (_hasStartedT0)
            {
                return _shutdownHandle;
            }

            _hasStartedT0 = true;
            _shutdownHandle = new ShutdownCompletionHandle(Generation);
            _shutdownHandle.TransitionState(ScopeTeardownState.ClosingT0);

            long t0Ticks = ScopeLifecycleTelemetry.CaptureTimestamp();
            long t0Bytes = ScopeLifecycleTelemetry.CaptureAllocatedBytes();
            ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.T0Start, Generation, OwnerKey);

            // 1. 준비 취소 요청 및 진입점 출력/구독 즉시 차단
            CancelAllSources();
            if (_beforeT0Action != null)
            {
                Action<bool> hook = _beforeT0Action;
                _beforeT0Action = null;
                RunIsolated(OwnerKey, "BeforeT0", () => hook(isEngineUnload));
            }

            // 2. 자식 스코프 역순 동기 종료 (이미 닫히는 자식은 중복 정리 없이 합류)
            for (int i = _childScopes.Count - 1; i >= 0; i--)
            {
                TrackedScopeEntry child = _childScopes[i];
                if (child.IsDisposed) continue;
                if (isEngineUnload) child.MarkEngineDestroying();
                child.MarkClosing();
                DisposeScopeEntryIsolated(child, isEngineUnload, "T0ChildScope");
            }

            // 3. §7.1 외부 소유 단위(GameFlow + SpawnManager + 환경 복원) 단 1회 동기 정리
            if (_externalUnitDisposeAction != null)
            {
                Action<bool> disposeExternal = _externalUnitDisposeAction;
                _externalUnitDisposeAction = null;
                _externalUnitDisposeCount++;
                RunIsolated(OwnerKey, "T0ExternalUnit", () => disposeExternal(isEngineUnload));
            }

            // 4. 부모 스코프 동기 종료 (자식→부모 순서)
            if (_parentScope != null && !_parentScope.IsDisposed)
            {
                if (isEngineUnload) _parentScope.MarkEngineDestroying();
                _parentScope.MarkClosing();
                DisposeScopeEntryIsolated(_parentScope, isEngineUnload, "T0ParentScope");
            }

            DisposeCancellationSources();

            _shutdownHandle.MarkT0Complete();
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

            // 자식 호스트 소멸 확인 후 자식 사용권 선반환
            while (HasAliveChildDestroyTargets() && Application.isPlaying)
            {
                await Task.Yield();
            }
            ReleaseLeasesByKind(isChildLease: true);

            // 부모 호스트 및 런타임 루트 소멸 확인 후 공용 사용권 최종 반환
            while (HasAliveParentDestroyTargets() && Application.isPlaying)
            {
                await Task.Yield();
            }
            ReleaseLeasesByKind(isChildLease: false);

            if (_pendingPrepareCount > 0)
            {
                _shutdownHandle.TransitionState(ScopeTeardownState.PendingCancellation);
                return;
            }

            FinalizeT1(t1Ticks, t1Bytes);
        }

        private void TryAdvanceT1AfterPendingSettled()
        {
            if (!_hasStartedT0 || _shutdownHandle == null || _shutdownHandle.IsT1Complete) return;
            if (_pendingPrepareCount > 0) return;

            // T1이 이미 파괴 대기를 끝내고 취소 미확정 상태에서 대기 중이었다면 최종 완료 처리
            if (!HasAliveChildDestroyTargets() && !HasAliveParentDestroyTargets())
            {
                ReleaseLeasesByKind(isChildLease: true);
                ReleaseLeasesByKind(isChildLease: false);
                FinalizeT1(0L, 0L);
            }
        }

        private void FinalizeT1(long t1Ticks, long t1Bytes)
        {
            ScopeTeardownState finalState = _shutdownHandle.HasFaults
                ? ScopeTeardownState.Faulted
                : ScopeTeardownState.Completed;
            _shutdownHandle.MarkT1Finished(finalState);
            ScopeLifecycleTelemetry.Emit(
                ScopeLifecycleEventKind.T1Complete,
                Generation,
                OwnerKey,
                t1Ticks,
                t1Bytes);
        }

        private void ReleaseLeasesByKind(bool isChildLease)
        {
            for (int i = 0; i < _leases.Count; i++)
            {
                TrackedLeaseEntry entry = _leases[i];
                if (entry.IsChildLease != isChildLease) continue;
                if (entry.HasReturned || entry.HasFaulted) continue;
                ReleaseSingleLeaseIsolated(entry, isChildLease ? "T1ChildLeaseReturn" : "T1ParentLeaseReturn");
            }
        }

        private void ReleaseSingleLeaseIsolated(TrackedLeaseEntry entry, string stage)
        {
            if (entry.HasReturned || entry.HasFaulted) return;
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

        private void DisposeScopeEntryIsolated(TrackedScopeEntry entry, bool isEngineUnload, string stage)
        {
            if (entry.IsDisposed) return;
            entry.MarkDisposed();

            bool isDestroyingByEngine = isEngineUnload || entry.IsEngineDestroying ||
                (entry.HasScopeComponent && entry.Scope.IsEngineDestroying);

            RunIsolated(entry.ScopeKey, stage, () =>
            {
                if (entry.HasScopeComponent)
                {
                    if (isDestroyingByEngine)
                    {
                        entry.Scope.DisposeScopeOnly();
                    }
                    else
                    {
                        entry.Scope.DisposeScopeAndDestroyHost();
                    }
                }
                else if (entry.Host && !isDestroyingByEngine)
                {
                    // 호스트만 확보하고 스코프 컴포넌트를 붙이지 못한 경우만 원장이 직접 파괴한다 (§7.2.4).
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
            return false;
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

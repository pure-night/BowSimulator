using System.Collections.Generic;
using System.Threading.Tasks;

namespace BowSimulator.Composition
{
    /// <summary>
    /// Dispose / CloseAsync / OnDestroy / OnApplicationQuit / 실패 복구가 공유하는 단일 세대 종료 완료 핸들.
    /// 재진입 호출은 동일 핸들을 관찰하며 이중 논리 정리를 실행하지 않는다.
    /// </summary>
    public sealed class ShutdownCompletionHandle
    {
        private readonly TaskCompletionSource<ScopeTeardownState> _t1Completion =
            new TaskCompletionSource<ScopeTeardownState>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly List<ScopeTeardownFault> _faults = new List<ScopeTeardownFault>(4);

        public int Generation { get; }
        public bool IsT0Complete { get; private set; }
        public bool IsT1Complete { get; private set; }
        public bool IsQuitWithoutNextFrame { get; private set; }
        public ScopeTeardownState State { get; private set; } = ScopeTeardownState.Active;
        public IReadOnlyList<ScopeTeardownFault> Faults => _faults;
        public bool HasFaults => _faults.Count > 0;
        public bool HasUnresolvedPending =>
            State == ScopeTeardownState.PendingCancellation ||
            State == ScopeTeardownState.PendingDeferredDestroy;
        public int AliveTrackedTargetCount { get; private set; }
        public int UnreturnedLeaseCount { get; private set; }
        public Task<ScopeTeardownState> CompletionTask => _t1Completion.Task;

        public ShutdownCompletionHandle(int generation)
        {
            Generation = generation;
        }

        internal void TransitionState(ScopeTeardownState nextState)
        {
            State = nextState;
        }

        internal void UpdatePendingCounts(int aliveTargetCount, int unreturnedLeaseCount)
        {
            AliveTrackedTargetCount = aliveTargetCount;
            UnreturnedLeaseCount = unreturnedLeaseCount;
        }

        internal void MarkT0Complete()
        {
            IsT0Complete = true;
        }

        internal void AddFault(ScopeTeardownFault fault)
        {
            _faults.Add(fault);
            ScopeLifecycleTelemetry.EmitFault(fault);
        }

        /// <summary>다음 프레임이 없는 앱 종료 시 실물이 아직 살아있으면 반환 완료를 꾸미지 않고 미결 상태로 기록한다 (§7.4).</summary>
        internal void MarkQuitUnresolved(ScopeTeardownState unresolvedState, int aliveTargetCount, int unreturnedLeaseCount)
        {
            if (IsT1Complete || IsQuitWithoutNextFrame) return;
            IsQuitWithoutNextFrame = true;
            AliveTrackedTargetCount = aliveTargetCount;
            UnreturnedLeaseCount = unreturnedLeaseCount;
            State = unresolvedState;
            _t1Completion.TrySetResult(unresolvedState);
        }

        internal void MarkT1Finished(ScopeTeardownState finalState, int aliveTargetCount, int unreturnedLeaseCount)
        {
            if (IsT1Complete || IsQuitWithoutNextFrame) return;
            IsT1Complete = true;
            AliveTrackedTargetCount = aliveTargetCount;
            UnreturnedLeaseCount = unreturnedLeaseCount;
            State = finalState;
            _t1Completion.TrySetResult(finalState);
        }
    }
}

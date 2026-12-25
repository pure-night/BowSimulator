namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 박힌 화살 뽑기 취소·이탈 처리 결과 (§2.3 H13, H23, §4.6).
    /// </summary>
    public readonly struct FieldArrowPullCancelResult
    {
        public bool WasCancelled { get; }
        public int ArrowId { get; }
        public FieldArrowPullCancelReason Reason { get; }

        /// <summary>true이면 손 상태를 새 누름 대기(H23)로 전환해야 한다.</summary>
        public bool RequiresFreshPress { get; }

        /// <summary>
        /// 원래 순서로 복귀한 즉시 60발 상한을 초과해 이 화살 자신이 바로 0.3초 페이드 제거에 들어갔는지 여부.
        /// </summary>
        public bool WasEvictedImmediately { get; }

        public FieldArrowPullCancelResult(
            bool wasCancelled,
            int arrowId,
            FieldArrowPullCancelReason reason,
            bool requiresFreshPress,
            bool wasEvictedImmediately)
        {
            WasCancelled = wasCancelled;
            ArrowId = arrowId;
            Reason = reason;
            RequiresFreshPress = requiresFreshPress;
            WasEvictedImmediately = wasEvictedImmediately;
        }
    }
}

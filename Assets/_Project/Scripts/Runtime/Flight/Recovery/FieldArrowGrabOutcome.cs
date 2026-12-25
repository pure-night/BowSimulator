namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 현장 화살 쥐기 시도(<see cref="FieldArrowManager.TryBeginGrab"/>)의 결과.
    /// </summary>
    public enum FieldArrowGrabOutcome
    {
        /// <summary>사라지는 중이거나 이미 쥔 화살 또는 미존재 ID 등으로 쥐기가 거부됨.</summary>
        Rejected = 0,

        /// <summary>박힌 화살을 잡아 뽑기 상태로 진입함.</summary>
        StartedPullOut = 1,

        /// <summary>떨어진 화살을 즉시 회수해 재사용 가능한 손 보유 상태로 전환함.</summary>
        RecoveredImmediately = 2
    }
}

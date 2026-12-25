namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 박힌 화살 뽑기가 중단·취소된 사유 (§2.3 H13, H23, §4.6).
    /// </summary>
    public enum FieldArrowPullCancelReason
    {
        /// <summary>다 뽑기 전에 손을 놓음 (H13: 빈손 복귀).</summary>
        ReleasedBeforeComplete = 0,

        /// <summary>뽑는 방향이 아닌 쪽으로 30cm 초과 이탈 (H23: 새 누름 대기).</summary>
        LateralDeviationExceeded = 1,

        /// <summary>텔레포트 시작 (H23: 새 누름 대기).</summary>
        TeleportStarted = 2,

        /// <summary>안전 잠금 시작 (H23: 새 누름 대기).</summary>
        SafetyLockStarted = 3,

        /// <summary>외부 요청으로 강제 취소됨.</summary>
        ExternalCancel = 4
    }
}

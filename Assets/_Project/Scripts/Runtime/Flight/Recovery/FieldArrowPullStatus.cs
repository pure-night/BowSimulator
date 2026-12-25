namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 박힌 화살 뽑기 진행 갱신(<see cref="FieldArrowManager.UpdateEmbeddedPull"/>) 결과.
    /// </summary>
    public enum FieldArrowPullStatus
    {
        /// <summary>해당 ID가 박힌 화살 뽑기 상태가 아님.</summary>
        NotGrabbed = 0,

        /// <summary>뽑기 진행 중 (화살이 뽑는 방향으로만 따라 나옴).</summary>
        InProgress = 1,

        /// <summary>필요한 뽑기 거리에 도달해 회수·초기화 완료.</summary>
        Completed = 2,

        /// <summary>뽑는 방향 외 30cm 초과 이탈로 뽑기가 취소되어 원래 깊이로 복귀 (H23: 손은 새 누름 대기).</summary>
        CancelledRequiresFreshPress = 3
    }
}

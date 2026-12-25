namespace BowSimulator.Flight
{
    /// <summary>
    /// 화살 비행이 종료된 사유.
    /// </summary>
    public enum ArrowFlightEndReason
    {
        /// <summary>표면에 박혀 종료됨 (현장 60발 카운트 대상).</summary>
        Embedded = 0,

        /// <summary>에너지 부족 또는 튕김 한계로 떨어짐 상태로 전환됨 (현장 60발 카운트 대상).</summary>
        Dropped = 1,

        /// <summary>사격장 구역 경계를 벗어나 제거 대상이 됨 (현장 60발 미포함).</summary>
        OutOfBounds = 2,

        /// <summary>최대 비행 시간(기본 12초)을 초과해 제거 대상이 됨 (현장 60발 미포함).</summary>
        MaxFlightTimeExceeded = 3,

        /// <summary>외부 호출로 비행이 강제 취소됨.</summary>
        Cancelled = 4
    }
}

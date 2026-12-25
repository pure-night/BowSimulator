namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 화살이 현장 관리 대상에서 최종 제거된 사유 (§4.2.5, §4.6, B7).
    /// </summary>
    public enum FieldArrowRemovalReason
    {
        /// <summary>60발 제한 초과로 가장 오래된 1발이 0.3초 페이드 후 제거됨.</summary>
        FieldLimitEvicted = 0,

        /// <summary>사격장 구역 경계를 벗어나 제거됨.</summary>
        OutOfBounds = 1,

        /// <summary>최대 비행 시간(12초) 초과로 제거됨.</summary>
        MaxFlightTimeExceeded = 2,

        /// <summary>화살통으로 되돌려 넣어 제거됨.</summary>
        ReturnedToQuiver = 3,

        /// <summary>외부 호출로 강제 제거됨.</summary>
        Cancelled = 4
    }
}

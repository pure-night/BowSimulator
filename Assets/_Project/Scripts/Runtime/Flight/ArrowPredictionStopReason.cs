namespace BowSimulator.Flight
{
    /// <summary>
    /// 궤적·예상 착탄점 예측이 종료된 사유 (§4.3).
    /// </summary>
    public enum ArrowPredictionStopReason
    {
        /// <summary>첫 충돌 지점에 도달함.</summary>
        FirstHit = 0,

        /// <summary>사격장 구역 경계를 벗어남.</summary>
        OutOfBounds = 1,

        /// <summary>최대 예측 시간(기본 3초)에 도달함.</summary>
        MaxTimeReached = 2
    }
}

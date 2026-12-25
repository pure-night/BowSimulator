namespace BowSimulator.Flight
{
    /// <summary>
    /// 화살 비행 컴포넌트 및 시뮬레이션의 현재 상태.
    /// </summary>
    public enum ArrowFlightState
    {
        /// <summary>발사 전 또는 회수·초기화 후 대기 상태.</summary>
        Idle = 0,

        /// <summary>탄도 시뮬레이션으로 비행 중인 상태.</summary>
        Flying = 1,

        /// <summary>표면에 박혀 정지한 상태.</summary>
        Embedded = 2,

        /// <summary>충돌 후 떨어짐 상태로 전환된 상태.</summary>
        Dropped = 3,

        /// <summary>사격장 구역 이탈로 종료된 상태.</summary>
        EndedOutOfBounds = 4,

        /// <summary>최대 비행 시간 초과로 종료된 상태.</summary>
        EndedTimeout = 5
    }
}

using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 화살 비행 종료 시(박힘·낙하·구역 이탈·시간 초과·취소) 외부 시스템에 전달하는 불변 종료 통지 데이터.
    /// </summary>
    public readonly struct ArrowFlightEndInfo
    {
        public ArrowFlightEndReason EndReason { get; }
        public Vector3 FinalTipPosition { get; }
        public Vector3 FinalDirection { get; }
        public Vector3 FinalVelocity { get; }

        /// <summary>
        /// <see cref="ArrowFlightEndReason.Dropped"/>일 때 표면 바깥으로 주어지는 초기 이탈 속도(기본 0.3m/s).
        /// 그 외 사유에서는 Vector3.zero이다.
        /// </summary>
        public Vector3 DropInitialVelocity { get; }

        public float TotalFlightTime { get; }
        public int TotalImpactCount { get; }
        public bool HasFirstImpact { get; }
        public ArrowImpactInfo FirstImpact { get; }
        public bool HasLastImpact { get; }
        public ArrowImpactInfo LastImpact { get; }

        /// <summary>
        /// 현장 60발 제한에 포함되는지 여부 (§4.2.5, §4.6).
        /// 박힘·떨어짐은 true, 구역 이탈·12초 초과·취소는 false이다.
        /// </summary>
        public bool ShouldCountTowardFieldLimit =>
            EndReason == ArrowFlightEndReason.Embedded || EndReason == ArrowFlightEndReason.Dropped;

        public ArrowFlightEndInfo(
            ArrowFlightEndReason endReason,
            Vector3 finalTipPosition,
            Vector3 finalDirection,
            Vector3 finalVelocity,
            Vector3 dropInitialVelocity,
            float totalFlightTime,
            int totalImpactCount,
            bool hasFirstImpact,
            ArrowImpactInfo firstImpact,
            bool hasLastImpact,
            ArrowImpactInfo lastImpact)
        {
            EndReason = endReason;
            FinalTipPosition = finalTipPosition;
            FinalDirection = finalDirection;
            FinalVelocity = finalVelocity;
            DropInitialVelocity = dropInitialVelocity;
            TotalFlightTime = totalFlightTime;
            TotalImpactCount = totalImpactCount;
            HasFirstImpact = hasFirstImpact;
            FirstImpact = firstImpact;
            HasLastImpact = hasLastImpact;
            LastImpact = lastImpact;
        }
    }
}

using System;
using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 무기·입력 계층과 무관한 순수 화살 발사 입력 (§3.10.4, §4.1).
    /// 플레이어 이동 속도, 회전 속도, 손 흔들림 속도는 포함하지 않는다.
    /// </summary>
    public readonly struct ArrowLaunchParams
    {
        /// <summary>발사 프레임에 화면에 보이는 촉의 월드 위치.</summary>
        public Vector3 TipWorldPosition { get; }

        /// <summary>정규화된 발사 방향 벡터.</summary>
        public Vector3 Direction { get; }

        /// <summary>초기 발사 속력 (m/s).</summary>
        public float SpeedMetersPerSecond { get; }

        /// <summary>화살 질량 (kg). MVP 기본값은 0.030kg.</summary>
        public float MassKg { get; }

        /// <summary>바람 속도 벡터 (m/s). MVP는 항상 (0, 0, 0)이며 Phase 2A 확장 자리로 유지한다.</summary>
        public Vector3 WindVelocity { get; }

        /// <summary>초기 속도 벡터 (Direction * SpeedMetersPerSecond).</summary>
        public Vector3 InitialVelocity => Direction * SpeedMetersPerSecond;

        public ArrowLaunchParams(
            Vector3 tipWorldPosition,
            Vector3 direction,
            float speedMetersPerSecond,
            float massKg = ArrowBallisticsConstants.DefaultArrowMassKg,
            Vector3 windVelocity = default)
        {
            if (direction.sqrMagnitude < ArrowBallisticsConstants.MinValidVectorSqrMagnitude)
            {
                throw new ArgumentException("발사 방향 벡터의 길이는 0보다 커야 합니다.", nameof(direction));
            }

            if (speedMetersPerSecond < 0f || float.IsNaN(speedMetersPerSecond) || float.IsInfinity(speedMetersPerSecond))
            {
                throw new ArgumentOutOfRangeException(nameof(speedMetersPerSecond), "발사 속력은 0 이상의 유한한 값이어야 합니다.");
            }

            if (massKg <= 0f || float.IsNaN(massKg) || float.IsInfinity(massKg))
            {
                throw new ArgumentOutOfRangeException(nameof(massKg), "화살 질량은 0보다 큰 유한한 값이어야 합니다.");
            }

            TipWorldPosition = tipWorldPosition;
            Direction = direction.normalized;
            SpeedMetersPerSecond = speedMetersPerSecond;
            MassKg = massKg;
            WindVelocity = windVelocity;
        }
    }
}

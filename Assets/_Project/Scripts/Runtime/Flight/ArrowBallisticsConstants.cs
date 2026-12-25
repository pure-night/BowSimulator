using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 확정 명세(§4.1~§4.5, §5.1)의 고정 비행·충돌 상수 및 기본 시작값.
    /// 튜닝 값은 <see cref="ArrowFlightConfig"/> 및 <see cref="ArrowSurfaceMaterialData"/> ScriptableObject에서 조정한다.
    /// </summary>
    public static class ArrowBallisticsConstants
    {
        /// <summary>고정 중력 가속도 크기 (m/s^2, 아래 방향).</summary>
        public const float GravityMagnitude = 9.81f;

        /// <summary>고정 중력 벡터 (m/s^2).</summary>
        public static readonly Vector3 GravityVector = new Vector3(0f, -GravityMagnitude, 0f);

        /// <summary>고정 계산 간격 (5ms).</summary>
        public const float StepSeconds = 0.005f;

        /// <summary>MVP 고정 화살 질량 (30g = 0.030kg).</summary>
        public const float DefaultArrowMassKg = 0.030f;

        /// <summary>MVP 고정 화살대 반지름 (4mm = 0.004m).</summary>
        public const float ArrowShaftRadiusMeters = 0.004f;

        /// <summary>기본 공기 저항 계수 (튜닝 시작값 0.000060 kg/m).</summary>
        public const float DefaultDragCoefficientKgPerMeter = 0.000060f;

        /// <summary>공기 저항 계수 허용 최솟값 (kg/m).</summary>
        public const float MinDragCoefficientKgPerMeter = 0.000040f;

        /// <summary>공기 저항 계수 허용 최댓값 (kg/m).</summary>
        public const float MaxDragCoefficientKgPerMeter = 0.000090f;

        /// <summary>기본 최대 비행 시간 (튜닝 시작값 12초).</summary>
        public const float DefaultMaxFlightTimeSeconds = 12.0f;

        /// <summary>조준 보조 궤적·예상 착탄점 최대 예측 시간 (3초).</summary>
        public const float DefaultMaxPredictionTimeSeconds = 3.0f;

        /// <summary>한 5ms 간격 내 최대 충돌 연속 처리 횟수.</summary>
        public const int MaxCollisionsPerStep = 4;

        /// <summary>떨어짐으로 전환되는 누적 튕김 횟수 (네 번째 튕김에서 떨어짐).</summary>
        public const int MaxRicochetCountBeforeDrop = 4;

        /// <summary>튕김 후 계속 비행하기 위한 최소 잔여 에너지 (J).</summary>
        public const float DefaultMinRicochetEnergyJoules = 0.5f;

        /// <summary>튕김 직후 표면 바깥쪽 오프셋 (1mm = 0.001m).</summary>
        public const float RicochetSurfaceOffsetMeters = 0.001f;

        /// <summary>관통 후 같은 판을 무시하는 출구면 기준 거리 (1cm = 0.01m).</summary>
        public const float PenetrationIgnoreDistanceMeters = 0.01f;

        /// <summary>떨어짐 시 표면 바깥쪽 초기 이탈 속력 (0.3m/s).</summary>
        public const float DefaultDropOutwardSpeedMetersPerSecond = 0.3f;

        /// <summary>사격장 구역 최소 경계 (§5.1: X -18, Y -2, Z -10).</summary>
        public static readonly Vector3 DefaultRangeBoundsMin = new Vector3(-18f, -2f, -10f);

        /// <summary>사격장 구역 최대 경계 (§5.1: X +16, Y +80, Z +62).</summary>
        public static readonly Vector3 DefaultRangeBoundsMax = new Vector3(16f, 80f, 62f);

        /// <summary>선분 길이나 방향 판정용 최소 제곱 길이.</summary>
        public const float MinValidVectorSqrMagnitude = 1e-10f;
    }
}

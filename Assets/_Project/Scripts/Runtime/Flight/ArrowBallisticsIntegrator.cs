using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 결정론적 중점법(RK2 Midpoint) 탄도 적분기 (§4.1).
    /// 무작위 값이나 전역 시간 의존성 없이 순수 수식으로만 다음 상태를 계산한다.
    /// </summary>
    public static class ArrowBallisticsIntegrator
    {
        /// <summary>
        /// 상대 속도 u = v - wind에 대해 a = g - (k / m) * |u| * u 를 계산한다.
        /// </summary>
        public static Vector3 ComputeAcceleration(
            Vector3 velocity,
            float massKg,
            float dragCoefficientKgPerMeter,
            Vector3 windVelocity)
        {
            Vector3 relativeVelocity = velocity - windVelocity;
            float relativeSpeed = relativeVelocity.magnitude;
            float dragRatio = dragCoefficientKgPerMeter / massKg;
            return ArrowBallisticsConstants.GravityVector - (dragRatio * relativeSpeed * relativeVelocity);
        }

        /// <summary>
        /// 중점법으로 dt초 뒤의 위치와 속도를 계산한다.
        /// </summary>
        public static void StepMidpoint(
            Vector3 position,
            Vector3 velocity,
            float deltaTime,
            float massKg,
            float dragCoefficientKgPerMeter,
            Vector3 windVelocity,
            out Vector3 nextPosition,
            out Vector3 nextVelocity)
        {
            Vector3 accelerationStart = ComputeAcceleration(velocity, massKg, dragCoefficientKgPerMeter, windVelocity);
            float halfDt = 0.5f * deltaTime;
            Vector3 midpointVelocity = velocity + (accelerationStart * halfDt);
            Vector3 accelerationMidpoint = ComputeAcceleration(midpointVelocity, massKg, dragCoefficientKgPerMeter, windVelocity);

            nextPosition = position + (midpointVelocity * deltaTime);
            nextVelocity = velocity + (accelerationMidpoint * deltaTime);
        }

        /// <summary>
        /// 속력(m/s)과 질량(kg)으로 운동 에너지(J)를 계산한다.
        /// </summary>
        public static float ComputeKineticEnergy(float speedMetersPerSecond, float massKg)
        {
            return 0.5f * massKg * speedMetersPerSecond * speedMetersPerSecond;
        }

        /// <summary>
        /// 속도 벡터와 질량(kg)으로 운동 에너지(J)를 계산한다.
        /// </summary>
        public static float ComputeKineticEnergy(Vector3 velocity, float massKg)
        {
            return 0.5f * massKg * velocity.sqrMagnitude;
        }

        /// <summary>
        /// 운동 에너지(J)와 질량(kg)으로 속력(m/s)을 계산한다.
        /// </summary>
        public static float ComputeSpeedFromEnergy(float energyJoules, float massKg)
        {
            if (energyJoules <= 0f || massKg <= 0f)
            {
                return 0f;
            }

            return Mathf.Sqrt((2f * energyJoules) / massKg);
        }

        /// <summary>
        /// 위치가 사격장 구역 경계 내부(경계 포함)인지 판정한다.
        /// </summary>
        public static bool IsWithinBounds(Vector3 position, Vector3 minBounds, Vector3 maxBounds)
        {
            return position.x >= minBounds.x && position.x <= maxBounds.x
                && position.y >= minBounds.y && position.y <= maxBounds.y
                && position.z >= minBounds.z && position.z <= maxBounds.z;
        }
    }
}

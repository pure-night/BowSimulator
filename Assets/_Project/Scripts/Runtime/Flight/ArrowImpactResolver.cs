using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 확정 명세 §4.4 재질 판정 순서(① 떨어짐 -> ② 튕김 -> ③ 관통 -> ④ 박힘)를 결정론적으로 평가한다.
    /// 무작위 값 없이 에너지, 입사각, 재질, 두께만으로 결과를 결정한다.
    /// </summary>
    public static class ArrowImpactResolver
    {
        private const float MinCosineForPenetration = 0.0001f;
        private const float AngleBoundaryEpsilonDegrees = 0.001f;

        /// <summary>
        /// 표면 법선과 화살 진행 방향 사이의 입사각 θ(0도=정면, 90도=표면과 나란함)와 cos(θ)를 계산한다.
        /// </summary>
        public static void ComputeIncidentAngle(
            Vector3 incomingDirection,
            Vector3 surfaceNormal,
            out float incidentAngleDegrees,
            out float cosTheta)
        {
            Vector3 dir = incomingDirection.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                ? incomingDirection.normalized
                : Vector3.forward;
            Vector3 normal = surfaceNormal.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                ? surfaceNormal.normalized
                : -dir;

            cosTheta = Mathf.Clamp(Vector3.Dot(-dir, normal), 0f, 1f);
            incidentAngleDegrees = Mathf.Acos(cosTheta) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// 단일 충돌의 결과(떨어짐·튕김·관통·박힘)와 후속 상태를 계산한다.
        /// </summary>
        public static ArrowImpactResolution Resolve(
            in ArrowSurfaceMaterialSpec spec,
            float thicknessMeters,
            Vector3 hitPoint,
            Vector3 hitNormal,
            Vector3 incomingVelocity,
            float massKg,
            int currentRicochetCount,
            float minRicochetEnergyJoules,
            float dropOutwardSpeedMetersPerSecond,
            Vector3 exitPoint)
        {
            float incomingSpeed = incomingVelocity.magnitude;
            Vector3 incomingDirection = incomingSpeed > 0f
                ? incomingVelocity / incomingSpeed
                : -hitNormal.normalized;
            Vector3 normal = hitNormal.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                ? hitNormal.normalized
                : -incomingDirection;

            float incomingEnergy = ArrowBallisticsIntegrator.ComputeKineticEnergy(incomingSpeed, massKg);
            ComputeIncidentAngle(incomingDirection, normal, out float incidentAngleDegrees, out float cosTheta);

            Vector3 outwardDropPosition = hitPoint + (normal * ArrowBallisticsConstants.RicochetSurfaceOffsetMeters);
            Vector3 dropVelocity = normal * dropOutwardSpeedMetersPerSecond;

            // ① 떨어짐: E < 경계값 (경계 미포함)
            if (incomingEnergy < spec.DropEnergyThresholdJoules)
            {
                return new ArrowImpactResolution(
                    outcome: ArrowImpactOutcome.Drop,
                    surfaceKind: spec.SurfaceKind,
                    incomingDirection: incomingDirection,
                    incomingSpeed: incomingSpeed,
                    incomingEnergyJoules: incomingEnergy,
                    incidentAngleDegrees: incidentAngleDegrees,
                    penetrationCostJoules: 0f,
                    remainingSpeed: dropOutwardSpeedMetersPerSecond,
                    remainingEnergyJoules: 0f,
                    embedDepthMeters: 0f,
                    embeddedTipPosition: hitPoint,
                    nextTipPosition: outwardDropPosition,
                    outgoingVelocity: dropVelocity,
                    exitPoint: hitPoint,
                    ricochetCountAfterImpact: currentRicochetCount,
                    wasConvertedFromRicochet: false);
            }

            // ② 튕김: 항상 또는 θ > 경계각도 (경계 미포함, 부동소수점 회전 오차 허용치 적용)
            if (spec.AlwaysRicochet || incidentAngleDegrees > spec.RicochetAngleThresholdDegrees + AngleBoundaryEpsilonDegrees)
            {
                Vector3 normalComponent = Vector3.Dot(incomingVelocity, normal) * normal;
                Vector3 tangentialComponent = incomingVelocity - normalComponent;
                Vector3 reflectedVelocity =
                    (tangentialComponent * spec.TangentialRestitution) -
                    (normalComponent * spec.NormalRestitution);

                float remainingSpeed = reflectedVelocity.magnitude;
                float remainingEnergy = ArrowBallisticsIntegrator.ComputeKineticEnergy(remainingSpeed, massKg);
                int nextRicochetCount = currentRicochetCount + 1;

                // 튕긴 뒤 남은 에너지가 0.5J 미만이거나 네 번째 튕김이면 떨어짐으로 전환 (§4.4)
                if (remainingEnergy < minRicochetEnergyJoules ||
                    nextRicochetCount >= ArrowBallisticsConstants.MaxRicochetCountBeforeDrop)
                {
                    return new ArrowImpactResolution(
                        outcome: ArrowImpactOutcome.Drop,
                        surfaceKind: spec.SurfaceKind,
                        incomingDirection: incomingDirection,
                        incomingSpeed: incomingSpeed,
                        incomingEnergyJoules: incomingEnergy,
                        incidentAngleDegrees: incidentAngleDegrees,
                        penetrationCostJoules: 0f,
                        remainingSpeed: dropOutwardSpeedMetersPerSecond,
                        remainingEnergyJoules: remainingEnergy,
                        embedDepthMeters: 0f,
                        embeddedTipPosition: hitPoint,
                        nextTipPosition: outwardDropPosition,
                        outgoingVelocity: dropVelocity,
                        exitPoint: hitPoint,
                        ricochetCountAfterImpact: nextRicochetCount,
                        wasConvertedFromRicochet: true);
                }

                return new ArrowImpactResolution(
                    outcome: ArrowImpactOutcome.Ricochet,
                    surfaceKind: spec.SurfaceKind,
                    incomingDirection: incomingDirection,
                    incomingSpeed: incomingSpeed,
                    incomingEnergyJoules: incomingEnergy,
                    incidentAngleDegrees: incidentAngleDegrees,
                    penetrationCostJoules: 0f,
                    remainingSpeed: remainingSpeed,
                    remainingEnergyJoules: remainingEnergy,
                    embedDepthMeters: 0f,
                    embeddedTipPosition: hitPoint,
                    nextTipPosition: outwardDropPosition,
                    outgoingVelocity: reflectedVelocity,
                    exitPoint: hitPoint,
                    ricochetCountAfterImpact: nextRicochetCount,
                    wasConvertedFromRicochet: false);
            }

            // ③ 관통: E >= W + 여유 (경계 포함), W = costPerCm * thicknessCm / cos(θ)
            if (spec.CanPenetrate)
            {
                float safeCos = Mathf.Max(cosTheta, MinCosineForPenetration);
                float thicknessCm = Mathf.Max(0.001f, thicknessMeters) * 100f;
                float penetrationCostW = (spec.PenetrationCostJoulesPerCm * thicknessCm) / safeCos;

                if (incomingEnergy >= penetrationCostW + spec.PenetrationExtraMarginJoules)
                {
                    float remainingEnergy = Mathf.Max(0f, incomingEnergy - penetrationCostW);
                    float remainingSpeed = ArrowBallisticsIntegrator.ComputeSpeedFromEnergy(remainingEnergy, massKg);
                    Vector3 outgoingVelocity = incomingDirection * remainingSpeed;

                    return new ArrowImpactResolution(
                        outcome: ArrowImpactOutcome.Penetrate,
                        surfaceKind: spec.SurfaceKind,
                        incomingDirection: incomingDirection,
                        incomingSpeed: incomingSpeed,
                        incomingEnergyJoules: incomingEnergy,
                        incidentAngleDegrees: incidentAngleDegrees,
                        penetrationCostJoules: penetrationCostW,
                        remainingSpeed: remainingSpeed,
                        remainingEnergyJoules: remainingEnergy,
                        embedDepthMeters: 0f,
                        embeddedTipPosition: hitPoint,
                        nextTipPosition: exitPoint,
                        outgoingVelocity: outgoingVelocity,
                        exitPoint: exitPoint,
                        ricochetCountAfterImpact: currentRicochetCount,
                        wasConvertedFromRicochet: false);
                }
            }

            // ④ 박힘: 나머지 경우
            float rawDepthCm = spec.UseCosineForEmbedDepth
                ? spec.EmbedDepthCmPerJoule * incomingEnergy * cosTheta
                : spec.EmbedDepthCmPerJoule * incomingEnergy;
            float clampedDepthCm = Mathf.Clamp(rawDepthCm, spec.MinEmbedDepthCm, spec.MaxEmbedDepthCm);
            float embedDepthMeters = clampedDepthCm * 0.01f;
            Vector3 embeddedTipPosition = hitPoint + (incomingDirection * embedDepthMeters);

            return new ArrowImpactResolution(
                outcome: ArrowImpactOutcome.Embed,
                surfaceKind: spec.SurfaceKind,
                incomingDirection: incomingDirection,
                incomingSpeed: incomingSpeed,
                incomingEnergyJoules: incomingEnergy,
                incidentAngleDegrees: incidentAngleDegrees,
                penetrationCostJoules: 0f,
                remainingSpeed: 0f,
                remainingEnergyJoules: 0f,
                embedDepthMeters: embedDepthMeters,
                embeddedTipPosition: embeddedTipPosition,
                nextTipPosition: embeddedTipPosition,
                outgoingVelocity: Vector3.zero,
                exitPoint: hitPoint,
                ricochetCountAfterImpact: currentRicochetCount,
                wasConvertedFromRicochet: false);
        }
    }
}

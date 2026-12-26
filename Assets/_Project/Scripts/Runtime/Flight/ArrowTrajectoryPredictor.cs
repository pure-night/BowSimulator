using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 실제 화살 비행(<see cref="ArrowFlightSimulation"/>)과 완전히 동일한 중점 적분(5ms)과
    /// 선분 충돌 검사기를 사용하는 조준 보조 예측기 (§4.3, B3, B4).
    /// 첫 충돌, 구역 경계, 최대 예측 시간(기본 3초) 중 가장 이른 곳에서 멈추며 튕김·관통 뒤는 예측하지 않는다.
    /// </summary>
    public static class ArrowTrajectoryPredictor
    {
        private const float TimeComparisonEpsilon = 1e-5f;

        /// <summary>
        /// 궤적과 첫 예상 착탄점을 계산한다.
        /// 호출자가 전달한 <paramref name="trajectoryPointBuffer"/>를 재사용하므로 매 프레임 호출 시 GC 할당이 없다.
        /// </summary>
        public static ArrowPredictionResult PredictTrajectory(
            ArrowLaunchParams launchParams,
            ArrowFlightConfig config,
            List<Vector3> trajectoryPointBuffer,
            IArrowSegmentCaster segmentCaster,
            Collider[] selfIgnoredColliders = null)
        {
            IArrowSegmentCaster caster = segmentCaster ?? throw new System.ArgumentNullException(nameof(segmentCaster));

            float dragCoefficient = config != null
                ? config.DragCoefficientKgPerMeter
                : ArrowBallisticsConstants.DefaultDragCoefficientKgPerMeter;
            float maxPredictionTime = config != null
                ? config.MaxPredictionTimeSeconds
                : ArrowBallisticsConstants.DefaultMaxPredictionTimeSeconds;
            int layerMask = config != null ? (int)config.CollisionLayerMask : ~0;
            bool useRangeBounds = config == null || config.UseRangeBounds;
            Vector3 boundsMin = config != null ? config.RangeBoundsMin : ArrowBallisticsConstants.DefaultRangeBoundsMin;
            Vector3 boundsMax = config != null ? config.RangeBoundsMax : ArrowBallisticsConstants.DefaultRangeBoundsMax;
            ArrowSurfaceMaterialSpec defaultMaterialSpec = config != null
                ? config.ResolveDefaultMaterialSpec()
                : ArrowSurfaceMaterialSpec.CreatePreset(ArrowSurfaceKind.StoneMetal);

            if (trajectoryPointBuffer != null)
            {
                trajectoryPointBuffer.Clear();
                trajectoryPointBuffer.Add(launchParams.TipWorldPosition);
            }

            Vector3 currentPosition = launchParams.TipWorldPosition;
            Vector3 currentVelocity = launchParams.InitialVelocity;
            float elapsedTime = 0f;
            int pointCount = 1;

            while (elapsedTime + TimeComparisonEpsilon < maxPredictionTime)
            {
                float stepDt = ArrowBallisticsConstants.StepSeconds;
                float remainingTime = maxPredictionTime - elapsedTime;
                if (remainingTime + TimeComparisonEpsilon < stepDt)
                {
                    stepDt = remainingTime;
                }

                ArrowBallisticsIntegrator.StepMidpoint(
                    currentPosition,
                    currentVelocity,
                    stepDt,
                    launchParams.MassKg,
                    dragCoefficient,
                    launchParams.WindVelocity,
                    out Vector3 nextPosition,
                    out Vector3 nextVelocity);

                bool hasHit = caster.TryCastSegment(
                    currentPosition,
                    nextPosition,
                    layerMask,
                    in defaultMaterialSpec,
                    selfIgnoredColliders,
                    null,
                    0,
                    out ArrowSegmentHit segmentHit);

                if (hasHit)
                {
                    float dtToHit = stepDt * segmentHit.Fraction;
                    Vector3 velocityAtHit;
                    if (dtToHit > TimeComparisonEpsilon)
                    {
                        ArrowBallisticsIntegrator.StepMidpoint(
                            currentPosition,
                            currentVelocity,
                            dtToHit,
                            launchParams.MassKg,
                            dragCoefficient,
                            launchParams.WindVelocity,
                            out _,
                            out velocityAtHit);
                    }
                    else
                    {
                        velocityAtHit = currentVelocity;
                    }

                    float hitTime = elapsedTime + dtToHit;
                    trajectoryPointBuffer?.Add(segmentHit.HitPoint);
                    pointCount++;

                    return new ArrowPredictionResult(
                        stopReason: ArrowPredictionStopReason.FirstHit,
                        hasImpact: true,
                        impactPoint: segmentHit.HitPoint,
                        impactNormal: segmentHit.HitNormal,
                        hitCollider: segmentHit.Collider,
                        surfaceKind: segmentHit.MaterialSpec.SurfaceKind,
                        predictedFlightTime: hitTime,
                        endPosition: segmentHit.HitPoint,
                        endVelocity: velocityAtHit,
                        samplePointCount: pointCount);
                }

                currentPosition = nextPosition;
                currentVelocity = nextVelocity;
                elapsedTime += stepDt;

                trajectoryPointBuffer?.Add(currentPosition);
                pointCount++;

                if (useRangeBounds && !ArrowBallisticsIntegrator.IsWithinBounds(currentPosition, boundsMin, boundsMax))
                {
                    return new ArrowPredictionResult(
                        stopReason: ArrowPredictionStopReason.OutOfBounds,
                        hasImpact: false,
                        impactPoint: default,
                        impactNormal: default,
                        hitCollider: null,
                        surfaceKind: defaultMaterialSpec.SurfaceKind,
                        predictedFlightTime: elapsedTime,
                        endPosition: currentPosition,
                        endVelocity: currentVelocity,
                        samplePointCount: pointCount);
                }
            }

            return new ArrowPredictionResult(
                stopReason: ArrowPredictionStopReason.MaxTimeReached,
                hasImpact: false,
                impactPoint: default,
                impactNormal: default,
                hitCollider: null,
                surfaceKind: defaultMaterialSpec.SurfaceKind,
                predictedFlightTime: elapsedTime,
                endPosition: currentPosition,
                endVelocity: currentVelocity,
                samplePointCount: pointCount);
        }

        /// <summary>
        /// 낙차를 반영하지 않고 화살 방향 직선이 처음 닿는 지점(조준점, §4.3)을 검사한다.
        /// </summary>
        public static bool TryPredictReticleHit(
            Vector3 tipWorldPosition,
            Vector3 forwardDirection,
            float maxDistanceMeters,
            ArrowFlightConfig config,
            out ArrowSegmentHit hit,
            IArrowSegmentCaster segmentCaster,
            Collider[] selfIgnoredColliders = null)
        {
            if (forwardDirection.sqrMagnitude < ArrowBallisticsConstants.MinValidVectorSqrMagnitude || maxDistanceMeters <= 0f)
            {
                hit = default;
                return false;
            }

            IArrowSegmentCaster caster = segmentCaster ?? throw new System.ArgumentNullException(nameof(segmentCaster));
            int layerMask = config != null ? (int)config.CollisionLayerMask : ~0;
            ArrowSurfaceMaterialSpec defaultMaterialSpec = config != null
                ? config.ResolveDefaultMaterialSpec()
                : ArrowSurfaceMaterialSpec.CreatePreset(ArrowSurfaceKind.StoneMetal);

            Vector3 endPoint = tipWorldPosition + (forwardDirection.normalized * maxDistanceMeters);
            return caster.TryCastSegment(
                tipWorldPosition,
                endPoint,
                layerMask,
                in defaultMaterialSpec,
                selfIgnoredColliders,
                null,
                0,
                out hit);
        }
    }
}

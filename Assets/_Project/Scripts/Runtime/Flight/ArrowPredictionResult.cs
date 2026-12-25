using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// <see cref="ArrowTrajectoryPredictor"/>의 예측 결과.
    /// </summary>
    public readonly struct ArrowPredictionResult
    {
        public ArrowPredictionStopReason StopReason { get; }
        public bool HasImpact { get; }
        public Vector3 ImpactPoint { get; }
        public Vector3 ImpactNormal { get; }
        public Collider HitCollider { get; }
        public ArrowSurfaceKind SurfaceKind { get; }
        public float PredictedFlightTime { get; }
        public Vector3 EndPosition { get; }
        public Vector3 EndVelocity { get; }
        public int SamplePointCount { get; }

        public ArrowPredictionResult(
            ArrowPredictionStopReason stopReason,
            bool hasImpact,
            Vector3 impactPoint,
            Vector3 impactNormal,
            Collider hitCollider,
            ArrowSurfaceKind surfaceKind,
            float predictedFlightTime,
            Vector3 endPosition,
            Vector3 endVelocity,
            int samplePointCount)
        {
            StopReason = stopReason;
            HasImpact = hasImpact;
            ImpactPoint = impactPoint;
            ImpactNormal = impactNormal;
            HitCollider = hitCollider;
            SurfaceKind = surfaceKind;
            PredictedFlightTime = predictedFlightTime;
            EndPosition = endPosition;
            EndVelocity = endVelocity;
            SamplePointCount = samplePointCount;
        }
    }
}

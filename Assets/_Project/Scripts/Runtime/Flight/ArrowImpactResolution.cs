using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 단일 충돌에 대한 <see cref="ArrowImpactResolver"/>의 순수 계산 결과.
    /// </summary>
    public readonly struct ArrowImpactResolution
    {
        public ArrowImpactOutcome Outcome { get; }
        public ArrowSurfaceKind SurfaceKind { get; }
        public Vector3 IncomingDirection { get; }
        public float IncomingSpeed { get; }
        public float IncomingEnergyJoules { get; }
        public float IncidentAngleDegrees { get; }
        public float PenetrationCostJoules { get; }
        public float RemainingSpeed { get; }
        public float RemainingEnergyJoules { get; }
        public float EmbedDepthMeters { get; }
        public Vector3 EmbeddedTipPosition { get; }
        public Vector3 NextTipPosition { get; }
        public Vector3 OutgoingVelocity { get; }
        public Vector3 ExitPoint { get; }
        public int RicochetCountAfterImpact { get; }
        public bool WasConvertedFromRicochet { get; }

        public bool ContinuesFlying =>
            Outcome == ArrowImpactOutcome.Ricochet || Outcome == ArrowImpactOutcome.Penetrate;

        public ArrowImpactResolution(
            ArrowImpactOutcome outcome,
            ArrowSurfaceKind surfaceKind,
            Vector3 incomingDirection,
            float incomingSpeed,
            float incomingEnergyJoules,
            float incidentAngleDegrees,
            float penetrationCostJoules,
            float remainingSpeed,
            float remainingEnergyJoules,
            float embedDepthMeters,
            Vector3 embeddedTipPosition,
            Vector3 nextTipPosition,
            Vector3 outgoingVelocity,
            Vector3 exitPoint,
            int ricochetCountAfterImpact,
            bool wasConvertedFromRicochet)
        {
            Outcome = outcome;
            SurfaceKind = surfaceKind;
            IncomingDirection = incomingDirection;
            IncomingSpeed = incomingSpeed;
            IncomingEnergyJoules = incomingEnergyJoules;
            IncidentAngleDegrees = incidentAngleDegrees;
            PenetrationCostJoules = penetrationCostJoules;
            RemainingSpeed = remainingSpeed;
            RemainingEnergyJoules = remainingEnergyJoules;
            EmbedDepthMeters = embedDepthMeters;
            EmbeddedTipPosition = embeddedTipPosition;
            NextTipPosition = nextTipPosition;
            OutgoingVelocity = outgoingVelocity;
            ExitPoint = exitPoint;
            RicochetCountAfterImpact = ricochetCountAfterImpact;
            WasConvertedFromRicochet = wasConvertedFromRicochet;
        }
    }
}

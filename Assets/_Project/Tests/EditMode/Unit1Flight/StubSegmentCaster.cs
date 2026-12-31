using System;
using BowSimulator.Flight;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Unit1Flight
{
    internal sealed class StubSegmentCaster : IArrowSegmentCaster
    {
        private readonly ArrowSurfaceMaterialSpec _materialSpec;
        private readonly Action _onCast;
        private readonly float _hitFraction;

        public int CastCallCount { get; private set; }

        public StubSegmentCaster(
            ArrowSurfaceMaterialSpec materialSpec,
            float hitFraction = 0.5f,
            Action onCast = null)
        {
            _materialSpec = materialSpec;
            _hitFraction = hitFraction;
            _onCast = onCast;
        }

        public bool TryCastSegment(
            Vector3 startPoint,
            Vector3 endPoint,
            int layerMask,
            in ArrowSurfaceMaterialSpec defaultMaterialSpec,
            Collider[] selfIgnoredColliders,
            ArrowPenetrationIgnoreEntry[] penetrationIgnores,
            int penetrationIgnoreCount,
            out ArrowSegmentHit hit)
        {
            CastCallCount++;
            _onCast?.Invoke();

            Vector3 delta = endPoint - startPoint;
            float distance = delta.magnitude * _hitFraction;
            Vector3 point = Vector3.Lerp(startPoint, endPoint, _hitFraction);
            Vector3 normal = delta.sqrMagnitude > 1e-6f ? -delta.normalized : Vector3.back;

            hit = new ArrowSegmentHit(
                hitPoint: point,
                hitNormal: normal,
                distance: distance,
                fraction: _hitFraction,
                collider: null,
                surfaceCollider: null,
                materialAsset: null,
                materialSpec: _materialSpec,
                thicknessMeters: _materialSpec.DefaultThicknessMeters);
            return true;
        }

        public Vector3 FindPenetrationExitPoint(
            Collider collider,
            Vector3 entryPoint,
            Vector3 incomingDirection,
            float thicknessMeters,
            float cosTheta)
        {
            return entryPoint + (incomingDirection.normalized * thicknessMeters);
        }
    }
}

using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 선분 충돌 검사에서 검출된 단일 충돌 정보.
    /// </summary>
    public readonly struct ArrowSegmentHit
    {
        public Vector3 HitPoint { get; }
        public Vector3 HitNormal { get; }
        public float Distance { get; }
        public float Fraction { get; }
        public Collider Collider { get; }
        public ArrowSurfaceCollider SurfaceCollider { get; }
        public ArrowSurfaceMaterialData MaterialAsset { get; }
        public ArrowSurfaceMaterialSpec MaterialSpec { get; }
        public float ThicknessMeters { get; }

        public ArrowSegmentHit(
            Vector3 hitPoint,
            Vector3 hitNormal,
            float distance,
            float fraction,
            Collider collider,
            ArrowSurfaceCollider surfaceCollider,
            ArrowSurfaceMaterialData materialAsset,
            ArrowSurfaceMaterialSpec materialSpec,
            float thicknessMeters)
        {
            HitPoint = hitPoint;
            HitNormal = hitNormal;
            Distance = distance;
            Fraction = Mathf.Clamp01(fraction);
            Collider = collider;
            SurfaceCollider = surfaceCollider;
            MaterialAsset = materialAsset;
            MaterialSpec = materialSpec;
            ThicknessMeters = Mathf.Max(0.001f, thicknessMeters);
        }
    }
}

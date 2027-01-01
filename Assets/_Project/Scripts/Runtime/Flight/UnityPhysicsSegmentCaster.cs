using UnityEngine.SceneManagement;
using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 실제 Unity Physics(<see cref="PhysicsScene.Raycast"/> 및 <see cref="Collider.Raycast"/>)를
    /// 사용하는 무할당(Zero-GC) 선분 충돌 검사기 (§4.2, §4.3, §4.4).
    /// </summary>
    public sealed class UnityPhysicsSegmentCaster : IArrowSegmentCaster
    {
        public const int DefaultBufferCapacity = 32;

        private readonly RaycastHit[] _hitBuffer;
        private readonly Scene _scene;
        private readonly PhysicsScene _physics;

        public ArrowSurfaceRegistry Registry { get; }

        public UnityPhysicsSegmentCaster(Scene scene, ArrowSurfaceRegistry registry, int bufferCapacity = DefaultBufferCapacity)
        {
            _scene = scene;
            _physics = scene.GetPhysicsScene();
            Registry = registry ?? throw new System.ArgumentNullException(nameof(registry));
            int capacity = Mathf.Max(8, bufferCapacity);
            _hitBuffer = new RaycastHit[capacity];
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
            if (Registry.IsShutdownBlocked)
            {
                hit = default;
                return false;
            }

            Vector3 delta = endPoint - startPoint;
            float sqrDistance = delta.sqrMagnitude;
            if (sqrDistance < ArrowBallisticsConstants.MinValidVectorSqrMagnitude)
            {
                hit = default;
                return false;
            }

            float segmentLength = Mathf.Sqrt(sqrDistance);
            Vector3 direction = delta / segmentLength;

            int hitCount = _physics.Raycast(
                startPoint,
                direction,
                _hitBuffer,
                segmentLength,
                layerMask,
                QueryTriggerInteraction.Ignore);

            if (hitCount <= 0)
            {
                hit = default;
                return false;
            }

            SortHitsByDistance(hitCount);

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit candidate = _hitBuffer[i];
                Collider collider = candidate.collider;
                if (collider == null || collider.gameObject.scene != _scene)
                {
                    continue;
                }

                if (Registry.IsIgnored(collider))
                {
                    continue;
                }

                if (ContainsCollider(selfIgnoredColliders, collider))
                {
                    continue;
                }

                if (IsPenetrationIgnored(penetrationIgnores, penetrationIgnoreCount, collider))
                {
                    continue;
                }

                ArrowSurfaceMaterialData materialAsset = null;
                ArrowSurfaceMaterialSpec materialSpec = defaultMaterialSpec;
                float thicknessMeters = defaultMaterialSpec.DefaultThicknessMeters;

                if (Registry.TryGetSurface(collider, out ArrowSurfaceCollider surfaceCollider))
                {
                    materialAsset = surfaceCollider.MaterialData;
                    materialSpec = surfaceCollider.GetMaterialSpec(defaultMaterialSpec);
                    thicknessMeters = surfaceCollider.GetEffectiveThicknessMeters(materialSpec);
                }
                else
                {
                    surfaceCollider = null;
                }

                float fraction = segmentLength > 0f ? candidate.distance / segmentLength : 0f;
                hit = new ArrowSegmentHit(
                    hitPoint: candidate.point,
                    hitNormal: candidate.normal,
                    distance: candidate.distance,
                    fraction: fraction,
                    collider: collider,
                    surfaceCollider: surfaceCollider,
                    materialAsset: materialAsset,
                    materialSpec: materialSpec,
                    thicknessMeters: thicknessMeters);
                return true;
            }

            hit = default;
            return false;
        }

        public Vector3 FindPenetrationExitPoint(
            Collider collider,
            Vector3 entryPoint,
            Vector3 incomingDirection,
            float thicknessMeters,
            float cosTheta)
        {
            Vector3 dir = incomingDirection.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                ? incomingDirection.normalized
                : Vector3.forward;
            float safeCos = Mathf.Max(cosTheta, 0.05f);
            float fallbackTravel = Mathf.Max(0.001f, thicknessMeters) / safeCos;
            Vector3 fallbackExit = entryPoint + (dir * fallbackTravel);

            if (collider == null || collider.gameObject.scene != _scene)
            {
                return fallbackExit;
            }

            float boundsDiagonal = collider.bounds.size.magnitude;
            float probeDistance = Mathf.Max(fallbackTravel, boundsDiagonal) + 0.05f;
            Vector3 probeOrigin = entryPoint + (dir * probeDistance);
            Ray reverseRay = new Ray(probeOrigin, -dir);

            if (collider.Raycast(reverseRay, out RaycastHit exitHit, probeDistance))
            {
                if (Vector3.Dot(exitHit.point - entryPoint, dir) > 0f)
                {
                    return exitHit.point;
                }
            }

            return fallbackExit;
        }

        private void SortHitsByDistance(int count)
        {
            for (int i = 1; i < count; i++)
            {
                RaycastHit current = _hitBuffer[i];
                int j = i - 1;
                while (j >= 0 && _hitBuffer[j].distance > current.distance)
                {
                    _hitBuffer[j + 1] = _hitBuffer[j];
                    j--;
                }

                _hitBuffer[j + 1] = current;
            }
        }

        private static bool ContainsCollider(Collider[] colliders, Collider target)
        {
            if (colliders == null)
            {
                return false;
            }

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] == target)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsPenetrationIgnored(
            ArrowPenetrationIgnoreEntry[] ignores,
            int count,
            Collider target)
        {
            if (ignores == null || count <= 0)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (ignores[i].Collider == target)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

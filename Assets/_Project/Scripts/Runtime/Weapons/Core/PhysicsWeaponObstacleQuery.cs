using UnityEngine;

namespace BowSimulator.Weapons
{
    public sealed class PhysicsWeaponObstacleQuery : IWeaponObstacleQuery
    {
        private const float SurfaceSkinMeters = 0.002f;
        private const float LimbProbeRadiusMeters = 0.015f;
        private const int RotationBinarySearchSteps = 8;

        private readonly int _obstacleLayerMask;
        private readonly QueryTriggerInteraction _triggerInteraction;

        public PhysicsWeaponObstacleQuery(
            int obstacleLayerMask = ~0,
            QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Ignore)
        {
            _obstacleLayerMask = obstacleLayerMask;
            _triggerInteraction = triggerInteraction;
        }

        public Vector3 ResolveHandPosition(
            HandSide hand,
            Vector3 previousPosition,
            Vector3 targetPosition,
            float handRadiusMeters)
        {
            Vector3 delta = targetPosition - previousPosition;
            float distance = delta.magnitude;
            if (distance > 1e-5f)
            {
                Vector3 direction = delta / distance;
                if (Physics.SphereCast(
                    previousPosition,
                    handRadiusMeters,
                    direction,
                    out RaycastHit hit,
                    distance,
                    _obstacleLayerMask,
                    _triggerInteraction))
                {
                    float allowedDistance = Mathf.Max(0f, hit.distance - SurfaceSkinMeters);
                    return previousPosition + direction * allowedDistance;
                }
            }

            if (Physics.CheckSphere(targetPosition, handRadiusMeters, _obstacleLayerMask, _triggerInteraction))
            {
                return previousPosition;
            }

            return targetPosition;
        }

        public Quaternion ResolveBowRotation(
            Vector3 gripPosition,
            Quaternion unobstructedRotation,
            Quaternion referenceRotation,
            float drawDistanceMeters,
            NockSide nockSide,
            WeaponProfile profile)
        {
            if (profile == null)
            {
                return unobstructedRotation;
            }

            if (!IsBlockedAtRotation(gripPosition, unobstructedRotation, profile, drawDistanceMeters, nockSide))
            {
                return unobstructedRotation;
            }

            if (IsBlockedAtRotation(gripPosition, referenceRotation, profile, drawDistanceMeters, nockSide))
            {
                return referenceRotation;
            }

            float low = 0f;
            float high = 1f;
            for (int i = 0; i < RotationBinarySearchSteps; i++)
            {
                float mid = 0.5f * (low + high);
                Quaternion candidate = Quaternion.Slerp(referenceRotation, unobstructedRotation, mid);
                if (IsBlockedAtRotation(gripPosition, candidate, profile, drawDistanceMeters, nockSide))
                {
                    high = mid;
                }
                else
                {
                    low = mid;
                }
            }

            return Quaternion.Slerp(referenceRotation, unobstructedRotation, low);
        }

        public bool IsArrowPathBlocked(
            Vector3 restPosition,
            Vector3 tipPosition,
            Vector3 arrowDirection,
            float extraDistanceMeters)
        {
            Vector3 endPoint = tipPosition + arrowDirection * Mathf.Max(0f, extraDistanceMeters);
            return Physics.Linecast(restPosition, endPoint, _obstacleLayerMask, _triggerInteraction);
        }

        private bool IsBlockedAtRotation(
            Vector3 gripPosition,
            Quaternion bowRotation,
            WeaponProfile profile,
            float drawDistanceMeters,
            NockSide nockSide)
        {
            if (nockSide != NockSide.None)
            {
                var nock = gripPosition + bowRotation * profile.GetLocalDrawnNockPosition(drawDistanceMeters);
                var rest = gripPosition + bowRotation * profile.GetLocalArrowRestPosition(nockSide);
                var axis = profile.UsesTwoHandAlignment ? (rest - nock).normalized : bowRotation * Vector3.forward;
                var tip = nock + axis * profile.ArrowLengthMeters;
                if (Physics.CheckCapsule(nock, tip, profile.ArrowShaftRadiusMeters, _obstacleLayerMask, _triggerInteraction))
                    return true;
            }

            float halfLength = profile.TotalLengthMeters * 0.5f;
            Vector3 up = bowRotation * Vector3.up;
            Vector3 upperTip = gripPosition + up * halfLength;
            Vector3 lowerTip = gripPosition - up * halfLength;

            if (Physics.CheckCapsule(gripPosition, upperTip, LimbProbeRadiusMeters, _obstacleLayerMask, _triggerInteraction))
            {
                return true;
            }

            if (Physics.CheckCapsule(gripPosition, lowerTip, LimbProbeRadiusMeters, _obstacleLayerMask, _triggerInteraction))
            {
                return true;
            }

            return false;
        }
    }
}

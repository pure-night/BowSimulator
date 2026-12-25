using UnityEngine;

namespace BowSimulator.Weapons
{
    public sealed class NullWeaponObstacleQuery : IWeaponObstacleQuery
    {
        public static readonly NullWeaponObstacleQuery Instance = new NullWeaponObstacleQuery();

        public Vector3 ResolveHandPosition(
            HandSide hand,
            Vector3 previousPosition,
            Vector3 targetPosition,
            float handRadiusMeters)
        {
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
            return unobstructedRotation;
        }

        public bool IsArrowPathBlocked(
            Vector3 restPosition,
            Vector3 tipPosition,
            Vector3 arrowDirection,
            float extraDistanceMeters)
        {
            return false;
        }
    }
}

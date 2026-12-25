using System;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Weapons
{
    internal sealed class MockWeaponObstacleQuery : IWeaponObstacleQuery
    {
        public Func<HandSide, Vector3, Vector3, float, Vector3> HandResolver { get; set; }
        public Func<Vector3, Quaternion, Quaternion, float, NockSide, WeaponProfile, Quaternion> BowRotationResolver { get; set; }
        public Func<Vector3, Vector3, Vector3, float, bool> ArrowPathBlocker { get; set; }

        public Vector3 ResolveHandPosition(
            HandSide hand,
            Vector3 previousPosition,
            Vector3 targetPosition,
            float handRadiusMeters)
        {
            return HandResolver != null
                ? HandResolver(hand, previousPosition, targetPosition, handRadiusMeters)
                : targetPosition;
        }

        public Quaternion ResolveBowRotation(
            Vector3 gripPosition,
            Quaternion unobstructedRotation,
            Quaternion referenceRotation,
            float drawDistanceMeters,
            NockSide nockSide,
            WeaponProfile profile)
        {
            return BowRotationResolver != null
                ? BowRotationResolver(gripPosition, unobstructedRotation, referenceRotation, drawDistanceMeters, nockSide, profile)
                : unobstructedRotation;
        }

        public bool IsArrowPathBlocked(
            Vector3 restPosition,
            Vector3 tipPosition,
            Vector3 arrowDirection,
            float extraDistanceMeters)
        {
            return ArrowPathBlocker != null
                && ArrowPathBlocker(restPosition, tipPosition, arrowDirection, extraDistanceMeters);
        }
    }
}

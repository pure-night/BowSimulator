using UnityEngine;

namespace BowSimulator.Weapons
{
    public struct WeaponVisualPose
    {
        public bool HasBowInHand;
        public HandSide BowHand;
        public HandSide StringHand;

        public Vector3 GripPosition;
        public Quaternion BowRotation;
        public Vector3 RestPosition;
        public Vector3 RestingNockPosition;
        public Vector3 NockPosition;
        public Vector3 ArrowTipPosition;
        public Vector3 ArrowDirection;

        public NockSide NockSide;
        public bool HasArrowNocked;
        public bool IsLatched;

        public float DrawDistanceMeters;
        public float DrawRatio;
        public float ForceRatio;
        public float PredictedEnergyJoules;
        public float PredictedSpeedMetersPerSecond;

        public bool IsWallBlocked;
        public bool IsSafetyLocked;
        public SafetyLockCause ActiveLockCauses;
        public float LockReleaseProgress;

        public float BowHandObstacleOffsetMeters;
        public float StringHandObstacleOffsetMeters;

        public bool IsAligning;
        public bool IsRecoveringPose;
    }
}

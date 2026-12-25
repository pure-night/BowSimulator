using UnityEngine;

namespace BowSimulator.Weapons
{
    public struct BowAlignmentSnapshot
    {
        public Vector3 GripPosition;
        public Quaternion BowRotation;
        public Vector3 RestPosition;
        public Vector3 RestingNockPosition;
        public Vector3 NockPosition;
        public Vector3 ArrowTipPosition;
        public Vector3 ArrowDirection;
        public float DrawDistanceMeters;
        public float DrawRatio;
        public float TargetDrawDistanceMeters;
        public float TargetDrawRatio;
        public bool IsAligning;
        public bool IsBlendingRotation;
        public bool IsBlendingPosition;
    }
}

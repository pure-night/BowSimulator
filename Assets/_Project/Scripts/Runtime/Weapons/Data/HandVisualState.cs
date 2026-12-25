using UnityEngine;

namespace BowSimulator.Weapons
{
    public struct HandVisualState
    {
        public HandSide Hand;
        public HandState State;
        public TrackingState TrackingState;
        public GripMode ActiveGripMode;

        public Vector3 VirtualPosition;
        public Quaternion VirtualRotation;
        public Vector3 ActualPosition;
        public Quaternion ActualRotation;
        public bool HasConfirmedPosition;
        public Vector3 LastConfirmedPosition;

        public bool IsGhostControllerVisible;
        public float GhostControllerAlpha;
        public float HandOffsetMeters;

        public bool IsLocked;
        public bool RequiresRealignment;
        public Vector3 ReturnTargetPosition;
        public float RealignmentProgress;
        public bool HasPendingHoldDropWarning;
        public bool IsShowingFistPose;
    }
}

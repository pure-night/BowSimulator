using UnityEngine;

namespace BowSimulator.Weapons
{
    public struct WeaponActionEvent
    {
        public bool HasDroppedBow;
        public Vector3 BowDropVelocity;
        public int MountedBowSlotId;

        public bool HasDroppedQuiver;
        public Vector3 QuiverDropVelocity;
        public int MountedQuiverSlotId;

        public bool HasDroppedArrow;
        public Vector3 ArrowDropVelocity;
        public bool HasStoredArrowInQuiver;

        public bool HasArrowNocked;
        public bool HasArrowRetrieved;
        public bool HasAimCancelled;
        public bool HasBowHandedOff;
        public bool HasTeleportRejected;
        public bool HasToggleOccupiedMountRejected;
        public bool HasReachedMaxDraw;
        public bool HasStringReleasedEmpty;

        public float StringReturnDurationSeconds;
        public bool ShouldPauseLocomotion;

        public bool HasLeftTargetPulse;
        public bool HasRightTargetPulse;
        public bool IsLeftRemoteGrab;
        public bool IsRightRemoteGrab;

        public GrabCandidateKind LeftGrabbedKind;
        public int LeftGrabbedTargetId;
        public GrabCandidateKind RightGrabbedKind;
        public int RightGrabbedTargetId;

        public static WeaponActionEvent CreateEmpty()
        {
            return new WeaponActionEvent
            {
                MountedBowSlotId = -1,
                MountedQuiverSlotId = -1,
                LeftGrabbedTargetId = -1,
                RightGrabbedTargetId = -1
            };
        }
    }
}

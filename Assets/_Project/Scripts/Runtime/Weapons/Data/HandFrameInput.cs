using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.Weapons
{
    public struct HandFrameInput
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Velocity;
        public float GripValue;
        public float TriggerValue;

        public bool IsConnected;
        public bool HasValidPosition;
        public bool HasValidRotation;
        public bool HasValidButtons;
        public bool HasEstimatedPosition;

        public bool HasExplicitArrowPose;
        public Vector3 ArrowNockPosition;
        public Vector3 ArrowForward;

        public bool IsInEmptyMountSlot;
        public bool IsInOccupiedMountSlot;
        public int MountSlotId;
        public bool IsInWornQuiverEntrance;

        public bool IsEmbeddedArrowPullCompleted;
        public float EmbeddedArrowLateralDeviationMeters;

        public bool IsTeleportAiming;
        public bool IsTeleportStartRequested;

        public IReadOnlyList<GrabCandidate> GrabCandidates;
        internal GrabCandidate? RemoteTarget;
        internal bool HasTargetPulse;

        public static HandFrameInput CreateConnected(
            Vector3 position,
            Quaternion rotation,
            float gripValue = 0f,
            Vector3 velocity = default,
            IReadOnlyList<GrabCandidate> grabCandidates = null)
        {
            return new HandFrameInput
            {
                Position = position,
                Rotation = rotation,
                Velocity = velocity,
                GripValue = gripValue,
                TriggerValue = 0f,
                IsConnected = true,
                HasValidPosition = true,
                HasValidRotation = true,
                HasValidButtons = true,
                HasEstimatedPosition = false,
                HasExplicitArrowPose = false,
                ArrowNockPosition = position,
                ArrowForward = rotation * Vector3.forward,
                IsInEmptyMountSlot = false,
                IsInOccupiedMountSlot = false,
                MountSlotId = -1,
                IsInWornQuiverEntrance = false,
                IsEmbeddedArrowPullCompleted = false,
                EmbeddedArrowLateralDeviationMeters = 0f,
                IsTeleportAiming = false,
                IsTeleportStartRequested = false,
                GrabCandidates = grabCandidates
            };
        }
    }
}

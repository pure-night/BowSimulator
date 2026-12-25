using UnityEngine;

namespace BowSimulator.Weapons
{
    public struct WeaponFrameInput
    {
        public const float HeadCenterBackOffsetMeters = 0.08f;

        public float DeltaTime;
        public double CurrentTime;

        public Vector3 HeadCenterPosition;
        public Quaternion HeadRotation;

        public bool IsHeadsetWorn;
        public bool IsHeadsetTrackingValid;
        public bool IsSystemOverlayActive;
        public bool IsSettingsMenuOpen;

        public HandFrameInput LeftHand;
        public HandFrameInput RightHand;

        public bool ExternalFireSignal;
        public bool ExternalLoadProjectileRequested;

        public static Vector3 ComputeHeadCenter(Vector3 eyeMidpointPosition, Quaternion headRotation)
        {
            return eyeMidpointPosition - (headRotation * Vector3.forward) * HeadCenterBackOffsetMeters;
        }

        public static WeaponFrameInput CreateDefault(
            float deltaTime,
            double currentTime,
            HandFrameInput leftHand,
            HandFrameInput rightHand,
            Vector3 headCenterPosition = default,
            Quaternion? headRotation = null)
        {
            return new WeaponFrameInput
            {
                DeltaTime = deltaTime,
                CurrentTime = currentTime,
                HeadCenterPosition = headCenterPosition,
                HeadRotation = headRotation ?? Quaternion.identity,
                IsHeadsetWorn = true,
                IsHeadsetTrackingValid = true,
                IsSystemOverlayActive = false,
                IsSettingsMenuOpen = false,
                LeftHand = leftHand,
                RightHand = rightHand,
                ExternalFireSignal = false,
                ExternalLoadProjectileRequested = false
            };
        }
    }
}

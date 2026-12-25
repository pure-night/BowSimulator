using UnityEngine;

namespace BowSimulator.VR
{
    public readonly struct HandSample
    {
        public bool IsConnected { get; }
        public bool HasButtons { get; }
        public bool HasRotation { get; }
        public bool HasPosition { get; }
        public bool HasEstimate { get; }
        public Pose LocalPose { get; }
        public Vector3 Velocity { get; }
        public bool HasVelocity { get; }
        public float Grip { get; }
        public Vector2 Stick { get; }
        public bool IsStickPressed { get; }
        public bool IsMenuPressed { get; }
        public bool IsSelectPressed { get; }

        public static HandSample Disconnected => new HandSample(false, false, false, false,
            false, Pose.identity, 0, default, false, false, false);

        public HandSample(bool isConnected, bool hasButtons, bool hasRotation, bool hasPosition,
            bool hasEstimate, Pose pose, float grip, Vector2 stick, bool isStickPressed,
            bool isMenuPressed, bool isSelectPressed, bool hasVelocity = false, Vector3 velocity = default)
        {
            IsConnected = isConnected;
            HasButtons = isConnected && hasButtons && float.IsFinite(grip);
            float length = Quaternion.Dot(pose.rotation, pose.rotation);
            HasRotation = isConnected && hasRotation && float.IsFinite(length) && length > 0.00001f;
            HasEstimate = isConnected && hasEstimate && float.IsFinite(pose.position.sqrMagnitude);
            HasPosition = HasEstimate && hasPosition;
            LocalPose = new Pose(HasEstimate ? pose.position : Vector3.zero,
                HasRotation ? pose.rotation.normalized : Quaternion.identity);
            HasVelocity = isConnected && hasVelocity && float.IsFinite(velocity.sqrMagnitude);
            Velocity = HasVelocity ? velocity : Vector3.zero;
            Grip = HasButtons ? Mathf.Clamp01(grip) : 0;
            Stick = HasButtons && float.IsFinite(stick.sqrMagnitude) ? stick : Vector2.zero;
            IsStickPressed = HasButtons && isStickPressed;
            IsMenuPressed = HasButtons && isMenuPressed;
            IsSelectPressed = HasButtons && isSelectPressed;
        }
    }
}

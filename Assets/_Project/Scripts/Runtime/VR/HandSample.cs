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
        public float Grip { get; }
        public Vector2 Stick { get; }
        public bool IsStickPressed { get; }
        public bool IsMenuPressed { get; }
        public bool IsSelectPressed { get; }

        public HandSample(bool connected, bool buttons, bool rotation, bool position,
            bool estimate, Pose pose, float grip, Vector2 stick, bool stickPressed, bool menu, bool select)
        {
            IsConnected = connected;
            HasButtons = buttons;
            HasRotation = rotation;
            HasPosition = position;
            HasEstimate = estimate;
            LocalPose = pose;
            Grip = grip;
            Stick = stick;
            IsStickPressed = stickPressed;
            IsMenuPressed = menu;
            IsSelectPressed = select;
        }
    }
}

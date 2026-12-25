using UnityEngine;

namespace BowSimulator.Weapons
{
    public readonly struct RigDelta
    {
        private readonly Vector3 _offset;
        public Quaternion Rotation { get; }
        public bool HasMotion { get; }

        public RigDelta(Vector3 pivot, Vector3 travel, float yaw)
        {
            HasMotion = yaw != 0f || travel.sqrMagnitude > 0f;
            Rotation = Quaternion.AngleAxis(yaw, Vector3.up);
            _offset = pivot + travel - Rotation * pivot;
        }

        public Vector3 Point(Vector3 before) => Rotation * before + _offset;

        public void Apply(ref HandFrameInput hand)
        {
            hand.Position = Point(hand.Position);
            hand.Rotation = Rotation * hand.Rotation;
            hand.ArrowForward = Rotation * hand.ArrowForward;
            hand.ArrowNockPosition = Point(hand.ArrowNockPosition);
            // The device velocity remains relative to the tracking space.
            hand.Velocity = Rotation * hand.Velocity;
        }
    }
}

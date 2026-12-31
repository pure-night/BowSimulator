using BowSimulator.VR;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>한 프레임 동안 한 손의 입력을 월드 좌표로 적은 값입니다.</summary>
    public struct HandPlan
    {
        public Vector3 Position;
        public Vector3 Direction;
        public Vector2 Stick;
        public float Grip;
        public bool IsTriggerHeld;
        public bool IsMenuHeld;
        public bool IsStickHeld;
        public bool IsDisconnected;
        public bool IsPositionLost;
        public bool IsRotationLost;
        public bool IsButtonLost;
        public bool HasBrokenRotation;

        public static HandPlan At(Vector3 position, Vector3 direction, float grip = 0f, bool isTriggerHeld = false) =>
            new HandPlan { Position = position, Direction = direction, Grip = grip, IsTriggerHeld = isTriggerHeld };

        public HandSample ToSample(Transform space)
        {
            if (IsDisconnected) return HandSample.Disconnected;
            var pose = new Pose(space.InverseTransformPoint(Position),
                HasBrokenRotation ? new Quaternion(float.NaN, 0f, 0f, 1f) : Quaternion.Inverse(space.rotation));
            return new HandSample(true, !IsButtonLost, !IsRotationLost, !IsPositionLost, true, pose, Grip, Stick,
                IsStickHeld, IsMenuHeld, IsTriggerHeld);
        }

        public Pose ToAim(Transform space) => new Pose(space.InverseTransformPoint(Position),
            Quaternion.Inverse(space.rotation) * Quaternion.LookRotation(Direction));
    }
}

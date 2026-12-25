using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 특정 시점의 화살 촉 운동 상태.
    /// </summary>
    public readonly struct ArrowKinematicState
    {
        public Vector3 TipPosition { get; }
        public Vector3 Velocity { get; }
        public float ElapsedTime { get; }

        public float Speed => Velocity.magnitude;

        public ArrowKinematicState(Vector3 tipPosition, Vector3 velocity, float elapsedTime)
        {
            TipPosition = tipPosition;
            Velocity = velocity;
            ElapsedTime = elapsedTime;
        }
    }
}

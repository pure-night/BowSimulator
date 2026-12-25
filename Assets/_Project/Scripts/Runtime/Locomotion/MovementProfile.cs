using UnityEngine;

namespace BowSimulator.Locomotion
{
    [CreateAssetMenu(menuName = "BowSimulator/Movement")]
    public sealed class MovementProfile : ScriptableObject
    {
        [SerializeField, Range(0f, 0.5f)] private float _moveDeadZone = 0.15f;
        [SerializeField, Range(0.6f, 1f)] private float _fullTilt = 0.95f;
        [SerializeField, Range(1f, 3f)] private float _walkSpeed = 2f;
        [SerializeField, Min(0.01f)] private float _accelerationTime = 0.1f;
        [SerializeField, Range(0.4f, 1f)] private float _engage = 0.6f;
        [SerializeField, Range(0.01f, 0.39f)] private float _center = 0.25f;
        [SerializeField, Range(30f, 45f)] private float _snap = 45f;
        [SerializeField, Min(1)] private float _turnSpeed = 90f;
        [SerializeField, Min(1)] private float _arcSpeed = 10f;
        [SerializeField, Min(1)] private float _maxDistance = 12f;
        [SerializeField, Range(0f, 45f)] private float _maxSlope = 30f;
        [SerializeField, Min(0.05f)] private float _bodyRadius = 0.4f;
        [SerializeField, Min(1f)] private float _clearance = 1.8f;
        [SerializeField, Min(0.01f)] private float _fadeTime = 0.1f;
        public float MoveDeadZone => _moveDeadZone;
        public float FullTilt => _fullTilt;
        public float WalkSpeed => _walkSpeed;
        public float Acceleration => _walkSpeed / _accelerationTime;
        public float Engage => _engage;
        public float Center => _center;
        public float Snap => _snap;
        public float TurnSpeed => _turnSpeed;
        public float ArcSpeed => _arcSpeed;
        public float MaxDistance => _maxDistance;
        public float MaxSlope => _maxSlope;
        public float BodyRadius => _bodyRadius;
        public float Clearance => _clearance;
        public float FadeTime => _fadeTime;
    }
}

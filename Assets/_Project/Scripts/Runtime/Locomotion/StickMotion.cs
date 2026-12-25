using UnityEngine;

namespace BowSimulator.Locomotion
{
    public sealed class StickMotion
    {
        private readonly MovementProfile _profile;
        private bool _isWaitingLeft;
        private bool _isWaitingRight;
        private bool _isTurning;
        private Vector3 _velocity;
        private Vector3 _heading = Vector3.forward;
        public bool IsAiming { get; private set; }
        public bool HasRequestedAim { get; private set; }
        public bool HasReleasedAim { get; private set; }
        public float Turn { get; private set; }
        public Vector3 Translation { get; private set; }

        public StickMotion(MovementProfile profile) => _profile = profile;

        public void Lock()
        {
            _isWaitingLeft = _isWaitingRight = true;
            _isTurning = IsAiming = HasRequestedAim = HasReleasedAim = false;
            _velocity = Translation = Vector3.zero;
            Turn = 0f;
        }

        // Phase 1. Movement precedes the weapon snapshot; resolve teleport only after grips.
        public void Read(Vector2 left, Vector2 right, bool stickPressed, Vector3 forward,
            bool canWalk, bool canTeleport, bool smoothTurn, float dt)
        {
            Turn = 0f;
            HasRequestedAim = HasReleasedAim = false;
            if (left.magnitude <= _profile.MoveDeadZone) _isWaitingLeft = false;
            float tilt = right.magnitude;
            if (IsAiming && stickPressed) IsAiming = false;
            if (tilt < _profile.Center)
            {
                HasReleasedAim = IsAiming;
                _isWaitingRight = IsAiming = _isTurning = false;
            }
            else if (!_isWaitingRight && tilt >= _profile.Engage)
            {
                _isWaitingRight = true;
                float angle = Mathf.Atan2(Mathf.Abs(right.x), right.y) * Mathf.Rad2Deg;
                if (angle <= 30.00001f)
                    HasRequestedAim = canTeleport && !stickPressed;
                else if (angle >= 44.99999f && angle <= 135.00001f)
                {
                    _isTurning = true;
                    if (!smoothTurn) Turn = Mathf.Sign(right.x) * _profile.Snap;
                }
            }

            if (_isTurning && smoothTurn)
                Turn = Mathf.Sign(right.x) * _profile.TurnSpeed * dt *
                    Mathf.InverseLerp(_profile.Center, _profile.FullTilt, Mathf.Abs(right.x));

            forward.y = 0f;
            if (forward.sqrMagnitude > 0.00001f) _heading = forward.normalized;
            if (!canWalk || IsAiming || HasReleasedAim || _isWaitingLeft)
            {
                _velocity = Translation = Vector3.zero;
                return;
            }
            float speed = _profile.WalkSpeed *
                Mathf.InverseLerp(_profile.MoveDeadZone, _profile.FullTilt, left.magnitude);
            var target = (Vector3.Cross(Vector3.up, _heading) * left.x + _heading * left.y).normalized * speed;
            _velocity = Vector3.MoveTowards(_velocity, target, _profile.Acceleration * dt);
            Translation = _velocity * dt;
        }

        public bool BeginAim(bool isStringHeld)
        {
            if (!HasRequestedAim) return false;
            HasRequestedAim = false;
            IsAiming = !isStringHeld;
            if (IsAiming) _velocity = Vector3.zero;
            return isStringHeld;
        }
    }
}

using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Locomotion
{
    public sealed class RangeTravel : IFrameMotion
    {
        public delegate void HandPreparation(ref WeaponFrameInput input, bool isPaused);

        private readonly Transform _origin;
        private readonly MovementProfile _profile;
        private readonly StickMotion _sticks;
        private readonly Vector3 _min;
        private readonly Vector3 _max;
        private Vector2 _left;
        private Vector2 _right;
        private bool _isClick;
        private int _mode;
        private bool _isSmooth;
        private float _fade;
        private bool _isDeparting;
        private Vector3 _destination;

        public event HandPreparation OnPrepare;
        public TeleportArc Arc { get; }
        public bool HasArc => _sticks.IsAiming;
        public bool IsValid { get; private set; }
        public float Turn { get; private set; }
        public float Opacity => _fade;

        public RangeTravel(Transform origin, MovementProfile profile, Vector3 minimum, Vector3 maximum, int mask)
        {
            _origin = origin;
            _profile = profile;
            _sticks = new StickMotion(profile);
            _min = minimum;
            _max = maximum;
            Arc = new TeleportArc(profile, mask);
        }

        public void Sample(Vector2 left, Vector2 right, bool isClick, int mode, bool isSmooth)
        {
            _left = left;
            _right = right;
            _isClick = isClick;
            _mode = mode;
            _isSmooth = isSmooth;
        }

        public RigDelta Move(in WeaponFrameInput input, bool isPaused)
        {
            Turn = 0f;
            float dt = input.DeltaTime;
            Vector3 eye = input.HeadCenterPosition +
                input.HeadRotation * Vector3.forward * WeaponFrameInput.HeadCenterBackOffsetMeters;
            Vector3 pivot = new Vector3(eye.x, _min.y, eye.z);
            Vector3 travel = Vector3.zero;
            if (isPaused || _isDeparting || _fade > 0f)
            {
                _sticks.Lock();
                IsValid = false;
                if (isPaused) _isDeparting = false;
                _fade = Mathf.MoveTowards(_fade, _isDeparting ? 1f : 0f, dt / _profile.FadeTime);
                if (_isDeparting && _fade >= 1f)
                {
                    _isDeparting = false;
                    travel = _destination - pivot;
                }
            }
            else
            {
                _sticks.Read(_left, _right, _isClick, input.HeadRotation * Vector3.forward,
                    _mode != 1, _mode != 0, _isSmooth, dt);
                Turn = _sticks.Turn;
                travel = _sticks.Translation;
                // A room-scale step beyond the fence must not snap the user back.
                travel.x = Bounded(pivot.x, travel.x, _min.x, _max.x);
                travel.z = Bounded(pivot.z, travel.z, _min.z, _max.z);
            }

            var delta = new RigDelta(pivot, travel, Turn);
            if (delta.HasMotion)
                _origin.SetPositionAndRotation(delta.Point(_origin.position), delta.Rotation * _origin.rotation);
            return delta;
        }

        private static float Bounded(float start, float direction, float low, float high) =>
            Mathf.Clamp(start + direction, Mathf.Min(low, start), Mathf.Max(high, start)) - start;

        public void PrepareHands(ref WeaponFrameInput input, bool isPaused)
        {
            bool isAiming = _sticks.IsAiming || _sticks.HasReleasedAim || _isDeparting;
            input.LeftHand.IsTeleportAiming = input.RightHand.IsTeleportAiming = isAiming;
            input.LeftHand.IsTeleportStartRequested = input.RightHand.IsTeleportStartRequested = _sticks.HasRequestedAim;
            OnPrepare?.Invoke(ref input, isPaused);
        }

        public void Finish(in WeaponFrameOutput frame, Pose rightAim, bool hasAim)
        {
            if (frame.Events.ShouldPauseLocomotion) return;
            _sticks.BeginAim(frame.Events.HasTeleportRejected);
            IsValid = (_sticks.IsAiming || _sticks.HasReleasedAim) && hasAim &&
                Arc.Trace(rightAim, _min, _max);
            if (!_sticks.HasReleasedAim || !IsValid) return;
            _destination = Arc.End;
            _isDeparting = true;
        }
    }
}

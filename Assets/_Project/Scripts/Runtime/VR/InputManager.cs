using BowSimulator.Equipment;
using BowSimulator.Feedback;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.VR
{
    internal sealed class InputManager : IInputManager
    {
        private readonly RangeHaptics _haptics = new RangeHaptics();
        private readonly EquipmentProfile _equipment;
        private readonly Transform _eyes;
        private readonly Transform _origin;
        private readonly Transform _start;
        private readonly HandActions _left;
        private readonly HandActions _right;
        private bool _hasStartPose;
        private bool _isShutdownBlocked;
        private bool _isDisposed;

        public bool IsActive { get; private set; } = true;

        public void SetActive(bool isActive)
        {
            if (_isDisposed || _isShutdownBlocked || isActive == IsActive) return;
            if (!isActive) StopHaptics();
            IsActive = isActive;
            _left.SetActive(isActive);
            _right.SetActive(isActive);
        }

        public Pose LeftAim => _left.LocalAim;
        public Pose RightAim => _right.LocalAim;

        public InputManager(Transform origin, Transform eyes, Transform start, EquipmentProfile equipment)
        {
            _equipment = equipment;
            _origin = origin;
            _eyes = eyes;
            _start = start;
            _left = new HandActions(true);
            try { _right = new HandActions(false); }
            catch
            {
                _left.Dispose();
                throw;
            }
        }

        public bool CanOperateHeadset() => !_isDisposed && !_isShutdownBlocked && RangeInput.CanOperateHeadset();

        public bool AlignOnce()
        {
            if (_isDisposed || _isShutdownBlocked || _hasStartPose) return false;
            _hasStartPose = true;
            Vector3 forward = Vector3.ProjectOnPlane(_eyes.forward, Vector3.up);
            if (forward.sqrMagnitude > 0.0001f)
                _origin.RotateAround(_eyes.position, Vector3.up,
                    Vector3.SignedAngle(forward, _start.forward, Vector3.up));
            _origin.position += Vector3.ProjectOnPlane(_start.position - _eyes.position, Vector3.up);
            return true;
        }

        public HandSample ReadHand(bool isLeft) =>
            (_isDisposed || _isShutdownBlocked) ? HandSample.Disconnected : (isLeft ? _left : _right).Read(_equipment.GripPitchDegrees, _equipment.GripRollDegrees);

        public void ApplyHaptics(in WeaponFrameOutput frame, double now, float dt, float gain, HandSide? backMount)
        {
            if (_isDisposed || _isShutdownBlocked || !IsActive) return;
            if (backMount.HasValue) _haptics.Touch(backMount.Value, now);
            var pulse = _haptics.Evaluate(in frame, now, dt, gain);
            Vibrate(true, pulse.x, dt);
            Vibrate(false, pulse.y, dt);
        }

        public void Vibrate(bool isLeft, float amplitude, float duration)
        {
            if (!_isDisposed && !_isShutdownBlocked && IsActive) RangeInput.Vibrate(isLeft, amplitude, duration);
        }

        public void StopHaptics()
        {
            Vibrate(true, 0, 0);
            Vibrate(false, 0, 0);
        }

        /// <summary>
        /// T0 종료 차단: 진동과 양손 입력 액션 맵을 즉시 중지하고 이후 입력·진동 호출을 차단한다(액션 맵 해제는 Dispose 단일 소유).
        /// </summary>
        internal void StopForShutdown()
        {
            if (_isShutdownBlocked) return;
            StopHaptics();
            _isShutdownBlocked = true;
            IsActive = false;
            _left.SetActive(false);
            _right.SetActive(false);
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            if (!_isShutdownBlocked) StopHaptics();
            _isShutdownBlocked = true;
            IsActive = false;
            _isDisposed = true;
            _left.Dispose();
            _right.Dispose();
        }
    }
}

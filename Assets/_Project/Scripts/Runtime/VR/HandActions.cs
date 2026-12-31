using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BowSimulator.VR
{
    // Raw tracking flags and button availability remain independent of action phase:
    // a cancelled action during disconnect must never become a release.
    public sealed class HandActions : IDisposable
    {
        private readonly bool _isLeft;
        private readonly InputActionMap _actions;
        private readonly InputAction _aimOrigin;
        private readonly InputAction _aimRotation;
        private readonly InputAction _select;
        private readonly InputAction _menu;
        private readonly InputAction _stick;
        private readonly InputAction _cancel;
        public Pose LocalAim { get; private set; } = Pose.identity;

#if UNITY_INCLUDE_TESTS
        /// <summary>시험 전용 읽기 관찰점. 실제 손 입력 맵을 만들어 켠 직후 맵과 왼손 여부를 알립니다.</summary>
        public static event Action<InputActionMap, bool> OnMapCreated;
#endif

        public HandActions(bool isLeft)
        {
            _isLeft = isLeft;
            string hand = isLeft ? "LeftHand" : "RightHand";
            string path = "<XRController>{" + hand + "}/";
            _actions = new InputActionMap(hand);
            _aimOrigin = _actions.AddAction("AimOrigin", InputActionType.Value, path + "pointerPosition");
            _aimRotation = _actions.AddAction("AimRotation", InputActionType.Value, path + "pointerRotation");
            _select = _actions.AddAction("Select", InputActionType.Button, path + "triggerPressed");
            _stick = _actions.AddAction(isLeft ? "Move" : "TurnOrTeleport", InputActionType.Value, path + "primary2DAxis");
            if (isLeft) _menu = _actions.AddAction("Settings", InputActionType.Button, path + "menu");
            else _cancel = _actions.AddAction("CancelTeleport", InputActionType.Button, path + "primary2DAxisClick");
            _actions.Enable();
#if UNITY_INCLUDE_TESTS
            OnMapCreated?.Invoke(_actions, isLeft);
#endif
        }

        public HandSample Read(float gripPitchDegrees, float gripRollDegrees = 0f)
        {
            var raw = RangeInput.ReadHand(_isLeft, gripPitchDegrees, gripRollDegrees);
            LocalAim = raw.LocalPose;
            if (!raw.IsConnected || !raw.HasButtons || !raw.HasRotation) return raw;
            var rotation = _aimRotation.ReadValue<Quaternion>();
            var origin = _aimOrigin.ReadValue<Vector3>();
            float length = Quaternion.Dot(rotation, rotation);
            if (float.IsFinite(length) && length > 0.001f && _aimOrigin.controls.Count > 0 &&
                float.IsFinite(origin.sqrMagnitude))
                LocalAim = new Pose(origin, rotation.normalized);
            return new HandSample(true, true, true, raw.HasPosition, raw.HasEstimate, raw.LocalPose,
                raw.Grip, _stick.controls.Count > 0 ? _stick.ReadValue<Vector2>() : raw.Stick,
                ReadButton(_cancel, raw.IsStickPressed), ReadButton(_menu, raw.IsMenuPressed),
                ReadButton(_select, raw.IsSelectPressed), raw.HasVelocity, raw.Velocity);
        }

        private static bool ReadButton(InputAction action, bool fallback) =>
            action != null && action.controls.Count != 0 ? action.IsPressed() : fallback;

        internal void SetActive(bool isActive)
        {
            if (isActive) _actions.Enable();
            else _actions.Disable();
        }

        public void Dispose() => _actions.Dispose();
    }
}

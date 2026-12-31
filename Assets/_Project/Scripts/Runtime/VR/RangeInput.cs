using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using OpenXRInput = UnityEngine.XR.OpenXR.Input.OpenXRInput;

namespace BowSimulator.VR
{
    public static class RangeInput
    {
#if UNITY_INCLUDE_TESTS
        public static ID5InputOverride D5TestInputOverride { get; set; }
#endif

        // Undo wrist roll before pitching around the corrected right axis. Aim poses and simulation
        // samples already use game axes and must not pass through this conversion.
        public static Quaternion GripRotation(Quaternion deviceRotation, float pitchDegrees,
            float rollDegrees = 0f, bool isLeft = false) =>
            deviceRotation * Quaternion.AngleAxis(isLeft ? -rollDegrees : rollDegrees, Vector3.forward)
            * Quaternion.AngleAxis(pitchDegrees, Vector3.right);

        public static HandSample ReadHand(bool isLeft, float gripPitchDegrees, float gripRollDegrees = 0f)
        {
#if UNITY_INCLUDE_TESTS
            if (D5TestInputOverride != null)
                return D5TestInputOverride.ReadHand(isLeft, gripPitchDegrees, gripRollDegrees);
#endif
            var device = InputDevices.GetDeviceAtXRNode(isLeft ? XRNode.LeftHand : XRNode.RightHand);
            if (!device.isValid) return HandSample.Disconnected;
            device.TryGetFeatureValue(CommonUsages.trackingState, out var tracking);
            bool hasEstimate = device.TryGetFeatureValue(CommonUsages.devicePosition, out var position);
            bool hasRotation = device.TryGetFeatureValue(CommonUsages.deviceRotation, out var rotation);
            bool hasGrip = device.TryGetFeatureValue(CommonUsages.grip, out var grip);
            device.TryGetFeatureValue(CommonUsages.primary2DAxis, out var stick);
            device.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out var click);
            device.TryGetFeatureValue(CommonUsages.menuButton, out var menu);
            bool hasSelect = device.TryGetFeatureValue(CommonUsages.triggerButton, out var select);
            if (!hasSelect && device.TryGetFeatureValue(CommonUsages.trigger, out var trigger))
            {
                hasSelect = float.IsFinite(trigger);
                select = trigger >= 0.5f;
            }
            bool hasVelocity = device.TryGetFeatureValue(CommonUsages.deviceVelocity, out var velocity);

            // An estimated pose may remain readable after position tracking drops.
            return new HandSample(device.isValid, hasGrip && hasSelect,
                hasRotation && (tracking & InputTrackingState.Rotation) != 0,
                hasEstimate && (tracking & InputTrackingState.Position) != 0,
                hasEstimate, new Pose(position, GripRotation(rotation, gripPitchDegrees, gripRollDegrees, isLeft)),
                grip, stick, click, isLeft && menu, select, hasVelocity, velocity);
        }

        public static bool CanOperateHeadset()
        {
#if UNITY_INCLUDE_TESTS
            if (D5TestInputOverride != null)
                return D5TestInputOverride.CanOperateHeadset();
#endif
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!head.isValid || !Application.isFocused ||
                !head.TryGetFeatureValue(CommonUsages.trackingState, out var tracking) ||
                (tracking & InputTrackingState.Position) == 0) return false;
            if (head.TryGetFeatureValue(CommonUsages.userPresence, out var present) && !present)
                return false;
            return OpenXRUtility.IsSessionFocused && OpenXRUtility.IsUserPresent;
        }

        public static void Vibrate(bool isLeft, float amplitude, float duration)
        {
#if UNITY_INCLUDE_TESTS
            if (D5TestInputOverride != null)
            {
                D5TestInputOverride.Vibrate(isLeft, amplitude, duration);
                return;
            }
#endif
            var device = InputDevices.GetDeviceAtXRNode(isLeft ? XRNode.LeftHand : XRNode.RightHand);
            if (!device.isValid) return;
            if (!float.IsFinite(amplitude) || !float.IsFinite(duration) || amplitude <= 0f || duration <= 0f)
                OpenXRInput.StopHapticImpulse(device);
            else
                OpenXRInput.SendHapticImpulse(device, Mathf.Clamp01(amplitude), 0f, duration);
        }
    }
}

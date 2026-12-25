using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using OpenXRInput = UnityEngine.XR.OpenXR.Input.OpenXRInput;

namespace BowSimulator.VR
{
    public static class RangeInput
    {
        public static HandSample ReadHand(bool isLeft)
        {
            var device = InputDevices.GetDeviceAtXRNode(isLeft ? XRNode.LeftHand : XRNode.RightHand);
            if (!device.isValid) return default;
            device.TryGetFeatureValue(CommonUsages.trackingState, out var tracking);
            bool hasEstimate = device.TryGetFeatureValue(CommonUsages.devicePosition, out var position);
            bool hasRotation = device.TryGetFeatureValue(CommonUsages.deviceRotation, out var rotation);
            bool hasGrip = device.TryGetFeatureValue(CommonUsages.grip, out var grip);
            device.TryGetFeatureValue(CommonUsages.primary2DAxis, out var stick);
            device.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out var click);
            device.TryGetFeatureValue(CommonUsages.menuButton, out var menu);
            device.TryGetFeatureValue(CommonUsages.triggerButton, out var select);

            // An estimated pose may remain readable after position tracking drops.
            return new HandSample(device.isValid, hasGrip,
                hasRotation && (tracking & InputTrackingState.Rotation) != 0,
                hasEstimate && (tracking & InputTrackingState.Position) != 0,
                hasEstimate, new Pose(position, rotation), grip, stick, click, menu, select);
        }

        public static bool CanOperateHeadset()
        {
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
            var device = InputDevices.GetDeviceAtXRNode(isLeft ? XRNode.LeftHand : XRNode.RightHand);
            if (!device.isValid) return;
            if (amplitude <= 0f || duration <= 0f)
                OpenXRInput.StopHapticImpulse(device);
            else
                OpenXRInput.SendHapticImpulse(device, Mathf.Clamp01(amplitude), 0f, duration);
        }
    }
}

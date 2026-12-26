using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem.XR;

namespace BowSimulator.VR
{
    [DisallowMultipleComponent]
    public sealed class RangeRigTemplate : MonoBehaviour
    {
        [SerializeField] private XROrigin _origin;
        [SerializeField] private Transform _tracking;
        [SerializeField] private Camera _eyes;
        [SerializeField] private TrackedPoseDriver _driver;

        public XROrigin Origin => _origin;
        public Transform Tracking => _tracking;
        public Camera Eyes => _eyes;
        public TrackedPoseDriver Driver => _driver;

        public void Validate()
        {
            if (!_origin) throw new InvalidOperationException(nameof(Origin));
            if (!_tracking) throw new InvalidOperationException(nameof(Tracking));
            if (!_eyes) throw new InvalidOperationException(nameof(Eyes));
            if (!_driver) throw new InvalidOperationException(nameof(Driver));
            if (_origin.Origin != gameObject || _origin.transform != transform ||
                _origin.CameraFloorOffsetObject != _tracking.gameObject || _origin.Camera != _eyes ||
                _tracking.parent != transform || _eyes.transform.parent != _tracking ||
                _driver.transform != _eyes.transform)
                throw new InvalidOperationException("XR Origin / Tracking space / Head");
        }
    }
}

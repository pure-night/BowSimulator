namespace BowSimulator.Weapons
{
    public sealed class GripInputDetector
    {
        private GripMode _configuredMode;
        private GripMode _activeGrabMode;
        private bool _hasLockedGrabMode;
        private bool _isPressed;
        private bool _hasNewPressThisFrame;
        private bool _hasReleasedEdgeThisFrame;
        private bool _isWaitingForNewPress;
        private bool _wasHardLost;
        private bool _hasReconnectedWithHoldReleasedThisFrame;

        public GripMode ConfiguredMode => _configuredMode;
        public GripMode ActiveMode => _hasLockedGrabMode ? _activeGrabMode : _configuredMode;
        public bool IsPressed => _isPressed;
        public bool HasNewPressThisFrame => _hasNewPressThisFrame;
        public bool HasReleasedEdgeThisFrame => _hasReleasedEdgeThisFrame;
        public bool IsWaitingForNewPress => _isWaitingForNewPress;
        public bool HasReconnectedWithHoldReleasedThisFrame => _hasReconnectedWithHoldReleasedThisFrame;

        public GripInputDetector(GripMode initialMode = GripMode.Hold)
        {
            _configuredMode = initialMode;
            _activeGrabMode = initialMode;
        }

        public void SetConfiguredMode(GripMode mode)
        {
            _configuredMode = mode;
        }

        public void LockModeForCurrentGrab()
        {
            _activeGrabMode = _configuredMode;
            _hasLockedGrabMode = true;
        }

        public void ClearLockedGrabMode()
        {
            _hasLockedGrabMode = false;
            _activeGrabMode = _configuredMode;
        }

        public void ForceWaitingForNewPress()
        {
            ClearLockedGrabMode();
            _isWaitingForNewPress = _isPressed;
        }

        public void ClearWaitingForNewPress()
        {
            _isWaitingForNewPress = false;
        }

        public void ConsumeNewPress()
        {
            _hasNewPressThisFrame = false;
        }

        public void Update(
            float rawGripValue,
            bool isHardLost,
            float pressThreshold,
            float releaseThreshold)
        {
            _hasNewPressThisFrame = false;
            _hasReleasedEdgeThisFrame = false;
            _hasReconnectedWithHoldReleasedThisFrame = false;

            if (isHardLost)
            {
                _wasHardLost = true;
                return;
            }

            if (_wasHardLost)
            {
                _wasHardLost = false;
                bool reconnectedPressed = EvaluatePhysicalState(rawGripValue, _isPressed, pressThreshold, releaseThreshold);
                if (!reconnectedPressed && _hasLockedGrabMode && _activeGrabMode == GripMode.Hold)
                {
                    _hasReconnectedWithHoldReleasedThisFrame = true;
                }

                _isPressed = reconnectedPressed;
                if (!_isPressed)
                {
                    _isWaitingForNewPress = false;
                }

                return;
            }

            bool previousPressed = _isPressed;
            bool nextPressed = EvaluatePhysicalState(rawGripValue, previousPressed, pressThreshold, releaseThreshold);
            _isPressed = nextPressed;

            if (!previousPressed && nextPressed)
            {
                if (_isWaitingForNewPress)
                {
                    // WaitingForNewPress clears on release before a new press can register.
                }
                else
                {
                    _hasNewPressThisFrame = true;
                }
            }
            else if (previousPressed && !nextPressed)
            {
                _hasReleasedEdgeThisFrame = true;
                _isWaitingForNewPress = false;
            }
        }

        public bool IsGrabRequested()
        {
            return !_isWaitingForNewPress && _hasNewPressThisFrame;
        }

        public bool IsReleaseRequested()
        {
            GripMode mode = ActiveMode;
            if (mode == GripMode.Hold)
            {
                return _hasReleasedEdgeThisFrame || _hasReconnectedWithHoldReleasedThisFrame;
            }

            return _hasNewPressThisFrame;
        }

        private static bool EvaluatePhysicalState(
            float rawGripValue,
            bool currentPressed,
            float pressThreshold,
            float releaseThreshold)
        {
            if (rawGripValue >= pressThreshold)
            {
                return true;
            }

            if (rawGripValue <= releaseThreshold)
            {
                return false;
            }

            return currentPressed;
        }
    }
}

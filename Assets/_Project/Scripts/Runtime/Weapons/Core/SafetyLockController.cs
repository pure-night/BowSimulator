using UnityEngine;

namespace BowSimulator.Weapons
{
    public sealed class SafetyLockController
    {
        private SafetyLockCause _globalCauses;
        private SafetyLockCause _weaponCauses;
        private bool _isWeaponLocked;
        private bool _hasFrozenWeaponPose;

        private Vector3 _frozenGripPosition;
        private Quaternion _frozenBowRotation = Quaternion.identity;
        private float _frozenDrawDistanceMeters;
        private Vector3 _frozenNockPosition;

        private readonly HandSide[] _frozenActiveHands = new HandSide[2];
        private int _frozenActiveHandCount;

        private float _realignHoldElapsedSeconds;

        public SafetyLockCause GlobalCauses => _globalCauses;
        public SafetyLockCause WeaponCauses => _weaponCauses;
        public bool IsWeaponLocked => _isWeaponLocked;
        public bool HasAnyGlobalOrHandLock => _globalCauses != SafetyLockCause.None;
        public float RealignHoldElapsedSeconds => _realignHoldElapsedSeconds;
        public Vector3 FrozenGripPosition => _frozenGripPosition;
        public Quaternion FrozenBowRotation => _frozenBowRotation;
        public float FrozenDrawDistanceMeters => _frozenDrawDistanceMeters;
        public Vector3 FrozenNockPosition => _frozenNockPosition;

        public void Reset()
        {
            _globalCauses = SafetyLockCause.None;
            _weaponCauses = SafetyLockCause.None;
            _isWeaponLocked = false;
            _hasFrozenWeaponPose = false;
            _frozenActiveHandCount = 0;
            _realignHoldElapsedSeconds = 0f;
        }

        public static SafetyLockCause ComputeAllCauses(
            bool isSettingsMenuOpen,
            bool isHeadsetWorn,
            bool isHeadsetTrackingValid,
            bool isSystemOverlayActive,
            TrackingState leftTrackingState,
            TrackingState rightTrackingState)
        {
            SafetyLockCause causes = SafetyLockCause.None;
            if (isSettingsMenuOpen)
            {
                causes |= SafetyLockCause.SettingsMenu;
            }

            if (!isHeadsetWorn || !isHeadsetTrackingValid || isSystemOverlayActive)
            {
                causes |= SafetyLockCause.HeadsetOrSystem;
            }

            if (leftTrackingState == TrackingState.FullLoss)
            {
                causes |= SafetyLockCause.LeftHandFullLoss;
            }

            if (rightTrackingState == TrackingState.FullLoss)
            {
                causes |= SafetyLockCause.RightHandFullLoss;
            }

            return causes;
        }

        public SafetyLockCause GetCausesForHand(HandSide hand)
        {
            SafetyLockCause handMask = SafetyLockCause.SettingsMenu | SafetyLockCause.HeadsetOrSystem;
            handMask |= hand == HandSide.Left
                ? SafetyLockCause.LeftHandFullLoss
                : SafetyLockCause.RightHandFullLoss;
            return _globalCauses & handMask;
        }

        public bool IsHandLocked(HandSide hand)
        {
            return GetCausesForHand(hand) != SafetyLockCause.None;
        }

        public bool IsHandFrozenByNonMenuCause(HandSide hand)
        {
            SafetyLockCause causes = GetCausesForHand(hand) & ~SafetyLockCause.SettingsMenu;
            return causes != SafetyLockCause.None;
        }

        public SafetyLockCause ComputeCausesForWeapon(
            SafetyLockCause allCauses,
            HandSide[] activeHands,
            int activeHandCount)
        {
            SafetyLockCause weaponMask = SafetyLockCause.SettingsMenu | SafetyLockCause.HeadsetOrSystem;
            for (int i = 0; i < activeHandCount; i++)
            {
                weaponMask |= activeHands[i] == HandSide.Left
                    ? SafetyLockCause.LeftHandFullLoss
                    : SafetyLockCause.RightHandFullLoss;
            }

            return allCauses & weaponMask;
        }

        public void Update(
            SafetyLockCause allCauses,
            bool hasLoadedProjectile,
            HandSide bowHand,
            HandSide[] activeHands,
            int activeHandCount,
            Vector3 currentVisibleGripPos,
            Quaternion currentVisibleBowRot,
            float currentVisibleDrawDist,
            Vector3 currentVisibleNockPos,
            Vector3 actualLeftHandPos,
            Vector3 actualRightHandPos,
            float deltaTime,
            BowInteractionConfig config,
            out bool didWeaponLockStartThisFrame,
            out bool didWeaponLockReleaseThisFrame)
        {
            didWeaponLockStartThisFrame = false;
            didWeaponLockReleaseThisFrame = false;

            _globalCauses = allCauses;

            if (!hasLoadedProjectile || activeHandCount <= 0)
            {
                _weaponCauses = SafetyLockCause.None;
                _isWeaponLocked = false;
                _hasFrozenWeaponPose = false;
                _frozenActiveHandCount = 0;
                _realignHoldElapsedSeconds = 0f;
                return;
            }

            _weaponCauses = ComputeCausesForWeapon(allCauses, activeHands, activeHandCount);

            if (!_isWeaponLocked)
            {
                if (_weaponCauses != SafetyLockCause.None)
                {
                    _isWeaponLocked = true;
                    _hasFrozenWeaponPose = true;
                    _frozenGripPosition = currentVisibleGripPos;
                    _frozenBowRotation = currentVisibleBowRot;
                    _frozenDrawDistanceMeters = currentVisibleDrawDist;
                    _frozenNockPosition = currentVisibleNockPos;
                    _frozenActiveHandCount = Mathf.Min(activeHandCount, _frozenActiveHands.Length);
                    for (int i = 0; i < _frozenActiveHandCount; i++)
                    {
                        _frozenActiveHands[i] = activeHands[i];
                    }

                    _realignHoldElapsedSeconds = 0f;
                    didWeaponLockStartThisFrame = true;
                }

                return;
            }

            // Currently weapon-locked: check if all weapon causes cleared.
            if (_weaponCauses != SafetyLockCause.None)
            {
                _realignHoldElapsedSeconds = 0f;
                return;
            }

            bool allActiveHandsWithinRadius = true;
            for (int i = 0; i < activeHandCount; i++)
            {
                HandSide activeHand = activeHands[i];
                Vector3 actualPos = activeHand == HandSide.Left ? actualLeftHandPos : actualRightHandPos;
                Vector3 returnTarget = activeHand == bowHand ? _frozenGripPosition : _frozenNockPosition;
                float dist = Vector3.Distance(actualPos, returnTarget);
                if (dist > config.LockReleaseRadiusMeters)
                {
                    allActiveHandsWithinRadius = false;
                    break;
                }
            }

            if (allActiveHandsWithinRadius)
            {
                _realignHoldElapsedSeconds += Mathf.Max(0f, deltaTime);
                if (_realignHoldElapsedSeconds >= config.LockReleaseHoldSeconds - 1e-6f)
                {
                    _isWeaponLocked = false;
                    _hasFrozenWeaponPose = false;
                    _frozenActiveHandCount = 0;
                    _realignHoldElapsedSeconds = 0f;
                    didWeaponLockReleaseThisFrame = true;
                }
            }
            else
            {
                _realignHoldElapsedSeconds = 0f;
            }
        }

        public void ClearWeaponLockOnCancel()
        {
            _weaponCauses = SafetyLockCause.None;
            _isWeaponLocked = false;
            _hasFrozenWeaponPose = false;
            _frozenActiveHandCount = 0;
            _realignHoldElapsedSeconds = 0f;
        }

        public float GetReleaseProgress(BowInteractionConfig config)
        {
            if (!_isWeaponLocked || _weaponCauses != SafetyLockCause.None)
            {
                return 0f;
            }

            if (config.LockReleaseHoldSeconds <= 1e-6f)
            {
                return 1f;
            }

            return Mathf.Clamp01(_realignHoldElapsedSeconds / config.LockReleaseHoldSeconds);
        }

        public bool TryGetReturnTargetForHand(HandSide hand, HandSide bowHand, out Vector3 targetPosition)
        {
            if (!_isWeaponLocked || !_hasFrozenWeaponPose)
            {
                targetPosition = Vector3.zero;
                return false;
            }

            for (int i = 0; i < _frozenActiveHandCount; i++)
            {
                if (_frozenActiveHands[i] == hand)
                {
                    targetPosition = hand == bowHand ? _frozenGripPosition : _frozenNockPosition;
                    return true;
                }
            }

            targetPosition = Vector3.zero;
            return false;
        }
    }
}

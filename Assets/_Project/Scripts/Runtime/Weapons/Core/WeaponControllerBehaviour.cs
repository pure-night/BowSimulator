using System;
using UnityEngine;

namespace BowSimulator.Weapons
{
    public sealed class WeaponControllerBehaviour : MonoBehaviour
    {
        [SerializeField] private WeaponProfile _weaponProfile;
        [SerializeField] private BowInteractionConfig _interactionConfig;
        [SerializeField] private int _initialPersonalMaxDrawCm = BowInteractionConfig.DefaultPersonalMaxDrawCm;
        [SerializeField] private GripMode _initialLeftGripMode = GripMode.Hold;
        [SerializeField] private GripMode _initialRightGripMode = GripMode.Hold;

        private WeaponExecutionSession _session;
        private WeaponFrameOutput _lastOutput;

        public event Action<ArrowShotResult> OnArrowFired;

#if UNITY_INCLUDE_TESTS
        /// <summary>시험 전용 읽기 관찰점. 실제 무기 세션을 만든 직후 알립니다.</summary>
        public static event Action<WeaponExecutionSession> OnSessionCreated;

        /// <summary>시험 전용 읽기 관찰점. 세션이 한 프레임을 소비하기 직전에 알립니다.</summary>
        public static event Action<WeaponExecutionSession> OnSessionConsuming;

        /// <summary>시험 전용 읽기 관찰점. 연결을 끊고 세션을 놓은 직후 알립니다.</summary>
        public static event Action<WeaponExecutionSession> OnSessionReleased;
#endif

        public WeaponExecutionSession Session
        {
            get
            {
                EnsureInitialized();
                return _session;
            }
        }

        public WeaponFrameOutput LastOutput => _lastOutput;

        public void Initialize(
            WeaponProfile weaponProfile = null,
            BowInteractionConfig interactionConfig = null,
            IWeaponLoadingProcedure loadingProcedure = null,
            IWeaponFireSignal fireSignal = null,
            IWeaponObstacleQuery obstacleQuery = null,
            int? personalMaxDrawCm = null,
            GripMode? leftGripMode = null,
            GripMode? rightGripMode = null)
        {
            ReleaseSession();

            if (weaponProfile != null)
            {
                _weaponProfile = weaponProfile;
            }

            if (interactionConfig != null)
            {
                _interactionConfig = interactionConfig;
            }

            WeaponProfile resolvedProfile = _weaponProfile != null
                ? _weaponProfile
                : WeaponProfile.CreateDefaultLongbow();
            BowInteractionConfig resolvedConfig = _interactionConfig != null
                ? _interactionConfig
                : BowInteractionConfig.CreateDefault();

            _session = new WeaponExecutionSession(
                resolvedProfile,
                resolvedConfig,
                loadingProcedure,
                fireSignal,
                obstacleQuery,
                personalMaxDrawCm ?? _initialPersonalMaxDrawCm,
                leftGripMode ?? _initialLeftGripMode,
                rightGripMode ?? _initialRightGripMode);
            _session.OnArrowFired += HandleArrowFired;
#if UNITY_INCLUDE_TESTS
            OnSessionCreated?.Invoke(_session);
#endif
        }

        public WeaponFrameOutput StepFrame(in WeaponFrameInput input)
        {
            EnsureInitialized();
#if UNITY_INCLUDE_TESTS
            OnSessionConsuming?.Invoke(_session);
#endif
            _lastOutput = _session.Step(in input);
            return _lastOutput;
        }

        public void SetHandGripMode(HandSide hand, GripMode mode)
        {
            EnsureInitialized();
            _session.SetHandGripMode(hand, mode);
        }

        public bool TrySetPersonalMaxDrawCm(int centimeters)
        {
            EnsureInitialized();
            return _session.TrySetPersonalMaxDrawCm(centimeters);
        }

        public void SetWeaponProfile(WeaponProfile profile)
        {
            EnsureInitialized();
            _weaponProfile = profile;
            _session.SetWeaponProfile(profile);
        }

        internal void ReleaseSession()
        {
            if (_session == null) return;
            _session.Motion = null;
            _session.OnArrowFired -= HandleArrowFired;
#if UNITY_INCLUDE_TESTS
            var released = _session;
#endif
            _session = null;
#if UNITY_INCLUDE_TESTS
            OnSessionReleased?.Invoke(released);
#endif
        }

        private void OnDestroy()
        {
            ReleaseSession();
            OnArrowFired = null;
        }

        private void EnsureInitialized()
        {
            if (_session == null)
            {
                Initialize();
            }
        }

        private void HandleArrowFired(ArrowShotResult shotResult)
        {
            OnArrowFired?.Invoke(shotResult);
        }
    }
}

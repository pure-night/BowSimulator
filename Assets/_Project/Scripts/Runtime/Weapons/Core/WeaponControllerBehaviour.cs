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
        private bool _isShutdownStopped;
        private Delegate _cachedOnArrowFiredKey;
        private Delegate[] _cachedOnArrowFiredList;

        public event Action<ArrowShotResult> OnArrowFired;

#if UNITY_INCLUDE_TESTS
        /// <summary>시험 전용 읽기 관찰점. 실제 무기 세션을 만든 직후 알립니다.</summary>
        public static event Action<WeaponExecutionSession> OnSessionCreated;

        /// <summary>시험 전용 읽기 관찰점. 세션이 한 프레임을 소비하기 직전에 알립니다.</summary>
        public static event Action<WeaponExecutionSession> OnSessionConsuming;

        /// <summary>시험 전용 읽기 관찰점. 연결을 끊고 세션을 놓은 직후 알립니다.</summary>
        public static event Action<WeaponExecutionSession> OnSessionReleased;
#endif

        public bool IsShutdownStopped => _isShutdownStopped;

        public WeaponExecutionSession Session
        {
            get
            {
                if (_isShutdownStopped) return _session;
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
            if (_isShutdownStopped) return;

            ReleaseSessionInternal(isShutdown: false);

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
            if (_isShutdownStopped) return default;
            EnsureInitialized();
            if (_isShutdownStopped || _session == null || _session.IsShutdownStopped) return default;
#if UNITY_INCLUDE_TESTS
            OnSessionConsuming?.Invoke(_session);
#endif
            if (_isShutdownStopped || _session == null || _session.IsShutdownStopped) return default;
            WeaponFrameOutput output = _session.Step(in input);
            if (_isShutdownStopped || _session == null || _session.IsShutdownStopped) return default;
            _lastOutput = output;
            return _lastOutput;
        }

        public void SetHandGripMode(HandSide hand, GripMode mode)
        {
            if (_isShutdownStopped) return;
            EnsureInitialized();
            if (_isShutdownStopped || _session == null) return;
            _session.SetHandGripMode(hand, mode);
        }

        public bool TrySetPersonalMaxDrawCm(int centimeters)
        {
            if (_isShutdownStopped) return false;
            EnsureInitialized();
            if (_isShutdownStopped || _session == null) return false;
            return _session.TrySetPersonalMaxDrawCm(centimeters);
        }

        public void SetWeaponProfile(WeaponProfile profile)
        {
            if (_isShutdownStopped) return;
            EnsureInitialized();
            if (_isShutdownStopped || _session == null) return;
            _weaponProfile = profile;
            _session.SetWeaponProfile(profile);
        }

        /// <summary>
        /// 종료 T0 초입에서 진행·통지·세션 재생성만 먼저 봉쇄한다. 실제 세션 해제는 ReleaseSession 1회가 담당한다.
        /// </summary>
        internal void StopForShutdown()
        {
            if (_isShutdownStopped) return;
            _isShutdownStopped = true;
            _session?.StopForShutdown();
            OnArrowFired = null;
            _cachedOnArrowFiredKey = null;
            _cachedOnArrowFiredList = null;
        }

        internal void ReleaseSession()
        {
            ReleaseSessionInternal(isShutdown: true);
        }

        private void ReleaseSessionInternal(bool isShutdown)
        {
            if (isShutdown)
            {
                StopForShutdown();
            }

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
        }

        private void EnsureInitialized()
        {
            if (_isShutdownStopped) return;
            if (_session == null)
            {
                Initialize();
            }
        }

        private void HandleArrowFired(ArrowShotResult shotResult)
        {
            if (_isShutdownStopped)
            {
                return;
            }

            Action<ArrowShotResult> initial = OnArrowFired;
            if (initial == null)
            {
                _cachedOnArrowFiredKey = null;
                _cachedOnArrowFiredList = null;
                return;
            }

            if (!ReferenceEquals(initial, _cachedOnArrowFiredKey) || _cachedOnArrowFiredList == null)
            {
                _cachedOnArrowFiredKey = initial;
                _cachedOnArrowFiredList = initial.GetInvocationList();
            }

            Delegate[] list = _cachedOnArrowFiredList;
            Delegate snapshotAtStart = _cachedOnArrowFiredKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (_isShutdownStopped)
                {
                    return;
                }

                Action<ArrowShotResult> current = OnArrowFired;
                if (current == null)
                {
                    return;
                }

                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) && !HasOnArrowFiredHandler(current, target))
                {
                    continue;
                }

                ((Action<ArrowShotResult>)target).Invoke(shotResult);
            }
        }

        private bool HasOnArrowFiredHandler(Action<ArrowShotResult> current, Delegate target)
        {
            if (!ReferenceEquals(current, _cachedOnArrowFiredKey) || _cachedOnArrowFiredList == null)
            {
                _cachedOnArrowFiredKey = current;
                _cachedOnArrowFiredList = current.GetInvocationList();
            }

            Delegate[] list = _cachedOnArrowFiredList;
            for (int i = 0; i < list.Length; i++)
            {
                if (ReferenceEquals(list[i], target) || list[i].Equals(target))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

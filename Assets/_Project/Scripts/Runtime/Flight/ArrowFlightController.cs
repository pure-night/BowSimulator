using System;
using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 임의의 화살 시각 오브젝트에 독립적으로 부착해 결정론적 탄도 비행과 충돌을 구동하는 컴포넌트 (§4.1~§4.5).
    /// 무기·점수판·회수·아트·UI에 의존하지 않으며, 발사 입력(촉 월드 위치·방향·속력·질량)만 받아
    /// 최초/후속 충돌 및 비행 종료(박힘·낙하·구역 이탈·시간 초과)를 이벤트로 통지한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArrowFlightController : MonoBehaviour
    {
        [Header("설정 및 시각 대상")]
        [SerializeField] private ArrowFlightConfig _flightConfig;

        [Tooltip("비행 위치·회전을 적용할 대상 Transform. 비어 있으면 이 컴포넌트의 Transform을 사용한다.")]
        [SerializeField] private Transform _visualRoot;

        [Tooltip("화살 촉 위치를 가리키는 자식 Transform (선택). 비어 있으면 Tip Local Offset을 사용한다.")]
        [SerializeField] private Transform _tipPoint;

        [Tooltip("Tip Point가 비어 있을 때 Visual Root 기준 촉의 로컬 오프셋.")]
        [SerializeField] private Vector3 _tipLocalOffset = Vector3.zero;

        [Header("낙하 및 종료 처리")]
        [Tooltip("떨어짐(Drop) 종료 시 물리 굴림을 활성화할 Rigidbody (선택).")]
        [SerializeField] private Rigidbody _dropRigidbody;

        [SerializeField] private bool _enableDynamicRigidbodyOnDrop = true;

        [Tooltip("구역 이탈 또는 최대 비행 시간 초과 시 오브젝트를 자동 파괴할지 여부. 풀링 사용 시 false 유지.")]
        [SerializeField] private bool _autoDestroyOnOutOfBoundsOrTimeout = false;

        [Tooltip("true이면 Update 자동 갱신을 끄고 외부에서 StepFlight(dt)로 직접 진행한다 (테스트·결정론 제어용).")]
        [SerializeField] private bool _useManualStepping = false;

        [Tooltip("비행 중 자기 충돌에서 제외할 Collider 목록. 비어 있으면 Awake 시 자식 Collider를 자동 수집한다.")]
        [SerializeField] private Collider[] _selfIgnoredColliders;

        private readonly ArrowFlightSimulation _simulation = new ArrowFlightSimulation();

        private Action<ArrowImpactInfo> _handleImpactCallback;
        private Action<ArrowFlightEndInfo> _handleFlightEndedCallback;
        private Delegate _cachedFirstImpactKey;
        private Delegate[] _cachedFirstImpactList;
        private Delegate _cachedSubsequentImpactKey;
        private Delegate[] _cachedSubsequentImpactList;
        private Delegate _cachedAnyImpactKey;
        private Delegate[] _cachedAnyImpactList;
        private Delegate _cachedFlightEndedKey;
        private Delegate[] _cachedFlightEndedList;

        private Vector3 _cachedTipOffsetScaled;
        private Vector3 _lastAppliedForward = Vector3.forward;
        private Vector3 _referenceUp = Vector3.up;
        private bool _isInitialized;
        private bool _isShutdownBlocked;
        private IArrowSegmentCaster _caster;

#if UNITY_INCLUDE_TESTS
        public static ID5FlightObserver D5Observer { get; set; }
        public static event Action<ArrowFlightController> OnFlightStarted;
        private ArrowFlightSimulation.D5FixedStepCallback _d5StepCallback;
#endif

        internal Recovery.IArrowFadeTarget FadeTarget { get; private set; }
        internal Action<ArrowFlightController, ArrowFlightEndInfo> ManagedFlightEndedHandler { get; set; }

        internal void PrimeEventCaches()
        {
            EventDispatchCache.Resolve(OnFirstImpact, ref _cachedFirstImpactKey, ref _cachedFirstImpactList);
            EventDispatchCache.Resolve(OnSubsequentImpact, ref _cachedSubsequentImpactKey, ref _cachedSubsequentImpactList);
            EventDispatchCache.Resolve(OnAnyImpact, ref _cachedAnyImpactKey, ref _cachedAnyImpactList);
            EventDispatchCache.Resolve(OnFlightEnded, ref _cachedFlightEndedKey, ref _cachedFlightEndedList);
        }

        public void BindReferences(IArrowSegmentCaster caster, Rigidbody body, Collider[] colliders,
            Recovery.IArrowFadeTarget fadeTarget = null)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            _caster = caster ?? throw new ArgumentNullException(nameof(caster));
            _dropRigidbody = body;
            _selfIgnoredColliders = colliders;
            FadeTarget = fadeTarget;
        }

        /// <summary>화살의 최초 충돌 시 1회 발생한다.</summary>
        public event Action<ArrowImpactInfo> OnFirstImpact;

        /// <summary>튕김 또는 관통 이후 2번째 이상의 후속 충돌마다 발생한다.</summary>
        public event Action<ArrowImpactInfo> OnSubsequentImpact;

        /// <summary>최초·후속을 포함한 모든 충돌마다 시간 순서대로 발생한다.</summary>
        public event Action<ArrowImpactInfo> OnAnyImpact;

        /// <summary>박힘, 떨어짐, 구역 이탈, 최대 비행 시간 초과 또는 취소로 비행이 종료될 때 1회 발생한다.</summary>
        public event Action<ArrowFlightEndInfo> OnFlightEnded;

        public ArrowFlightConfig FlightConfig => _flightConfig;
        public Transform VisualRoot => _visualRoot != null ? _visualRoot : transform;
        public Transform TipPoint => _tipPoint;
        public Vector3 TipLocalOffset => _tipLocalOffset;
        public Rigidbody DropRigidbody => _dropRigidbody;
        public ArrowFlightState State => _simulation.State;
        public bool IsFlying => !_isShutdownBlocked && _simulation.IsFlying;
        public bool IsShutdownBlocked => _isShutdownBlocked;
        public Vector3 CurrentTipPosition => _simulation.CurrentTipPosition;
        public Vector3 CurrentVelocity => _simulation.CurrentVelocity;
        public float SimulatedFlightTime => _simulation.SimulatedFlightTime;
        public int ImpactCount => _simulation.ImpactCount;
        public int RicochetCount => _simulation.RicochetCount;
        public bool HasRicocheted => _simulation.HasRicocheted;
        public bool HasPenetrated => _simulation.HasPenetrated;
        public bool HasFirstImpact => _simulation.HasFirstImpact;
        public ArrowImpactInfo FirstImpact => _simulation.FirstImpact;
        public bool HasLastImpact => _simulation.HasLastImpact;
        public ArrowImpactInfo LastImpact => _simulation.LastImpact;
        public ArrowFlightEndInfo LastEndInfo => _simulation.LastEndInfo;

        public bool UseManualStepping
        {
            get => _useManualStepping;
            set => _useManualStepping = value;
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            StopForShutdown();
        }

        private void Update()
        {
            if (_isShutdownBlocked)
            {
                return;
            }

#if UNITY_INCLUDE_TESTS
            ID5FlightObserver observer = D5Observer;
            bool isFlyingBeforeStep = _simulation.IsFlying;
            observer?.OnAutoUpdateEnter(this, Time.deltaTime, isFlyingBeforeStep, _useManualStepping);
#endif
            if (_useManualStepping || !_simulation.IsFlying)
            {
#if UNITY_INCLUDE_TESTS
                observer?.OnAutoUpdateExit(this, Time.deltaTime, isFlyingBeforeStep);
#endif
                return;
            }

            StepFlight(Time.deltaTime);
#if UNITY_INCLUDE_TESTS
            observer?.OnAutoUpdateExit(this, Time.deltaTime, isFlyingBeforeStep);
#endif
        }

        /// <summary>
        /// T0 종료 차단: 자동/수동 진행·충돌·낙하 물리·이벤트 구독을 즉시 영구 중지한다.
        /// </summary>
        public void StopForShutdown()
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            _isShutdownBlocked = true;
            enabled = false;
            _simulation.HaltForShutdown();

            OnFirstImpact = null;
            OnSubsequentImpact = null;
            OnAnyImpact = null;
            OnFlightEnded = null;
            ManagedFlightEndedHandler = null;
            EventDispatchCache.Clear(ref _cachedFirstImpactKey, ref _cachedFirstImpactList);
            EventDispatchCache.Clear(ref _cachedSubsequentImpactKey, ref _cachedSubsequentImpactList);
            EventDispatchCache.Clear(ref _cachedAnyImpactKey, ref _cachedAnyImpactList);
            EventDispatchCache.Clear(ref _cachedFlightEndedKey, ref _cachedFlightEndedList);

            if (_dropRigidbody != null)
            {
                if (!_dropRigidbody.isKinematic)
                {
                    _dropRigidbody.linearVelocity = Vector3.zero;
                    _dropRigidbody.angularVelocity = Vector3.zero;
                }

                _dropRigidbody.isKinematic = true;
                _dropRigidbody.useGravity = false;
            }
        }

        /// <summary>
        /// 런타임 또는 테스트에서 설정과 시각 참조를 코드로 연결한다.
        /// </summary>
        public void Configure(
            ArrowFlightConfig config,
            Transform visualRoot = null,
            Transform tipPoint = null,
            Vector3? tipLocalOffset = null,
            bool useManualStepping = false,
            bool enableDynamicRigidbodyOnDrop = true,
            bool autoDestroyOnOutOfBoundsOrTimeout = false)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            EnsureInitialized();
            _flightConfig = config;
            if (visualRoot != null)
            {
                _visualRoot = visualRoot;
            }

            if (tipPoint != null)
            {
                _tipPoint = tipPoint;
            }

            if (tipLocalOffset.HasValue)
            {
                _tipLocalOffset = tipLocalOffset.Value;
            }

            _useManualStepping = useManualStepping;
            _enableDynamicRigidbodyOnDrop = enableDynamicRigidbodyOnDrop;
            _autoDestroyOnOutOfBoundsOrTimeout = autoDestroyOnOutOfBoundsOrTimeout;
            CacheTipOffset();
        }

        /// <summary>
        /// 촉 월드 위치·방향·속력·질량만으로 즉시 화살 비행을 시작한다 (§4.1).
        /// </summary>
        public void Launch(
            Vector3 tipWorldPosition,
            Vector3 direction,
            float speedMetersPerSecond,
            float massKg = ArrowBallisticsConstants.DefaultArrowMassKg,
            Vector3 windVelocity = default)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            ArrowLaunchParams launchParams = new ArrowLaunchParams(
                tipWorldPosition,
                direction,
                speedMetersPerSecond,
                massKg,
                windVelocity);
            Launch(launchParams, null, null);
        }

        /// <summary>
        /// <see cref="ArrowLaunchParams"/>로 즉시 화살 비행을 시작한다.
        /// 발사 순간을 화살 독립 시계 0초로 초기화하며, 시각 오브젝트를 즉시 발사 자세에 정렬한다.
        /// </summary>
        public void Launch(
            ArrowLaunchParams launchParams,
            ArrowFlightConfig overrideConfig = null,
            IArrowSegmentCaster overrideCaster = null)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            EnsureInitialized();
            CacheTipOffset();

#if UNITY_INCLUDE_TESTS
            ID5FlightObserver observer = D5Observer;
            _simulation.D5OnFixedStep = observer != null ? _d5StepCallback : null;
            observer?.OnLaunchEnter(this, in launchParams);
#endif

            if (_dropRigidbody != null)
            {
                if (!_dropRigidbody.isKinematic)
                {
                    _dropRigidbody.linearVelocity = Vector3.zero;
                    _dropRigidbody.angularVelocity = Vector3.zero;
                }

                _dropRigidbody.isKinematic = true;
                _dropRigidbody.useGravity = false;
            }

            ArrowFlightConfig activeConfig = overrideConfig != null ? overrideConfig : _flightConfig;
            _simulation.Launch(launchParams, activeConfig, overrideCaster ?? _caster, _selfIgnoredColliders);

            InitializeOrientationFrame(launchParams.Direction);
            ApplyTipPose(launchParams.TipWorldPosition, launchParams.Direction);
#if UNITY_INCLUDE_TESTS
            observer?.OnLaunchComplete(this, in launchParams);
            if (!_isShutdownBlocked && _simulation.IsFlying)
            {
                OnFlightStarted?.Invoke(this);
            }
#endif
        }

        /// <summary>
        /// 지정한 경과 시간(초)만큼 비행을 진행하고 보간된 시각 자세를 반영한다.
        /// </summary>
        public void StepFlight(float deltaTime)
        {
            if (_isShutdownBlocked || !_simulation.IsFlying)
            {
                return;
            }

#if UNITY_INCLUDE_TESTS
            ID5FlightObserver observer = D5Observer;
            _simulation.D5OnFixedStep = observer != null ? _d5StepCallback : null;
            observer?.OnStepFlightEnter(this, deltaTime);
#endif
            _simulation.Advance(deltaTime, _handleImpactCallback, _handleFlightEndedCallback);

            if (!_isShutdownBlocked && _simulation.IsFlying)
            {
                _simulation.GetInterpolatedPose(out Vector3 interpolatedTip, out Vector3 interpolatedForward);
                ApplyTipPose(interpolatedTip, interpolatedForward);
#if UNITY_INCLUDE_TESTS
                if (observer != null)
                {
                    float alpha = Mathf.Clamp01(_simulation.D5Accumulator / ArrowBallisticsConstants.StepSeconds);
                    observer.OnInterpolatedPoseApplied(
                        this,
                        interpolatedTip,
                        interpolatedForward,
                        alpha,
                        _simulation.SimulatedFlightTime);
                }
#endif
            }
#if UNITY_INCLUDE_TESTS
            if (!_isShutdownBlocked)
            {
                observer?.OnStepFlightExit(this, deltaTime);
            }
#endif
        }

        /// <summary>
        /// 진행 중인 비행을 중단한다.
        /// </summary>
        public void CancelFlight()
        {
            if (_isShutdownBlocked || !_simulation.IsFlying)
            {
                return;
            }

            _simulation.CancelFlight(_handleFlightEndedCallback);
        }

        /// <summary>
        /// 회수·재사용을 위해 시뮬레이션 상태와 충돌 기록을 완전히 초기화한다 (§4.6).
        /// </summary>
        public void ResetToIdle()
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            EnsureInitialized();
            _simulation.ResetToIdle();

            if (_dropRigidbody != null)
            {
                if (!_dropRigidbody.isKinematic)
                {
                    _dropRigidbody.linearVelocity = Vector3.zero;
                    _dropRigidbody.angularVelocity = Vector3.zero;
                }

                _dropRigidbody.isKinematic = true;
                _dropRigidbody.useGravity = false;
            }
        }

        /// <summary>
        /// 화살 오늬(루트)와 촉의 월드 좌표를 반환한다.
        /// 기본 규약은 오늬가 루트, 진행 축 +Z, 길이 0.9m이다.
        /// </summary>
        public void GetShaftSegmentWorld(
            float defaultArrowLengthMeters,
            out Vector3 nockWorldPosition,
            out Vector3 tipWorldPosition)
        {
            Transform root = VisualRoot;
            nockWorldPosition = root.position;

            if (_tipPoint != null)
            {
                Vector3 tipPos = _tipPoint.position;
                if ((tipPos - nockWorldPosition).sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude)
                {
                    tipWorldPosition = tipPos;
                    return;
                }
            }

            if (_tipLocalOffset.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude)
            {
                tipWorldPosition = root.TransformPoint(_tipLocalOffset);
                return;
            }

            float length = Mathf.Max(0.01f, defaultArrowLengthMeters);
            tipWorldPosition = nockWorldPosition + (root.forward * length);
        }

        /// <summary>
        /// 외부 회수/뽑기 컨트롤러가 시각 루트의 월드 자세를 직접 반영할 때 사용한다.
        /// </summary>
        public void ApplyExternalRootPose(Vector3 rootWorldPosition, Quaternion rootWorldRotation)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            Transform root = VisualRoot;
            root.SetPositionAndRotation(rootWorldPosition, rootWorldRotation);
#if UNITY_INCLUDE_TESTS
            D5Observer?.OnExternalRootPoseApplied(this, rootWorldPosition, rootWorldRotation);
#endif
        }

        /// <summary>
        /// 낙하용 Rigidbody의 물리 활성화 여부를 외부에서 제어한다.
        /// </summary>
        public void SetDropPhysicsActive(bool isActive, Vector3 linearVelocity = default)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            EnsureInitialized();
            if (_dropRigidbody == null)
            {
                return;
            }

            if (isActive)
            {
                _dropRigidbody.isKinematic = false;
                _dropRigidbody.useGravity = true;
                _dropRigidbody.linearVelocity = linearVelocity;
                _dropRigidbody.angularVelocity = Vector3.zero;
            }
            else
            {
                if (!_dropRigidbody.isKinematic)
                {
                    _dropRigidbody.linearVelocity = Vector3.zero;
                    _dropRigidbody.angularVelocity = Vector3.zero;
                }

                _dropRigidbody.isKinematic = true;
                _dropRigidbody.useGravity = false;
            }
        }

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            _isInitialized = true;

            if (_visualRoot == null)
            {
                _visualRoot = transform;
            }

            _handleImpactCallback = HandleSimulationImpact;
            _handleFlightEndedCallback = HandleSimulationFlightEnded;
#if UNITY_INCLUDE_TESTS
            _d5StepCallback = HandleD5FixedStep;
#endif

            CacheTipOffset();
        }

#if UNITY_INCLUDE_TESTS
        private void HandleD5FixedStep(
            int stepIndex,
            float stepSeconds,
            Vector3 prevTipPosition,
            Vector3 currentTipPosition,
            Vector3 currentVelocity,
            float simulatedTime,
            float remainingAccumulator)
        {
            D5Observer?.OnPhysicsFixedStep(
                this,
                stepIndex,
                stepSeconds,
                prevTipPosition,
                currentTipPosition,
                currentVelocity,
                simulatedTime,
                remainingAccumulator);
        }
#endif

        private void CacheTipOffset()
        {
            Transform root = _visualRoot != null ? _visualRoot : transform;
            Vector3 localOffset = _tipPoint != null
                ? root.InverseTransformPoint(_tipPoint.position)
                : _tipLocalOffset;
            _cachedTipOffsetScaled = Vector3.Scale(localOffset, root.lossyScale);
        }

        private void HandleSimulationImpact(ArrowImpactInfo impactInfo)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            if (impactInfo.IsFirstImpact)
            {
                DispatchImpact(0, in impactInfo);
            }
            else
            {
                DispatchImpact(1, in impactInfo);
            }

            if (_isShutdownBlocked)
            {
                return;
            }

            DispatchImpact(2, in impactInfo);
        }

        private void HandleSimulationFlightEnded(ArrowFlightEndInfo endInfo)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            ApplyTipPose(endInfo.FinalTipPosition, endInfo.FinalDirection);

            if (_isShutdownBlocked)
            {
                return;
            }

            if (endInfo.EndReason == ArrowFlightEndReason.Dropped &&
                _enableDynamicRigidbodyOnDrop &&
                _dropRigidbody != null)
            {
                _dropRigidbody.isKinematic = false;
                _dropRigidbody.useGravity = true;
                _dropRigidbody.linearVelocity = endInfo.DropInitialVelocity;
            }

            DispatchFlightEnded(in endInfo);

            if (_isShutdownBlocked)
            {
                return;
            }

            ManagedFlightEndedHandler?.Invoke(this, endInfo);

            if (_isShutdownBlocked)
            {
                return;
            }

            if (_autoDestroyOnOutOfBoundsOrTimeout &&
                (endInfo.EndReason == ArrowFlightEndReason.OutOfBounds ||
                 endInfo.EndReason == ArrowFlightEndReason.MaxFlightTimeExceeded))
            {
                Destroy(gameObject);
            }
        }

        private void DispatchImpact(int slot, in ArrowImpactInfo impactInfo)
        {
            Action<ArrowImpactInfo> initial = GetImpactEvent(slot);
            Delegate[] list = ResolveImpactCache(slot, initial, out Delegate snapshotAtStart);
            if (list == null)
            {
                return;
            }

            for (int i = 0; i < list.Length; i++)
            {
                if (_isShutdownBlocked)
                {
                    return;
                }

                Action<ArrowImpactInfo> current = GetImpactEvent(slot);
                if (current == null)
                {
                    return;
                }

                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) &&
                    !HasImpactHandler(slot, current, target))
                {
                    continue;
                }

                ((Action<ArrowImpactInfo>)target).Invoke(impactInfo);
            }
        }

        private Action<ArrowImpactInfo> GetImpactEvent(int slot)
        {
            if (slot == 0) return OnFirstImpact;
            if (slot == 1) return OnSubsequentImpact;
            return OnAnyImpact;
        }

        private Delegate[] ResolveImpactCache(int slot, Delegate current, out Delegate snapshot)
        {
            if (slot == 0)
            {
                Delegate[] list = EventDispatchCache.Resolve(current, ref _cachedFirstImpactKey, ref _cachedFirstImpactList);
                snapshot = _cachedFirstImpactKey;
                return list;
            }

            if (slot == 1)
            {
                Delegate[] list = EventDispatchCache.Resolve(current, ref _cachedSubsequentImpactKey, ref _cachedSubsequentImpactList);
                snapshot = _cachedSubsequentImpactKey;
                return list;
            }

            Delegate[] anyList = EventDispatchCache.Resolve(current, ref _cachedAnyImpactKey, ref _cachedAnyImpactList);
            snapshot = _cachedAnyImpactKey;
            return anyList;
        }

        private bool HasImpactHandler(int slot, Delegate current, Delegate target)
        {
            if (slot == 0)
            {
                return EventDispatchCache.HasHandler(current, target, ref _cachedFirstImpactKey, ref _cachedFirstImpactList);
            }

            if (slot == 1)
            {
                return EventDispatchCache.HasHandler(current, target, ref _cachedSubsequentImpactKey, ref _cachedSubsequentImpactList);
            }

            return EventDispatchCache.HasHandler(current, target, ref _cachedAnyImpactKey, ref _cachedAnyImpactList);
        }

        private void DispatchFlightEnded(in ArrowFlightEndInfo endInfo)
        {
            Delegate[] list = EventDispatchCache.Resolve(OnFlightEnded, ref _cachedFlightEndedKey, ref _cachedFlightEndedList);
            if (list == null)
            {
                return;
            }

            Delegate snapshotAtStart = _cachedFlightEndedKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (_isShutdownBlocked)
                {
                    return;
                }

                Action<ArrowFlightEndInfo> current = OnFlightEnded;
                if (current == null)
                {
                    return;
                }

                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) &&
                    !EventDispatchCache.HasHandler(current, target, ref _cachedFlightEndedKey, ref _cachedFlightEndedList))
                {
                    continue;
                }

                ((Action<ArrowFlightEndInfo>)target).Invoke(endInfo);
            }
        }

        private void InitializeOrientationFrame(Vector3 initialForward)
        {
            Vector3 forward = initialForward.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                ? initialForward.normalized
                : Vector3.forward;

            _lastAppliedForward = forward;
            _referenceUp = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) < 0.999f
                ? Vector3.up
                : Vector3.right;
        }

        private void ApplyTipPose(Vector3 tipWorldPosition, Vector3 forwardDirection)
        {
            Transform root = _visualRoot != null ? _visualRoot : transform;

            Vector3 forward = forwardDirection.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                ? forwardDirection.normalized
                : _lastAppliedForward;

            float alignment = Vector3.Dot(_lastAppliedForward, forward);
            if (alignment < -0.999f)
            {
                _referenceUp = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) < 0.999f
                    ? Vector3.up
                    : Vector3.right;
            }
            else
            {
                Quaternion deltaRotation = Quaternion.FromToRotation(_lastAppliedForward, forward);
                Vector3 transportedUp = deltaRotation * _referenceUp;
                Vector3 projectedUp = Vector3.ProjectOnPlane(transportedUp, forward);
                if (projectedUp.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude)
                {
                    _referenceUp = projectedUp.normalized;
                }
                else
                {
                    _referenceUp = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) < 0.999f
                        ? Vector3.up
                        : Vector3.right;
                }
            }

            _lastAppliedForward = forward;
            Quaternion targetRotation = Quaternion.LookRotation(forward, _referenceUp);
            Vector3 rootWorldPosition = tipWorldPosition - (targetRotation * _cachedTipOffsetScaled);
            root.SetPositionAndRotation(rootWorldPosition, targetRotation);
        }
    }
}

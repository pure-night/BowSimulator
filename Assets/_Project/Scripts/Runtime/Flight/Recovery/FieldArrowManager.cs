using System;
using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 확정 명세 §4.6, §2.3(H12/H13/H23), §2.4 및 B7의 현장 화살 회수·60발 제한·0.3초 페이드를 관리하는 런타임 컴포넌트.
    /// 손 상태·득점·장면·아트에 직접 의존하지 않으며, ID 기반 후보 조회·뽑기·취소·재사용 API와 이벤트를 제공한다.
    /// 화살 시각 루트는 오늬(원점), 진행 축 +Z, 길이 0.9m를 기본 규약으로 사용한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FieldArrowManager : MonoBehaviour
    {
        private const float PlacedTimeComparisonEpsilon = 1e-5f;
        private const float FadeCompletionEpsilon = 1e-5f;

        [SerializeField] private ArrowRecoveryConfig _recoveryConfig;

        [Tooltip("true이면 Update 자동 갱신을 끄고 외부에서 Tick(dt)로 직접 진행한다 (테스트·결정론 제어용).")]
        [SerializeField] private bool _useManualTick = false;
        private bool _isPooled;

        private readonly List<FieldArrowRecord> _records = new List<FieldArrowRecord>(80);
        private readonly Dictionary<int, FieldArrowRecord> _recordById = new Dictionary<int, FieldArrowRecord>(80);
        private readonly Dictionary<ArrowFlightController, FieldArrowRecord> _recordByController =
            new Dictionary<ArrowFlightController, FieldArrowRecord>(80);
        private readonly Dictionary<Transform, FieldArrowRecord> _recordByVisualRoot =
            new Dictionary<Transform, FieldArrowRecord>(80);
        private readonly List<FieldArrowRecord> _pendingRemovals = new List<FieldArrowRecord>(8);
        private readonly List<int> _cancelAllScratchIds = new List<int>(4);

        private int _nextArrowId;
        private long _nextReleaseSequence;
        private float _elapsedTimeSeconds;
        private float _autoClockStartTime;
        private bool _isAutoClockInitialized;
        private bool _isShutdownBlocked;
        private Action<ArrowFlightController, ArrowFlightEndInfo> _managedFlightEndedHandler;

        private Delegate _cachedStateChangedKey;
        private Delegate[] _cachedStateChangedList;
        private Delegate _cachedGrabStartedKey;
        private Delegate[] _cachedGrabStartedList;
        private Delegate _cachedRecoveredKey;
        private Delegate[] _cachedRecoveredList;
        private Delegate _cachedPullCancelledKey;
        private Delegate[] _cachedPullCancelledList;
        private Delegate _cachedFadeStartedKey;
        private Delegate[] _cachedFadeStartedList;
        private Delegate _cachedFadeUpdatedKey;
        private Delegate[] _cachedFadeUpdatedList;
        private Delegate _cachedRemovedKey;
        private Delegate[] _cachedRemovedList;

        /// <summary>추적 중인 화살의 상태가 변경될 때 발생한다.</summary>
        public event Action<int, FieldArrowState> OnArrowStateChanged;

        /// <summary>박힌 화살을 잡아 뽑기 상태에 진입할 때 발생한다.</summary>
        public event Action<FieldArrowGrabResult> OnEmbeddedGrabStarted;

        /// <summary>박힌 화살 뽑기 완료 또는 떨어진 화살 즉시 회수로 재사용 준비가 끝났을 때 발생한다.</summary>
        public event Action<int, Transform, ArrowFlightController> OnArrowRecovered;

        /// <summary>박힌 화살 뽑기가 중단·이탈·취소되어 원래 깊이로 복귀했을 때 발생한다.</summary>
        public event Action<FieldArrowPullCancelResult> OnEmbeddedPullCancelled;

        /// <summary>60발 초과로 가장 오래된 1발이 0.3초 페이드 제거에 진입할 때 발생한다.</summary>
        public event Action<FieldArrowFadeUpdate> OnArrowFadeStarted;

        /// <summary>페이드 중인 화살의 알파(1 -> 0)가 갱신될 때마다 발생한다.</summary>
        public event Action<FieldArrowFadeUpdate> OnArrowFadeUpdated;

        /// <summary>페이드 완료, 구역 이탈, 시간 초과, 화살통 반환 등으로 화살이 최종 제거될 때 발생한다.</summary>
        public event Action<FieldArrowRemovalInfo> OnArrowRemoved;

        public ArrowRecoveryConfig RecoveryConfig => _recoveryConfig;
        public float ElapsedTimeSeconds => GetCurrentClockSeconds();
        public int TotalTrackedCount => _records.Count;
        public bool IsShutdownBlocked => _isShutdownBlocked;

        public bool UseManualTick
        {
            get => _useManualTick;
            set
            {
                if (_isShutdownBlocked || _useManualTick == value)
                {
                    return;
                }

                float currentClock = GetCurrentClockSeconds();
                _useManualTick = value;
                if (_useManualTick)
                {
                    _elapsedTimeSeconds = currentClock;
                }
                else
                {
                    _autoClockStartTime = Time.time - currentClock;
                    _isAutoClockInitialized = true;
                }
            }
        }

        /// <summary>현재 60발 제한에 세고 있는 현장 화살 수 (박힘 + 떨어짐).</summary>
        public int CountedFieldArrowCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _records.Count; i++)
                {
                    FieldArrowState state = _records[i].State;
                    if (state == FieldArrowState.Embedded || state == FieldArrowState.Dropped)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>현재 0.3초 페이드 중인 화살 수 (60발 미포함, 쥐기 불가).</summary>
        public int FadingArrowCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _records.Count; i++)
                {
                    if (_records[i].State == FieldArrowState.FadingOut)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>제거에서 보호되는 화살 수 (손에 듦 + 시위에 걸림 + 박힌 화살 뽑는 중).</summary>
        public int ProtectedArrowCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _records.Count; i++)
                {
                    FieldArrowState state = _records[i].State;
                    if (state == FieldArrowState.Held ||
                        state == FieldArrowState.Nocked ||
                        state == FieldArrowState.EmbeddedGrabbed)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>현재 비행 중인 화살 수 (60발 미포함).</summary>
        public int FlyingArrowCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _records.Count; i++)
                {
                    if (_records[i].State == FieldArrowState.Flying)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        private void Awake()
        {
            _managedFlightEndedHandler = HandleManagedFlightEnded;
            EnsureAutoClockInitialized();
        }

        internal void PrimeEventCaches()
        {
            EventDispatchCache.Resolve(OnArrowStateChanged, ref _cachedStateChangedKey, ref _cachedStateChangedList);
            EventDispatchCache.Resolve(OnEmbeddedGrabStarted, ref _cachedGrabStartedKey, ref _cachedGrabStartedList);
            EventDispatchCache.Resolve(OnArrowRecovered, ref _cachedRecoveredKey, ref _cachedRecoveredList);
            EventDispatchCache.Resolve(OnEmbeddedPullCancelled, ref _cachedPullCancelledKey, ref _cachedPullCancelledList);
            EventDispatchCache.Resolve(OnArrowFadeStarted, ref _cachedFadeStartedKey, ref _cachedFadeStartedList);
            EventDispatchCache.Resolve(OnArrowFadeUpdated, ref _cachedFadeUpdatedKey, ref _cachedFadeUpdatedList);
            EventDispatchCache.Resolve(OnArrowRemoved, ref _cachedRemovedKey, ref _cachedRemovedList);
        }

        private void Update()
        {
            if (_isShutdownBlocked || _useManualTick)
            {
                return;
            }

            Tick(Time.deltaTime);
        }

        private void OnDestroy() => ReleaseRecords();

        internal void StopForShutdown() => ReleaseRecords();

        internal void ReleaseRecords()
        {
            _isShutdownBlocked = true;
            enabled = false;
            OnArrowStateChanged = null;
            OnEmbeddedGrabStarted = null;
            OnArrowRecovered = null;
            OnEmbeddedPullCancelled = null;
            OnArrowFadeStarted = null;
            OnArrowFadeUpdated = null;
            OnArrowRemoved = null;
            EventDispatchCache.Clear(ref _cachedStateChangedKey, ref _cachedStateChangedList);
            EventDispatchCache.Clear(ref _cachedGrabStartedKey, ref _cachedGrabStartedList);
            EventDispatchCache.Clear(ref _cachedRecoveredKey, ref _cachedRecoveredList);
            EventDispatchCache.Clear(ref _cachedPullCancelledKey, ref _cachedPullCancelledList);
            EventDispatchCache.Clear(ref _cachedFadeStartedKey, ref _cachedFadeStartedList);
            EventDispatchCache.Clear(ref _cachedFadeUpdatedKey, ref _cachedFadeUpdatedList);
            EventDispatchCache.Clear(ref _cachedRemovedKey, ref _cachedRemovedList);
            for (int i = 0; i < _records.Count; i++)
            {
                UnsubscribeFlightEnded(_records[i]);
            }

            _records.Clear();
            _recordById.Clear();
            _recordByController.Clear();
            _recordByVisualRoot.Clear();
            _pendingRemovals.Clear();
            _cancelAllScratchIds.Clear();
        }

        /// <summary>
        /// 런타임 또는 테스트에서 회수 설정과 수동 틱 모드를 연결한다.
        /// </summary>
        public void Configure(ArrowRecoveryConfig config, bool useManualTick = false, bool isPooled = false)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            _isPooled = isPooled;
            _recoveryConfig = config;
            UseManualTick = useManualTick;
        }

        /// <summary>
        /// 내부 시계를 진행하고, 페이드 중인 화살의 0.3초 감소와 낙하 화살의 구역 이탈을 갱신한다.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (_isShutdownBlocked || deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            {
                return;
            }

            if (_useManualTick)
            {
                _elapsedTimeSeconds += deltaTime;
            }
            else
            {
                EnsureAutoClockInitialized();
                _elapsedTimeSeconds = Time.time - _autoClockStartTime;
            }

            float fadeDuration = GetFadeOutDurationSeconds();
            bool isDroppedBoundsChecked = GetUseRangeBoundsForDroppedArrows();
            Vector3 boundsMin = GetRangeBoundsMin();
            Vector3 boundsMax = GetRangeBoundsMax();

            _pendingRemovals.Clear();

            for (int i = 0; i < _records.Count; i++)
            {
                if (_isShutdownBlocked)
                {
                    return;
                }

                FieldArrowRecord record = _records[i];

                if (record.State == FieldArrowState.FadingOut)
                {
                    record.FadeElapsedSeconds += deltaTime;
                    float alpha = Mathf.Clamp01(1f - (record.FadeElapsedSeconds / fadeDuration));
                    record.FadeAlpha = alpha;
                    record.FadeTarget?.SetFadeAlpha(alpha);

                    FieldArrowFadeUpdate update = new FieldArrowFadeUpdate(
                        record.ArrowId,
                        record.VisualRoot,
                        record.FlightController,
                        alpha,
                        record.FadeElapsedSeconds,
                        fadeDuration);
                    DispatchFadeUpdated(in update);

                    if (_isShutdownBlocked)
                    {
                        return;
                    }

                    if (record.FadeElapsedSeconds + FadeCompletionEpsilon >= fadeDuration)
                    {
                        record.PendingRemovalReason = FieldArrowRemovalReason.FieldLimitEvicted;
                        _pendingRemovals.Add(record);
                    }
                }
                else if (record.State == FieldArrowState.Dropped && isDroppedBoundsChecked)
                {
                    Transform root = record.VisualRoot;
                    if (root == null)
                    {
                        record.PendingRemovalReason = FieldArrowRemovalReason.Cancelled;
                        _pendingRemovals.Add(record);
                    }
                    else if (!ArrowBallisticsIntegrator.IsWithinBounds(DroppedTip(record), boundsMin, boundsMax))
                    {
                        record.PendingRemovalReason = FieldArrowRemovalReason.OutOfBounds;
                        _pendingRemovals.Add(record);
                    }
                }
            }

            for (int i = 0; i < _pendingRemovals.Count; i++)
            {
                if (_isShutdownBlocked)
                {
                    return;
                }

                FieldArrowRecord toRemove = _pendingRemovals[i];
                RemoveRecordInternal(toRemove, toRemove.PendingRemovalReason);
            }

            _pendingRemovals.Clear();
        }

        /// <summary>
        /// 손에 쥔 화살을 보호 상태로 등록한다 (60발 미포함, 제거 보호).
        /// 동일 <see cref="ArrowFlightController"/> 또는 시각 루트의 이전 기록이 있으면 정리하고 새 ID를 발급한다.
        /// </summary>
        public int RegisterHeldArrow(ArrowFlightController controller, Transform visualRoot = null)
        {
            if (_isShutdownBlocked)
            {
                return 0;
            }

            Transform resolvedRoot = ResolveVisualRoot(controller, visualRoot);
            if (resolvedRoot == null)
            {
                throw new ArgumentException("시각 루트 또는 ArrowFlightController 중 하나는 반드시 필요합니다.");
            }

            DetachExistingRecords(controller, resolvedRoot);
            controller?.SetDropPhysicsActive(false);
            controller?.ResetToIdle();

            FieldArrowRecord record = CreateRecord(controller, resolvedRoot, FieldArrowState.Held, releaseSequence: 0, fadeTarget: controller?.FadeTarget);
            NotifyStateChanged(record);
            return record.ArrowId;
        }

        /// <summary>
        /// 활 시위에 걸린 화살을 보호 상태로 등록한다 (60발 미포함, 제거 보호).
        /// </summary>
        public int RegisterNockedArrow(ArrowFlightController controller, Transform visualRoot = null)
        {
            if (_isShutdownBlocked)
            {
                return 0;
            }

            Transform resolvedRoot = ResolveVisualRoot(controller, visualRoot);
            if (resolvedRoot == null)
            {
                throw new ArgumentException("시각 루트 또는 ArrowFlightController 중 하나는 반드시 필요합니다.");
            }

            DetachExistingRecords(controller, resolvedRoot);
            controller?.SetDropPhysicsActive(false);
            controller?.ResetToIdle();

            FieldArrowRecord record = CreateRecord(controller, resolvedRoot, FieldArrowState.Nocked, releaseSequence: 0, fadeTarget: controller?.FadeTarget);
            NotifyStateChanged(record);
            return record.ArrowId;
        }

        /// <summary>
        /// 화살을 발사하고 비행·착탄·낙하·구역 이탈을 자동 추적하도록 등록한다.
        /// 회수한 화살의 <see cref="ArrowFlightController"/>를 그대로 전달해 재발사할 수 있다.
        /// </summary>
        public int RegisterLaunchedArrow(
            ArrowFlightController controller,
            ArrowLaunchParams launchParams,
            ArrowFlightConfig overrideFlightConfig = null,
            IArrowSegmentCaster overrideCaster = null)
        {
            if (_isShutdownBlocked)
            {
                return 0;
            }

            if (controller == null)
            {
                throw new ArgumentNullException(nameof(controller));
            }

            Transform visualRoot = controller.VisualRoot;
            DetachExistingRecords(controller, visualRoot);

            long releaseSeq = ++_nextReleaseSequence;
            FieldArrowRecord record = CreateRecord(controller, visualRoot, FieldArrowState.Flying, releaseSeq, fadeTarget: controller?.FadeTarget);
            SubscribeFlightEnded(record);
            NotifyStateChanged(record);

            if (_isShutdownBlocked)
            {
                return 0;
            }

            controller.Launch(launchParams, overrideFlightConfig, overrideCaster);
            return record.ArrowId;
        }

        /// <summary>
        /// 이미 추적 중인 보호 상태(<see cref="FieldArrowState.Held"/> 또는 <see cref="FieldArrowState.Nocked"/>)의 화살을
        /// 동일 ID 그대로 재발사한다 (§4.6 다시 쓰기).
        /// </summary>
        public bool LaunchTrackedArrow(
            int arrowId,
            ArrowLaunchParams launchParams,
            ArrowFlightConfig overrideFlightConfig = null,
            IArrowSegmentCaster overrideCaster = null)
        {
            if (_isShutdownBlocked || !_recordById.TryGetValue(arrowId, out FieldArrowRecord record) || record.FlightController == null)
            {
                return false;
            }

            if (record.State != FieldArrowState.Held && record.State != FieldArrowState.Nocked)
            {
                return false;
            }

            record.State = FieldArrowState.Flying;
            record.ReleaseSequence = ++_nextReleaseSequence;
            record.PlacedTime = 0f;
            record.HasPlacedOrder = false;
            record.EmbedDepthMeters = 0f;
            record.CurrentPullDistanceMeters = 0f;
            record.RequiredPullDistanceMeters = 0f;
            record.FadeElapsedSeconds = 0f;
            record.FadeAlpha = 1f;
            record.FadeTarget?.SetFadeAlpha(1f);

            SubscribeFlightEnded(record);
            NotifyStateChanged(record);

            if (_isShutdownBlocked)
            {
                return false;
            }

            record.FlightController.Launch(launchParams, overrideFlightConfig, overrideCaster);
            return true;
        }

        /// <summary>
        /// 이미 <see cref="ArrowFlightController.Launch"/>가 호출된 비행 화살을 추적에 등록한다.
        /// </summary>
        public int RegisterAlreadyFlyingArrow(ArrowFlightController controller)
        {
            if (_isShutdownBlocked)
            {
                return 0;
            }

            if (controller == null)
            {
                throw new ArgumentNullException(nameof(controller));
            }

            Transform visualRoot = controller.VisualRoot;
            DetachExistingRecords(controller, visualRoot);

            long releaseSeq = ++_nextReleaseSequence;
            FieldArrowRecord record = CreateRecord(controller, visualRoot, FieldArrowState.Flying, releaseSeq, fadeTarget: controller?.FadeTarget);

            if (controller.IsFlying)
            {
                SubscribeFlightEnded(record);
                NotifyStateChanged(record);
            }
            else if (controller.State == ArrowFlightState.Embedded || controller.State == ArrowFlightState.Dropped)
            {
                HandleTrackedFlightEnded(record, controller.LastEndInfo);
            }
            else if (controller.State == ArrowFlightState.EndedOutOfBounds)
            {
                RemoveRecordInternal(record, FieldArrowRemovalReason.OutOfBounds);
            }
            else if (controller.State == ArrowFlightState.EndedTimeout)
            {
                RemoveRecordInternal(record, FieldArrowRemovalReason.MaxFlightTimeExceeded);
            }
            else
            {
                NotifyStateChanged(record);
            }

            return record.ArrowId;
        }

        /// <summary>
        /// 손에서 놓았거나 조준 취소·막힘 등으로 떨어진 화살을 현장 낙하 상태로 등록한다 (§4.6).
        /// 구역 밖에서 놓은 경우 60발에 세지 않고 즉시 구역 이탈로 제거하며,
        /// 구역 안이면 60발 제한에 포함해 61번째가 될 때 가장 오래된 1발을 같은 프레임에 0.3초 페이드로 전환한다.
        /// </summary>
        public int RegisterDroppedArrow(
            ArrowFlightController controller,
            Transform visualRoot = null,
            Vector3 initialVelocity = default,
            bool enableDropPhysics = false)
        {
            if (_isShutdownBlocked)
            {
                return 0;
            }

            Transform resolvedRoot = ResolveVisualRoot(controller, visualRoot);
            if (resolvedRoot == null)
            {
                throw new ArgumentException("시각 루트 또는 ArrowFlightController 중 하나는 반드시 필요합니다.");
            }

            DetachExistingRecords(controller, resolvedRoot);
            if (controller != null) controller.ResetToIdle();

            long releaseSeq = ++_nextReleaseSequence;
            FieldArrowRecord record = CreateRecord(controller, resolvedRoot, FieldArrowState.Dropped, releaseSeq, fadeTarget: controller?.FadeTarget);

            if (enableDropPhysics && controller != null)
            {
                controller.SetDropPhysicsActive(true, initialVelocity);
            }

            if (IsDroppedOutsideBounds(record))
            {
                record.State = FieldArrowState.Held;
                RemoveRecordInternal(record, FieldArrowRemovalReason.OutOfBounds);
                return record.ArrowId;
            }

            record.PlacedTime = GetCurrentClockSeconds();
            record.HasPlacedOrder = true;
            NotifyStateChanged(record);

            EnforceFieldLimit();
            return record.ArrowId;
        }

        /// <summary>
        /// 이미 추적 중인 보호 상태(<see cref="FieldArrowState.Held"/> 또는 <see cref="FieldArrowState.Nocked"/>)의 화살을
        /// 손에서 놓거나 조준 취소로 현장 낙하 상태로 전환한다 (§4.6).
        /// </summary>
        public bool DropTrackedArrow(
            int arrowId,
            Vector3 initialVelocity = default,
            bool enableDropPhysics = false)
        {
            if (_isShutdownBlocked || !_recordById.TryGetValue(arrowId, out FieldArrowRecord record) || record.VisualRoot == null)
            {
                return false;
            }

            if (record.State != FieldArrowState.Held && record.State != FieldArrowState.Nocked)
            {
                return false;
            }

            if (enableDropPhysics && record.FlightController != null)
            {
                record.FlightController.SetDropPhysicsActive(true, initialVelocity);
            }

            if (IsDroppedOutsideBounds(record))
            {
                RemoveRecordInternal(record, FieldArrowRemovalReason.OutOfBounds);
                return true;
            }

            record.State = FieldArrowState.Dropped;
            record.ReleaseSequence = ++_nextReleaseSequence;
            record.PlacedTime = GetCurrentClockSeconds();
            record.HasPlacedOrder = true;
            record.EmbedDepthMeters = 0f;
            NotifyStateChanged(record);

            EnforceFieldLimit();
            return true;
        }

        /// <summary>
        /// 손에 든 화살을 시위 걸림 보호 상태로 전환한다 (60발 미포함 유지).
        /// </summary>
        public bool TransitionToNocked(int arrowId)
        {
            if (_isShutdownBlocked || !_recordById.TryGetValue(arrowId, out FieldArrowRecord record))
            {
                return false;
            }

            if (record.State != FieldArrowState.Held)
            {
                return false;
            }

            record.State = FieldArrowState.Nocked;
            NotifyStateChanged(record);
            return true;
        }

        /// <summary>
        /// 시위에 걸린 화살을 되찾아 손 보유 보호 상태로 전환한다 (60발 미포함 유지).
        /// </summary>
        public bool TransitionToHeld(int arrowId)
        {
            if (_isShutdownBlocked || !_recordById.TryGetValue(arrowId, out FieldArrowRecord record))
            {
                return false;
            }

            if (record.State != FieldArrowState.Nocked)
            {
                return false;
            }

            record.State = FieldArrowState.Held;
            NotifyStateChanged(record);
            return true;
        }

        /// <summary>
        /// 손에 든 화살을 화살통으로 되돌려 넣어 관리 대상에서 제거한다 (H9).
        /// </summary>
        public bool ReturnToQuiver(int arrowId)
        {
            if (_isShutdownBlocked || !_recordById.TryGetValue(arrowId, out FieldArrowRecord record))
            {
                return false;
            }

            if (record.State != FieldArrowState.Held && record.State != FieldArrowState.Nocked)
            {
                return false;
            }

            RemoveRecordInternal(record, FieldArrowRemovalReason.ReturnedToQuiver);
            return true;
        }

        /// <summary>
        /// 빈손 손바닥 위치에서 쥐기 반경(기본 8cm) 이내에 있는 가장 가까운 현장 화살(박힘·떨어짐) 후보와
        /// 화살대 최근접점을 조회한다 (§2.4, §4.6). 사라지는 중이거나 이미 쥔 화살은 제외한다.
        /// </summary>
        public bool TryFindGrabCandidate(Vector3 handPalmWorldPosition, out FieldArrowGrabCandidate candidate)
        {
            if (_isShutdownBlocked)
            {
                candidate = default;
                return false;
            }

            float grabRadius = GetGrabRadiusMeters();
            float grabRadiusSqr = grabRadius * grabRadius;
            float defaultArrowLength = GetArrowLengthMeters();

            FieldArrowRecord bestRecord = null;
            Vector3 bestClosestPoint = Vector3.zero;
            Vector3 bestNock = Vector3.zero;
            Vector3 bestTip = Vector3.zero;
            float bestDistanceSqr = float.PositiveInfinity;
            float bestMidpointDistanceSqr = float.PositiveInfinity;

            for (int i = 0; i < _records.Count; i++)
            {
                FieldArrowRecord record = _records[i];
                if (record.State != FieldArrowState.Embedded && record.State != FieldArrowState.Dropped)
                {
                    continue;
                }

                if (record.VisualRoot == null)
                {
                    continue;
                }

                GetArrowShaftWorld(record, defaultArrowLength, out Vector3 nockPos, out Vector3 tipPos);
                Vector3 closest = ComputeClosestPointOnSegment(handPalmWorldPosition, nockPos, tipPos);
                float distSqr = (handPalmWorldPosition - closest).sqrMagnitude;

                if (distSqr > grabRadiusSqr)
                {
                    continue;
                }

                Vector3 midpoint = 0.5f * (nockPos + tipPos);
                float midDistSqr = (handPalmWorldPosition - midpoint).sqrMagnitude;

                if (IsBetterGrabCandidate(
                        bestRecord,
                        bestDistanceSqr,
                        bestMidpointDistanceSqr,
                        record,
                        distSqr,
                        midDistSqr))
                {
                    bestRecord = record;
                    bestClosestPoint = closest;
                    bestNock = nockPos;
                    bestTip = tipPos;
                    bestDistanceSqr = distSqr;
                    bestMidpointDistanceSqr = midDistSqr;
                }
            }

            if (bestRecord == null)
            {
                candidate = default;
                return false;
            }

            candidate = new FieldArrowGrabCandidate(
                arrowId: bestRecord.ArrowId,
                state: bestRecord.State,
                closestShaftPoint: bestClosestPoint,
                distanceMeters: Mathf.Sqrt(bestDistanceSqr),
                shaftNockPosition: bestNock,
                shaftTipPosition: bestTip,
                visualRoot: bestRecord.VisualRoot,
                flightController: bestRecord.FlightController);
            return true;
        }

        /// <summary>
        /// 빈손 손바닥 위치에서 쥐기 반경(기본 8cm) 이내에 있는 모든 현장 화살 후보를 거리 오름차순으로 버퍼에 채운다.
        /// 호출자 제공 리스트를 재사용해 런타임 GC 할당을 피한다.
        /// </summary>
        public int GetGrabCandidates(Vector3 handPalmWorldPosition, List<FieldArrowGrabCandidate> resultsBuffer)
        {
            if (resultsBuffer == null)
            {
                throw new ArgumentNullException(nameof(resultsBuffer));
            }

            resultsBuffer.Clear();

            if (_isShutdownBlocked)
            {
                return 0;
            }

            float grabRadius = GetGrabRadiusMeters();
            float grabRadiusSqr = grabRadius * grabRadius;
            float defaultArrowLength = GetArrowLengthMeters();

            for (int i = 0; i < _records.Count; i++)
            {
                FieldArrowRecord record = _records[i];
                if (record.State != FieldArrowState.Embedded && record.State != FieldArrowState.Dropped)
                {
                    continue;
                }

                if (record.VisualRoot == null)
                {
                    continue;
                }

                GetArrowShaftWorld(record, defaultArrowLength, out Vector3 nockPos, out Vector3 tipPos);
                Vector3 closest = ComputeClosestPointOnSegment(handPalmWorldPosition, nockPos, tipPos);
                float distSqr = (handPalmWorldPosition - closest).sqrMagnitude;

                if (distSqr > grabRadiusSqr)
                {
                    continue;
                }

                FieldArrowGrabCandidate candidate = new FieldArrowGrabCandidate(
                    arrowId: record.ArrowId,
                    state: record.State,
                    closestShaftPoint: closest,
                    distanceMeters: Mathf.Sqrt(distSqr),
                    shaftNockPosition: nockPos,
                    shaftTipPosition: tipPos,
                    visualRoot: record.VisualRoot,
                    flightController: record.FlightController);

                // 후보 수가 적으므로 비할당 삽입 정렬로 거리·ID 결정론 정렬 유지
                int insertIndex = resultsBuffer.Count;
                while (insertIndex > 0)
                {
                    FieldArrowGrabCandidate prev = resultsBuffer[insertIndex - 1];
                    if (candidate.DistanceMeters + 1e-5f < prev.DistanceMeters ||
                        (Mathf.Abs(candidate.DistanceMeters - prev.DistanceMeters) <= 1e-5f &&
                         candidate.ArrowId < prev.ArrowId))
                    {
                        insertIndex--;
                    }
                    else
                    {
                        break;
                    }
                }

                resultsBuffer.Insert(insertIndex, candidate);
            }

            return resultsBuffer.Count;
        }

        /// <summary>
        /// 지정한 ID의 현장 화살을 쥔다.
        /// 박힌 화살은 뽑기 상태(<see cref="FieldArrowState.EmbeddedGrabbed"/>)로 진입해 60발 제거에서 보호되며,
        /// 떨어진 화살은 즉시 회수·초기화되어 재사용 가능한 <see cref="FieldArrowState.Held"/> 상태가 된다.
        /// 이미 쥔 화살이나 0.3초 페이드 중인 화살은 중복 회수 방지를 위해 거부한다.
        /// </summary>
        public bool TryBeginGrab(int arrowId, Vector3 handWorldPosition, out FieldArrowGrabResult result)
        {
            if (_isShutdownBlocked || !_recordById.TryGetValue(arrowId, out FieldArrowRecord record) || record.VisualRoot == null)
            {
                result = new FieldArrowGrabResult(
                    FieldArrowGrabOutcome.Rejected,
                    arrowId,
                    FieldArrowState.Removed,
                    0f,
                    0f,
                    null,
                    null);
                return false;
            }

            // 사라지는 중, 이미 뽑는 중, 이미 회수(Held/Nocked), 비행 중 화살은 중복 회수 방지
            if (record.State != FieldArrowState.Embedded && record.State != FieldArrowState.Dropped)
            {
                result = new FieldArrowGrabResult(
                    FieldArrowGrabOutcome.Rejected,
                    arrowId,
                    record.State,
                    0f,
                    0f,
                    record.VisualRoot,
                    record.FlightController);
                return false;
            }

            if (record.State == FieldArrowState.Dropped)
            {
                CompleteRecoveryToHeld(record);
                result = new FieldArrowGrabResult(
                    FieldArrowGrabOutcome.RecoveredImmediately,
                    record.ArrowId,
                    FieldArrowState.Held,
                    0f,
                    0f,
                    record.VisualRoot,
                    record.FlightController);
                return true;
            }

            // Embedded -> EmbeddedGrabbed (원래 PlacedTime·ReleaseSequence 보존, 60발 카운트에서는 즉시 보호 제외)
            record.State = FieldArrowState.EmbeddedGrabbed;
            record.OriginalEmbeddedRootPosition = record.VisualRoot.position;
            record.OriginalEmbeddedRootRotation = record.VisualRoot.rotation;
            record.GrabStartHandPosition = handWorldPosition;

            Vector3 forward = record.EmbeddedForward.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                ? record.EmbeddedForward.normalized
                : record.VisualRoot.forward.normalized;
            record.PullDirection = -forward;
            record.RequiredPullDistanceMeters = ComputeRequiredPullDistance(record.EmbedDepthMeters);
            record.CurrentPullDistanceMeters = 0f;

            NotifyStateChanged(record);

            if (_isShutdownBlocked)
            {
                result = new FieldArrowGrabResult(
                    FieldArrowGrabOutcome.Rejected,
                    arrowId,
                    FieldArrowState.Removed,
                    0f,
                    0f,
                    null,
                    null);
                return false;
            }

            result = new FieldArrowGrabResult(
                FieldArrowGrabOutcome.StartedPullOut,
                record.ArrowId,
                FieldArrowState.EmbeddedGrabbed,
                record.RequiredPullDistanceMeters,
                GetPullCompleteAlignDurationSeconds(),
                record.VisualRoot,
                record.FlightController);
            DispatchEmbeddedGrabStarted(in result);
            return true;
        }

        /// <summary>
        /// 뽑기 중인 박힌 화살의 손 위치를 반영한다 (§4.6, H12, H23).
        /// 화살은 뽑는 방향으로만 따라 나오며, 뽑는 방향이 아닌 쪽으로 30cm 초과 이탈 시 원래 깊이로 복귀하고
        /// <see cref="FieldArrowPullStatus.CancelledRequiresFreshPress"/>를 반환한다.
        /// 필요 뽑기 거리에 도달하면 비행 상태와 기록을 초기화해 재사용 가능한 상태로 회수 완료한다.
        /// </summary>
        public bool UpdateEmbeddedPull(
            int arrowId,
            Vector3 currentHandWorldPosition,
            out FieldArrowPullUpdateResult result)
        {
            return UpdateEmbeddedPullInternal(arrowId, currentHandWorldPosition, isImmediateCompletion: true, out result);
        }

        internal bool UpdateEmbeddedPullDeferred(
            int arrowId,
            Vector3 currentHandWorldPosition,
            out FieldArrowPullUpdateResult result)
        {
            return UpdateEmbeddedPullInternal(arrowId, currentHandWorldPosition, isImmediateCompletion: false, out result);
        }

        internal bool CompleteEmbeddedPull(int arrowId, out float alignDurationSeconds)
        {
            if (_isShutdownBlocked ||
                !_recordById.TryGetValue(arrowId, out FieldArrowRecord record) ||
                record.State != FieldArrowState.EmbeddedGrabbed ||
                record.VisualRoot == null)
            {
                alignDurationSeconds = 0f;
                return false;
            }

            CompleteRecoveryToHeld(record);
            alignDurationSeconds = GetPullCompleteAlignDurationSeconds();
            return true;
        }

        private bool UpdateEmbeddedPullInternal(
            int arrowId,
            Vector3 currentHandWorldPosition,
            bool isImmediateCompletion,
            out FieldArrowPullUpdateResult result)
        {
            if (_isShutdownBlocked ||
                !_recordById.TryGetValue(arrowId, out FieldArrowRecord record) ||
                record.State != FieldArrowState.EmbeddedGrabbed ||
                record.VisualRoot == null)
            {
                result = new FieldArrowPullUpdateResult(
                    FieldArrowPullStatus.NotGrabbed,
                    arrowId,
                    0f,
                    0f,
                    0f,
                    0f,
                    0f,
                    null,
                    null);
                return false;
            }

            Vector3 handDelta = currentHandWorldPosition - record.GrabStartHandPosition;
            float axialPull = Vector3.Dot(handDelta, record.PullDirection);

            // 뽑는 방향 반직선(axialPull >= 0)으로부터 벗어난 거리를 잰다.
            // 뽑는 방향으로 빠르게 멀리 당겨도 이탈이 아니며, 옆이나 반대쪽(밀어넣기)으로 30cm 초과 이탈 시 H23 취소한다.
            float forwardRayProjection = Mathf.Max(0f, axialPull);
            Vector3 pullRayPoint = record.GrabStartHandPosition + (record.PullDirection * forwardRayProjection);
            float offAxisDeviation = Vector3.Distance(currentHandWorldPosition, pullRayPoint);
            float maxLateralDeviation = GetPullLateralCancelDistanceMeters();

            if (offAxisDeviation > maxLateralDeviation)
            {
                float requiredBeforeCancel = record.RequiredPullDistanceMeters;
                CancelEmbeddedPull(arrowId, FieldArrowPullCancelReason.LateralDeviationExceeded, out _);
                result = new FieldArrowPullUpdateResult(
                    FieldArrowPullStatus.CancelledRequiresFreshPress,
                    arrowId,
                    0f,
                    requiredBeforeCancel,
                    0f,
                    offAxisDeviation,
                    0f,
                    record.VisualRoot,
                    record.FlightController);
                return true;
            }

            float clampedPull = Mathf.Clamp(axialPull, 0f, record.RequiredPullDistanceMeters);
            record.CurrentPullDistanceMeters = clampedPull;
            Vector3 pulledRootPosition = record.OriginalEmbeddedRootPosition + (record.PullDirection * clampedPull);
            ApplyRootPose(record, pulledRootPosition, record.OriginalEmbeddedRootRotation);

            if (axialPull >= record.RequiredPullDistanceMeters)
            {
                float requiredPull = record.RequiredPullDistanceMeters;
                if (isImmediateCompletion)
                {
                    CompleteRecoveryToHeld(record);
                    if (_isShutdownBlocked)
                    {
                        result = new FieldArrowPullUpdateResult(
                            FieldArrowPullStatus.NotGrabbed,
                            arrowId,
                            0f,
                            0f,
                            0f,
                            0f,
                            0f,
                            null,
                            null);
                        return false;
                    }
                }

                result = new FieldArrowPullUpdateResult(
                    FieldArrowPullStatus.Completed,
                    record.ArrowId,
                    requiredPull,
                    requiredPull,
                    1f,
                    offAxisDeviation,
                    GetPullCompleteAlignDurationSeconds(),
                    record.VisualRoot,
                    record.FlightController);
                return true;
            }

            float normalizedProgress = record.RequiredPullDistanceMeters > 0f
                ? Mathf.Clamp01(clampedPull / record.RequiredPullDistanceMeters)
                : 1f;

            result = new FieldArrowPullUpdateResult(
                FieldArrowPullStatus.InProgress,
                record.ArrowId,
                clampedPull,
                record.RequiredPullDistanceMeters,
                normalizedProgress,
                offAxisDeviation,
                GetPullCompleteAlignDurationSeconds(),
                record.VisualRoot,
                record.FlightController);
            return true;
        }

        /// <summary>
        /// 박힌 화살 뽑기를 중단·취소해 원래 박힌 깊이와 원래 놓인 순서로 복귀시킨다 (§4.6, H13, H23).
        /// 복귀 시점에 60발을 초과하면 원래 순서 기준 가장 오래된 1발을 같은 프레임에 0.3초 페이드로 제거한다.
        /// </summary>
        public bool CancelEmbeddedPull(
            int arrowId,
            FieldArrowPullCancelReason reason,
            out FieldArrowPullCancelResult result)
        {
            if (_isShutdownBlocked ||
                !_recordById.TryGetValue(arrowId, out FieldArrowRecord record) ||
                record.State != FieldArrowState.EmbeddedGrabbed)
            {
                result = new FieldArrowPullCancelResult(false, arrowId, reason, false, false);
                return false;
            }

            ApplyRootPose(record, record.OriginalEmbeddedRootPosition, record.OriginalEmbeddedRootRotation);
            record.CurrentPullDistanceMeters = 0f;
            record.State = FieldArrowState.Embedded;
            NotifyStateChanged(record);

            if (_isShutdownBlocked)
            {
                result = new FieldArrowPullCancelResult(false, arrowId, reason, false, false);
                return false;
            }

            EnforceFieldLimit();

            if (_isShutdownBlocked)
            {
                result = new FieldArrowPullCancelResult(false, arrowId, reason, false, false);
                return false;
            }

            bool isFreshPressRequired =
                reason == FieldArrowPullCancelReason.LateralDeviationExceeded ||
                reason == FieldArrowPullCancelReason.TeleportStarted ||
                reason == FieldArrowPullCancelReason.SafetyLockStarted;

            bool isEvictedImmediately = record.State == FieldArrowState.FadingOut;

            result = new FieldArrowPullCancelResult(
                wasCancelled: true,
                arrowId: record.ArrowId,
                reason: reason,
                requiresFreshPress: isFreshPressRequired,
                wasEvictedImmediately: isEvictedImmediately);
            DispatchEmbeddedPullCancelled(in result);
            return true;
        }

        /// <summary>
        /// 현재 뽑기 중인 모든 박힌 화살을 일괄 취소한다 (전역 안전 잠금·텔레포트 시작 연동용, H23).
        /// </summary>
        public int CancelAllEmbeddedPulls(
            FieldArrowPullCancelReason reason,
            List<FieldArrowPullCancelResult> resultsBuffer = null)
        {
            resultsBuffer?.Clear();
            if (_isShutdownBlocked)
            {
                return 0;
            }

            _cancelAllScratchIds.Clear();

            for (int i = 0; i < _records.Count; i++)
            {
                if (_records[i].State == FieldArrowState.EmbeddedGrabbed)
                {
                    _cancelAllScratchIds.Add(_records[i].ArrowId);
                }
            }

            int cancelledCount = 0;
            for (int i = 0; i < _cancelAllScratchIds.Count; i++)
            {
                if (_isShutdownBlocked)
                {
                    break;
                }

                if (CancelEmbeddedPull(_cancelAllScratchIds[i], reason, out FieldArrowPullCancelResult cancelResult))
                {
                    cancelledCount++;
                    resultsBuffer?.Add(cancelResult);
                }
            }

            _cancelAllScratchIds.Clear();
            return cancelledCount;
        }

        /// <summary>
        /// 지정한 ID의 현재 상태 스냅샷을 조회한다.
        /// </summary>
        public bool TryGetArrowSnapshot(int arrowId, out FieldArrowSnapshot snapshot)
        {
            if (!_recordById.TryGetValue(arrowId, out FieldArrowRecord record))
            {
                snapshot = default;
                return false;
            }

            snapshot = new FieldArrowSnapshot(
                record.ArrowId,
                record.State,
                record.PlacedTime,
                record.ReleaseSequence,
                record.EmbedDepthMeters,
                record.FadeAlpha,
                record.VisualRoot,
                record.FlightController);
            return true;
        }

        /// <summary>
        /// <see cref="ArrowFlightController"/> 참조로 현재 추적 중인 화살 ID를 조회한다.
        /// </summary>
        public bool TryGetArrowId(ArrowFlightController controller, out int arrowId)
        {
            if (controller != null && _recordByController.TryGetValue(controller, out FieldArrowRecord record))
            {
                arrowId = record.ArrowId;
                return true;
            }

            arrowId = 0;
            return false;
        }

        /// <summary>
        /// 시각 루트 Transform 참조로 현재 추적 중인 화살 ID를 조회한다.
        /// </summary>
        public bool TryGetArrowId(Transform visualRoot, out int arrowId)
        {
            if (visualRoot != null && _recordByVisualRoot.TryGetValue(visualRoot, out FieldArrowRecord record))
            {
                arrowId = record.ArrowId;
                return true;
            }

            arrowId = 0;
            return false;
        }

        /// <summary>
        /// 박힘 상태를 직접 주입해야 하는 테스트·씬 초기 배치용 등록 API.
        /// </summary>
        public int RegisterPreEmbeddedArrow(
            ArrowFlightController controller,
            float embedDepthMeters,
            Transform visualRoot = null)
        {
            if (_isShutdownBlocked)
            {
                return 0;
            }

            Transform resolvedRoot = ResolveVisualRoot(controller, visualRoot);
            if (resolvedRoot == null)
            {
                throw new ArgumentException("시각 루트 또는 ArrowFlightController 중 하나는 반드시 필요합니다.");
            }

            DetachExistingRecords(controller, resolvedRoot);
            if (controller != null) controller.ResetToIdle();

            long releaseSeq = ++_nextReleaseSequence;
            FieldArrowRecord record = CreateRecord(controller, resolvedRoot, FieldArrowState.Embedded, releaseSeq, fadeTarget: controller?.FadeTarget);
            record.PlacedTime = GetCurrentClockSeconds();
            record.HasPlacedOrder = true;
            record.EmbedDepthMeters = Mathf.Max(0f, embedDepthMeters);
            record.EmbeddedForward = resolvedRoot.forward.normalized;
            NotifyStateChanged(record);

            EnforceFieldLimit();
            return record.ArrowId;
        }

        private void EnsureAutoClockInitialized()
        {
            if (!_isAutoClockInitialized)
            {
                _autoClockStartTime = Time.time;
                _isAutoClockInitialized = true;
            }
        }

        private float GetCurrentClockSeconds()
        {
            if (_useManualTick)
            {
                return _elapsedTimeSeconds;
            }

            EnsureAutoClockInitialized();
            return Time.time - _autoClockStartTime;
        }

        private FieldArrowRecord CreateRecord(
            ArrowFlightController controller,
            Transform visualRoot,
            FieldArrowState initialState,
            long releaseSequence,
            IArrowFadeTarget fadeTarget)
        {
            int id = ++_nextArrowId;
            FieldArrowRecord record = new FieldArrowRecord(id, controller, visualRoot, fadeTarget, initialState, releaseSequence);
            _records.Add(record);
            _recordById[id] = record;

            if (controller != null)
            {
                _recordByController[controller] = record;
            }

            if (visualRoot != null)
            {
                _recordByVisualRoot[visualRoot] = record;
            }

            fadeTarget?.SetFadeAlpha(1f);
            return record;
        }

        private void DetachExistingRecords(ArrowFlightController controller, Transform visualRoot)
        {
            if (controller != null && _recordByController.TryGetValue(controller, out FieldArrowRecord existingByController))
            {
                RemoveRecordSilently(existingByController);
            }

            if (visualRoot != null && _recordByVisualRoot.TryGetValue(visualRoot, out FieldArrowRecord existingByRoot))
            {
                RemoveRecordSilently(existingByRoot);
            }
        }

        private void RemoveRecordSilently(FieldArrowRecord record)
        {
            UnsubscribeFlightEnded(record);
            _records.Remove(record);
            _recordById.Remove(record.ArrowId);

            if (record.FlightController != null &&
                _recordByController.TryGetValue(record.FlightController, out FieldArrowRecord mappedController) &&
                mappedController == record)
            {
                _recordByController.Remove(record.FlightController);
            }

            if (record.VisualRoot != null &&
                _recordByVisualRoot.TryGetValue(record.VisualRoot, out FieldArrowRecord mappedRoot) &&
                mappedRoot == record)
            {
                _recordByVisualRoot.Remove(record.VisualRoot);
            }
        }

        private void SubscribeFlightEnded(FieldArrowRecord record)
        {
            if (record.FlightController == null || record.IsSubscribedToFlightEnded)
            {
                return;
            }

            if (_managedFlightEndedHandler == null)
            {
                _managedFlightEndedHandler = HandleManagedFlightEnded;
            }

            record.FlightController.ManagedFlightEndedHandler = _managedFlightEndedHandler;
            record.IsSubscribedToFlightEnded = true;
        }

        private void UnsubscribeFlightEnded(FieldArrowRecord record)
        {
            if (record.FlightController != null && record.IsSubscribedToFlightEnded)
            {
                if (ReferenceEquals(record.FlightController.ManagedFlightEndedHandler, _managedFlightEndedHandler))
                {
                    record.FlightController.ManagedFlightEndedHandler = null;
                }
            }

            record.IsSubscribedToFlightEnded = false;
            record.FlightEndedHandler = null;
        }

        private void HandleManagedFlightEnded(ArrowFlightController controller, ArrowFlightEndInfo endInfo)
        {
            if (_isShutdownBlocked || controller == null)
            {
                return;
            }

            if (_recordByController.TryGetValue(controller, out FieldArrowRecord record))
            {
                HandleTrackedFlightEnded(record, endInfo);
            }
        }

        private void HandleTrackedFlightEnded(FieldArrowRecord record, ArrowFlightEndInfo endInfo)
        {
            UnsubscribeFlightEnded(record);

            if (_isShutdownBlocked || !_recordById.ContainsKey(record.ArrowId))
            {
                return;
            }

            switch (endInfo.EndReason)
            {
                case ArrowFlightEndReason.Embedded:
                    record.State = FieldArrowState.Embedded;
                    record.PlacedTime = GetCurrentClockSeconds();
                    record.HasPlacedOrder = true;
                    record.EmbedDepthMeters = endInfo.HasLastImpact ? endInfo.LastImpact.EmbedDepthMeters : 0f;
                    record.EmbeddedForward = endInfo.FinalDirection.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                        ? endInfo.FinalDirection.normalized
                        : (record.VisualRoot != null ? record.VisualRoot.forward.normalized : Vector3.forward);
                    NotifyStateChanged(record);
                    if (_isShutdownBlocked) return;
                    EnforceFieldLimit();
                    break;

                case ArrowFlightEndReason.Dropped:
                    if (IsDroppedOutsideBounds(record))
                    {
                        RemoveRecordInternal(record, FieldArrowRemovalReason.OutOfBounds);
                        return;
                    }

                    record.State = FieldArrowState.Dropped;
                    record.PlacedTime = GetCurrentClockSeconds();
                    record.HasPlacedOrder = true;
                    record.EmbedDepthMeters = 0f;
                    NotifyStateChanged(record);
                    if (_isShutdownBlocked) return;
                    EnforceFieldLimit();
                    break;

                case ArrowFlightEndReason.OutOfBounds:
                    RemoveRecordInternal(record, FieldArrowRemovalReason.OutOfBounds);
                    break;

                case ArrowFlightEndReason.MaxFlightTimeExceeded:
                    RemoveRecordInternal(record, FieldArrowRemovalReason.MaxFlightTimeExceeded);
                    break;

                case ArrowFlightEndReason.Cancelled:
                default:
                    RemoveRecordInternal(record, FieldArrowRemovalReason.Cancelled);
                    break;
            }
        }

        private void CompleteRecoveryToHeld(FieldArrowRecord record)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            UnsubscribeFlightEnded(record);

            if (record.FlightController != null)
            {
                record.FlightController.SetDropPhysicsActive(false);
                record.FlightController.ResetToIdle();
            }

            record.State = FieldArrowState.Held;
            record.PlacedTime = 0f;
            record.ReleaseSequence = 0;
            record.HasPlacedOrder = false;
            record.EmbedDepthMeters = 0f;
            record.EmbeddedForward = Vector3.forward;
            record.CurrentPullDistanceMeters = 0f;
            record.RequiredPullDistanceMeters = 0f;
            record.FadeElapsedSeconds = 0f;
            record.FadeAlpha = 1f;
            record.FadeTarget?.SetFadeAlpha(1f);

            NotifyStateChanged(record);
            if (_isShutdownBlocked)
            {
                return;
            }

            DispatchArrowRecovered(record.ArrowId, record.VisualRoot, record.FlightController);
        }

        private void EnforceFieldLimit()
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            int maxFieldArrows = GetMaxFieldArrows();

            while (!_isShutdownBlocked && CountedFieldArrowCount > maxFieldArrows)
            {
                FieldArrowRecord oldest = FindOldestCountedFieldArrow();
                if (oldest == null)
                {
                    break;
                }

                StartFadeOut(oldest);
            }
        }

        private FieldArrowRecord FindOldestCountedFieldArrow()
        {
            FieldArrowRecord oldest = null;
            for (int i = 0; i < _records.Count; i++)
            {
                FieldArrowRecord candidate = _records[i];
                if (candidate.State != FieldArrowState.Embedded && candidate.State != FieldArrowState.Dropped)
                {
                    continue;
                }

                if (oldest == null || IsOlderFieldArrow(candidate, oldest))
                {
                    oldest = candidate;
                }
            }

            return oldest;
        }

        private static bool IsOlderFieldArrow(FieldArrowRecord a, FieldArrowRecord b)
        {
            if (Mathf.Abs(a.PlacedTime - b.PlacedTime) > PlacedTimeComparisonEpsilon)
            {
                return a.PlacedTime < b.PlacedTime;
            }

            if (a.ReleaseSequence != b.ReleaseSequence)
            {
                return a.ReleaseSequence < b.ReleaseSequence;
            }

            return a.ArrowId < b.ArrowId;
        }

        private static bool IsBetterGrabCandidate(
            FieldArrowRecord bestRecord,
            float bestDistanceSqr,
            float bestMidpointDistanceSqr,
            FieldArrowRecord candidate,
            float candidateDistanceSqr,
            float candidateMidpointDistanceSqr)
        {
            if (bestRecord == null)
            {
                return true;
            }

            if (candidateDistanceSqr + 1e-6f < bestDistanceSqr)
            {
                return true;
            }

            if (Mathf.Abs(candidateDistanceSqr - bestDistanceSqr) <= 1e-6f)
            {
                if (candidateMidpointDistanceSqr + 1e-6f < bestMidpointDistanceSqr)
                {
                    return true;
                }

                if (Mathf.Abs(candidateMidpointDistanceSqr - bestMidpointDistanceSqr) <= 1e-6f &&
                    candidate.ArrowId < bestRecord.ArrowId)
                {
                    return true;
                }
            }

            return false;
        }

        private void StartFadeOut(FieldArrowRecord record)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            UnsubscribeFlightEnded(record);
            record.State = FieldArrowState.FadingOut;
            record.FadeElapsedSeconds = 0f;
            record.FadeAlpha = 1f;
            record.FadeTarget?.SetFadeAlpha(1f);

            NotifyStateChanged(record);

            if (_isShutdownBlocked)
            {
                return;
            }

            FieldArrowFadeUpdate fadeInfo = new FieldArrowFadeUpdate(
                record.ArrowId,
                record.VisualRoot,
                record.FlightController,
                1f,
                0f,
                GetFadeOutDurationSeconds());
            DispatchFadeStarted(in fadeInfo);

            if (_isShutdownBlocked)
            {
                return;
            }

            DispatchFadeUpdated(in fadeInfo);
        }

        private void RemoveRecordInternal(FieldArrowRecord record, FieldArrowRemovalReason reason)
        {
            if (_isShutdownBlocked || !_recordById.ContainsKey(record.ArrowId))
            {
                return;
            }

            bool isCounted = record.State == FieldArrowState.Embedded || record.State == FieldArrowState.Dropped;
            UnsubscribeFlightEnded(record);

            record.State = FieldArrowState.Removed;
            _records.Remove(record);
            _recordById.Remove(record.ArrowId);

            if (record.FlightController != null &&
                _recordByController.TryGetValue(record.FlightController, out FieldArrowRecord mappedController) &&
                mappedController == record)
            {
                _recordByController.Remove(record.FlightController);
            }

            if (record.VisualRoot != null &&
                _recordByVisualRoot.TryGetValue(record.VisualRoot, out FieldArrowRecord mappedRoot) &&
                mappedRoot == record)
            {
                _recordByVisualRoot.Remove(record.VisualRoot);
            }

            NotifyStateChanged(record);

            if (_isShutdownBlocked)
            {
                return;
            }

            FieldArrowRemovalInfo removalInfo = new FieldArrowRemovalInfo(
                record.ArrowId,
                reason,
                record.VisualRoot,
                record.FlightController,
                isCounted);
            DispatchArrowRemoved(in removalInfo);

            if (_isShutdownBlocked)
            {
                return;
            }

            if (GetAutoDestroyOnRemoval() &&
                reason != FieldArrowRemovalReason.ReturnedToQuiver &&
                record.VisualRoot != null && !_recordByVisualRoot.ContainsKey(record.VisualRoot))
            {
                Destroy(record.VisualRoot.gameObject);
            }
            else if (record.FlightController != null &&
                     !_recordByController.ContainsKey(record.FlightController))
            {
                record.FlightController.SetDropPhysicsActive(false);
                // Keep terminal flight information observable for all event subscribers.
                // Launch or explicit pool checkout initializes the next shot.
                var state = record.FlightController.State;
                if (state != ArrowFlightState.EndedOutOfBounds && state != ArrowFlightState.EndedTimeout)
                    record.FlightController.ResetToIdle();
            }
        }

        private Vector3 DroppedTip(FieldArrowRecord record)
        {
            GetArrowShaftWorld(record, GetArrowLengthMeters(), out _, out var tip);
            return tip;
        }

        private bool IsDroppedOutsideBounds(FieldArrowRecord record)
        {
            if (!GetUseRangeBoundsForDroppedArrows())
            {
                return false;
            }

            if (record.VisualRoot == null)
            {
                return true;
            }

            return !ArrowBallisticsIntegrator.IsWithinBounds(DroppedTip(record), GetRangeBoundsMin(), GetRangeBoundsMax());
        }

        private void NotifyStateChanged(FieldArrowRecord record)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            Delegate[] list = EventDispatchCache.Resolve(OnArrowStateChanged, ref _cachedStateChangedKey, ref _cachedStateChangedList);
            if (list == null)
            {
                return;
            }

            Delegate snapshotAtStart = _cachedStateChangedKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (_isShutdownBlocked)
                {
                    return;
                }

                Action<int, FieldArrowState> current = OnArrowStateChanged;
                if (current == null)
                {
                    return;
                }

                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) &&
                    !EventDispatchCache.HasHandler(current, target, ref _cachedStateChangedKey, ref _cachedStateChangedList))
                {
                    continue;
                }

                ((Action<int, FieldArrowState>)target).Invoke(record.ArrowId, record.State);
            }
        }

        private void DispatchEmbeddedGrabStarted(in FieldArrowGrabResult grabResult)
        {
            Delegate[] list = EventDispatchCache.Resolve(OnEmbeddedGrabStarted, ref _cachedGrabStartedKey, ref _cachedGrabStartedList);
            if (list == null)
            {
                return;
            }

            Delegate snapshotAtStart = _cachedGrabStartedKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (_isShutdownBlocked) return;
                Action<FieldArrowGrabResult> current = OnEmbeddedGrabStarted;
                if (current == null) return;
                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) &&
                    !EventDispatchCache.HasHandler(current, target, ref _cachedGrabStartedKey, ref _cachedGrabStartedList))
                {
                    continue;
                }

                ((Action<FieldArrowGrabResult>)target).Invoke(grabResult);
            }
        }

        private void DispatchArrowRecovered(int arrowId, Transform visualRoot, ArrowFlightController controller)
        {
            Delegate[] list = EventDispatchCache.Resolve(OnArrowRecovered, ref _cachedRecoveredKey, ref _cachedRecoveredList);
            if (list == null)
            {
                return;
            }

            Delegate snapshotAtStart = _cachedRecoveredKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (_isShutdownBlocked) return;
                Action<int, Transform, ArrowFlightController> current = OnArrowRecovered;
                if (current == null) return;
                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) &&
                    !EventDispatchCache.HasHandler(current, target, ref _cachedRecoveredKey, ref _cachedRecoveredList))
                {
                    continue;
                }

                ((Action<int, Transform, ArrowFlightController>)target).Invoke(arrowId, visualRoot, controller);
            }
        }

        private void DispatchEmbeddedPullCancelled(in FieldArrowPullCancelResult cancelResult)
        {
            Delegate[] list = EventDispatchCache.Resolve(OnEmbeddedPullCancelled, ref _cachedPullCancelledKey, ref _cachedPullCancelledList);
            if (list == null)
            {
                return;
            }

            Delegate snapshotAtStart = _cachedPullCancelledKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (_isShutdownBlocked) return;
                Action<FieldArrowPullCancelResult> current = OnEmbeddedPullCancelled;
                if (current == null) return;
                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) &&
                    !EventDispatchCache.HasHandler(current, target, ref _cachedPullCancelledKey, ref _cachedPullCancelledList))
                {
                    continue;
                }

                ((Action<FieldArrowPullCancelResult>)target).Invoke(cancelResult);
            }
        }

        private void DispatchFadeStarted(in FieldArrowFadeUpdate fadeInfo)
        {
            Delegate[] list = EventDispatchCache.Resolve(OnArrowFadeStarted, ref _cachedFadeStartedKey, ref _cachedFadeStartedList);
            if (list == null)
            {
                return;
            }

            Delegate snapshotAtStart = _cachedFadeStartedKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (_isShutdownBlocked) return;
                Action<FieldArrowFadeUpdate> current = OnArrowFadeStarted;
                if (current == null) return;
                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) &&
                    !EventDispatchCache.HasHandler(current, target, ref _cachedFadeStartedKey, ref _cachedFadeStartedList))
                {
                    continue;
                }

                ((Action<FieldArrowFadeUpdate>)target).Invoke(fadeInfo);
            }
        }

        private void DispatchFadeUpdated(in FieldArrowFadeUpdate fadeInfo)
        {
            Delegate[] list = EventDispatchCache.Resolve(OnArrowFadeUpdated, ref _cachedFadeUpdatedKey, ref _cachedFadeUpdatedList);
            if (list == null)
            {
                return;
            }

            Delegate snapshotAtStart = _cachedFadeUpdatedKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (_isShutdownBlocked) return;
                Action<FieldArrowFadeUpdate> current = OnArrowFadeUpdated;
                if (current == null) return;
                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) &&
                    !EventDispatchCache.HasHandler(current, target, ref _cachedFadeUpdatedKey, ref _cachedFadeUpdatedList))
                {
                    continue;
                }

                ((Action<FieldArrowFadeUpdate>)target).Invoke(fadeInfo);
            }
        }

        private void DispatchArrowRemoved(in FieldArrowRemovalInfo removalInfo)
        {
            Delegate[] list = EventDispatchCache.Resolve(OnArrowRemoved, ref _cachedRemovedKey, ref _cachedRemovedList);
            if (list == null)
            {
                return;
            }

            Delegate snapshotAtStart = _cachedRemovedKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (_isShutdownBlocked) return;
                Action<FieldArrowRemovalInfo> current = OnArrowRemoved;
                if (current == null) return;
                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) &&
                    !EventDispatchCache.HasHandler(current, target, ref _cachedRemovedKey, ref _cachedRemovedList))
                {
                    continue;
                }

                ((Action<FieldArrowRemovalInfo>)target).Invoke(removalInfo);
            }
        }

        private static Transform ResolveVisualRoot(ArrowFlightController controller, Transform visualRoot)
        {
            if (visualRoot != null)
            {
                return visualRoot;
            }

            return controller != null ? controller.VisualRoot : null;
        }

        private static void ApplyRootPose(FieldArrowRecord record, Vector3 position, Quaternion rotation)
        {
            if (record.FlightController != null)
            {
                record.FlightController.ApplyExternalRootPose(position, rotation);
            }
            else if (record.VisualRoot != null)
            {
                record.VisualRoot.SetPositionAndRotation(position, rotation);
            }
        }

        private static void GetArrowShaftWorld(
            FieldArrowRecord record,
            float defaultArrowLengthMeters,
            out Vector3 nockWorldPosition,
            out Vector3 tipWorldPosition)
        {
            if (record.FlightController != null)
            {
                record.FlightController.GetShaftSegmentWorld(defaultArrowLengthMeters, out nockWorldPosition, out tipWorldPosition);
                return;
            }

            Transform root = record.VisualRoot;
            nockWorldPosition = root.position;
            tipWorldPosition = nockWorldPosition + (root.forward * defaultArrowLengthMeters);
        }

        private static Vector3 ComputeClosestPointOnSegment(Vector3 point, Vector3 segmentStart, Vector3 segmentEnd)
        {
            Vector3 segment = segmentEnd - segmentStart;
            float sqrLength = segment.sqrMagnitude;
            if (sqrLength < ArrowBallisticsConstants.MinValidVectorSqrMagnitude)
            {
                return segmentStart;
            }

            float t = Mathf.Clamp01(Vector3.Dot(point - segmentStart, segment) / sqrLength);
            return segmentStart + (segment * t);
        }

        private float GetArrowLengthMeters() =>
            _recoveryConfig != null ? _recoveryConfig.ArrowLengthMeters : ArrowRecoveryConfig.DefaultArrowLengthMeters;

        private float GetGrabRadiusMeters() =>
            _recoveryConfig != null ? _recoveryConfig.GrabRadiusMeters : ArrowRecoveryConfig.DefaultGrabRadiusMeters;

        private float ComputeRequiredPullDistance(float embedDepthMeters)
        {
            if (_recoveryConfig != null)
            {
                return _recoveryConfig.ComputeRequiredPullDistance(embedDepthMeters);
            }

            float clamped = Mathf.Min(Mathf.Max(0f, embedDepthMeters), ArrowRecoveryConfig.DefaultMaxPullDistanceMeters);
            return Mathf.Max(ArrowRecoveryConfig.DefaultMinPullDistanceMeters, clamped);
        }

        private float GetPullLateralCancelDistanceMeters() =>
            _recoveryConfig != null
                ? _recoveryConfig.PullLateralCancelDistanceMeters
                : ArrowRecoveryConfig.DefaultPullLateralCancelDistanceMeters;

        private float GetPullCompleteAlignDurationSeconds() =>
            _recoveryConfig != null
                ? _recoveryConfig.PullCompleteAlignDurationSeconds
                : ArrowRecoveryConfig.DefaultPullCompleteAlignDurationSeconds;

        private int GetMaxFieldArrows() =>
            _recoveryConfig != null ? _recoveryConfig.MaxFieldArrows : ArrowRecoveryConfig.DefaultMaxFieldArrows;

        private float GetFadeOutDurationSeconds() =>
            _recoveryConfig != null ? _recoveryConfig.FadeOutDurationSeconds : ArrowRecoveryConfig.DefaultFadeOutDurationSeconds;

        private bool GetAutoDestroyOnRemoval() =>
            !_isPooled && _recoveryConfig != null && _recoveryConfig.AutoDestroyOnRemoval;

        private bool GetUseRangeBoundsForDroppedArrows() =>
            _recoveryConfig == null || _recoveryConfig.UseRangeBoundsForDroppedArrows;

        private Vector3 GetRangeBoundsMin() =>
            _recoveryConfig != null ? _recoveryConfig.RangeBoundsMin : ArrowBallisticsConstants.DefaultRangeBoundsMin;

        private Vector3 GetRangeBoundsMax() =>
            _recoveryConfig != null ? _recoveryConfig.RangeBoundsMax : ArrowBallisticsConstants.DefaultRangeBoundsMax;

    }
}

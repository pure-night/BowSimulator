using System;
using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Projectiles
{
    /// <summary>
    /// <see cref="BowSimulator.Weapons"/> 출력과 실제 화살 시각(<see cref="ArrowVisual"/>),
    /// 결정론적 비행·충돌(<see cref="ArrowFlightController"/>), 현장 회수·60발 제한(<see cref="FieldArrowManager"/>),
    /// 착탄 파편(<see cref="ImpactEffectVisual"/>), 점수 기록(<see cref="ScoreSession"/>),
    /// 조준 보조(§4.3)를 통합 연결하는 런타임 코디네이터.
    /// 매 프레임 StepFrame 직전에 양손별 <see cref="Prepare"/>를, 직후에 <see cref="Apply"/>를 호출한다.
    /// </summary>
    public sealed class RangeArrows : IDisposable
    {
        private const float DefaultHandAlignSeconds = 0.10f;
        private const float TargetFrontFaceNormalDotThreshold = 0.90f;

        private readonly RangeVisual _range;
        private readonly UnityPhysicsSegmentCaster _caster;
        private readonly ImpactEffectVisual _impactEffect;
        private readonly bool _ownsImpactEffectInstance;

        private readonly ArrowFlightConfig _flightConfig;
        private readonly bool _ownsFlightConfig;
        private readonly ArrowRecoveryConfig _recoveryConfig;
        private readonly bool _ownsRecoveryConfig;
        private readonly ScoreSession _scoreSession;
        private readonly RangePreferences _settings;
        private readonly bool _useManualStep;

        private readonly GameObject _hostObject;
        private readonly PoolManager _pool;
        private readonly FieldArrowManager _fieldManager;
        private readonly RangeSurfaceBinder _surfaceBinder;
        private readonly ArrowAimAssistVisual _aimAssistVisual;

        private readonly Dictionary<int, RangeArrowInstance> _activeById = new Dictionary<int, RangeArrowInstance>(72);
        private readonly List<FieldArrowGrabCandidate> _grabCandidateBuffer = new List<FieldArrowGrabCandidate>(8);
        private readonly List<int> _stepScratch = new List<int>(16);

        private readonly int[] _heldArrowId = new int[2];
        private readonly int[] _pullingArrowId = new int[2];
        private readonly bool[] _lastInputInQuiverEntrance = new bool[2];
        private readonly bool[] _isHandLockedPrevFrame = new bool[2];
        private readonly Vector3[] _lastInputHandPosition = new Vector3[2];

        private int _nockedArrowId;
        private bool _isShutdownBlocked;
        private bool _isDisposed;
        private Delegate _cachedArrowLaunchedKey;
        private Delegate[] _cachedArrowLaunchedList;
        private Delegate _cachedArrowImpactedKey;
        private Delegate[] _cachedArrowImpactedList;

        /// <summary>실제 화살이 발사될 때 발생한다 (테스트·외부 피드백 관측용).</summary>
        public event Action<int, ArrowLaunchParams> OnArrowLaunched;

        /// <summary>비행 중인 화살이 표면에 충돌할 때 발생한다.</summary>
        public event Action<int, ArrowImpactInfo> OnArrowImpacted;

        public FieldArrowManager FieldManager => _fieldManager;
        public ArrowFlightConfig FlightConfig => _flightConfig;
        public ArrowRecoveryConfig RecoveryConfig => _recoveryConfig;
        public bool IsShutdownBlocked => _isShutdownBlocked;
        private bool IsStopped => _isDisposed || _isShutdownBlocked;
        public int NockedArrowId => _nockedArrowId;
        public int ActiveArrowCount => _activeById.Count;
        public int PooledAvailableCount => _pool.AvailableCount;
        public int PoolCapacity => _pool.TotalCount;
        public int BoundSurfaceCount => _surfaceBinder.BoundColliderCount;

        public bool IsReticleVisible => _aimAssistVisual.IsReticleVisible;
        public bool HasReticleHit => _aimAssistVisual.HasReticleHit;
        public Vector3 ReticleHitPoint => _aimAssistVisual.ReticleHitPoint;
        public bool IsTrajectoryVisible => _aimAssistVisual.IsTrajectoryVisible;
        public int TrajectoryPointCount => _aimAssistVisual.TrajectoryPointCount;
        public ArrowPredictionResult LastPrediction => _aimAssistVisual.LastPrediction;
        public bool IsImpactMarkerVisible => _aimAssistVisual.IsImpactMarkerVisible;
        public Vector3 ImpactMarkerPoint => _aimAssistVisual.ImpactMarkerPoint;

        public RangeArrows(
            RangeVisual range,
            ArrowVisual arrowPrefab,
            ImpactEffectVisual impactPrefab,
            ArrowFlightConfig flight,
            ArrowRecoveryConfig recovery,
            Material lineMaterial,
            ScoreSession score,
            RangePreferences settings,
            UnityPhysicsSegmentCaster caster,
            bool useManualStep = false,
            Transform rootParent = null,
            int initialArrowCount = Core.RangeGameConfig.DefaultInitialArrowCount,
            RangeArrowTemplate template = null)
            : this(range, arrowPrefab, impactPrefab, flight, recovery, lineMaterial, score,
                settings, caster, null, null, useManualStep, rootParent, initialArrowCount, template)
        {
        }

        internal RangeArrows(
            RangeVisual range,
            ArrowVisual arrowPrefab,
            ImpactEffectVisual impactPrefab,
            ArrowFlightConfig flight,
            ArrowRecoveryConfig recovery,
            Material lineMaterial,
            ScoreSession score,
            RangePreferences settings,
            UnityPhysicsSegmentCaster caster,
            RangeSurfaceBinder binder,
            Transform viewer,
            bool useManualStep = false,
            Transform rootParent = null,
            int initialArrowCount = Core.RangeGameConfig.DefaultInitialArrowCount,
            RangeArrowTemplate template = null)
        {
            _range = range;
            _caster = caster ?? throw new ArgumentNullException(nameof(caster));
            if (initialArrowCount < 0) throw new ArgumentOutOfRangeException(nameof(initialArrowCount));
            if (template) template.Validate();
            else if (!arrowPrefab) throw new ArgumentNullException(nameof(arrowPrefab));
            _scoreSession = score;
            _settings = settings;
            _useManualStep = useManualStep;

            if (flight != null)
            {
                _flightConfig = flight;
            }
            else
            {
                _flightConfig = ArrowFlightConfig.CreateDefault();
                _ownsFlightConfig = true;
            }

            if (recovery != null)
            {
                _recoveryConfig = recovery;
            }
            else
            {
                _recoveryConfig = ArrowRecoveryConfig.CreateDefault();
                _ownsRecoveryConfig = true;
            }

            try
            {
                _hostObject = new GameObject("RangeArrowsHost");
                if (rootParent != null)
                {
                    _hostObject.transform.SetParent(rootParent, false);
                }

                _pool = new PoolManager(_hostObject.transform, template, arrowPrefab, caster,
                    _flightConfig, useManualStep, HandleArrowImpact, viewer, lineMaterial);
                _pool.Prewarm(initialArrowCount);

                _fieldManager = _hostObject.AddComponent<FieldArrowManager>();
                _fieldManager.Configure(_recoveryConfig, useManualTick: useManualStep, isPooled: true);
                _fieldManager.OnArrowFadeUpdated += HandleArrowFadeUpdated;
                _fieldManager.OnArrowRemoved += HandleArrowRemoved;
                _fieldManager.PrimeEventCaches();

                if (impactPrefab != null)
                {
                    if (impactPrefab.gameObject.scene.IsValid())
                    {
                        _impactEffect = impactPrefab;
                        _ownsImpactEffectInstance = false;
                    }
                    else
                    {
                        _impactEffect = UnityEngine.Object.Instantiate(impactPrefab, _hostObject.transform);
                        _impactEffect.name = "ImpactEffectVisual";
                        _ownsImpactEffectInstance = true;
                    }
                }

                _surfaceBinder = binder ?? RangeSurfaceBinder.Create(range, caster.Registry);
                _aimAssistVisual = new ArrowAimAssistVisual(_hostObject.transform, lineMaterial, caster);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>
        /// <see cref="WeaponControllerBehaviour.StepFrame"/> 호출 직전에 양손별로 호출한다.
        /// 뽑기 진행·이탈·취소 신호를 <paramref name="input"/>에 반영하고,
        /// 빈손 쥐기 후보(<see cref="GrabCandidateKind.EmbeddedArrow"/>·<see cref="GrabCandidateKind.DroppedArrow"/>)를
        /// <paramref name="candidates"/>에 추가한다.
        /// </summary>
        public void Prepare(
            HandSide side,
            ref HandFrameInput input,
            List<GrabCandidate> candidates,
            bool cancelPull = false)
        {
            if (IsStopped)
            {
                return;
            }

            int idx = (int)side;
            input.IsEmbeddedArrowPullCompleted = false;
            input.EmbeddedArrowLateralDeviationMeters = 0f;
            _lastInputInQuiverEntrance[idx] = input.IsInWornQuiverEntrance;
            _lastInputHandPosition[idx] = input.Position;

            int pullingId = _pullingArrowId[idx];
            if (pullingId > 0)
            {
                bool isCanceledByState =
                    cancelPull ||
                    !input.IsConnected ||
                    !input.HasValidRotation ||
                    !input.HasValidButtons;

                if (isCanceledByState)
                {
                    _fieldManager.CancelEmbeddedPull(pullingId, FieldArrowPullCancelReason.SafetyLockStarted, out _);
                    _pullingArrowId[idx] = 0;

                    // 외부 cancelPull 요청 시에도 WeaponExecutionSession이 H23 새 누름 대기로 확실히 전환되도록 초과값 기록
                    if (cancelPull)
                    {
                        input.EmbeddedArrowLateralDeviationMeters =
                            _recoveryConfig.PullLateralCancelDistanceMeters + 0.05f;
                    }

                    return;
                }

                if (_fieldManager.UpdateEmbeddedPullDeferred(pullingId, input.Position, out FieldArrowPullUpdateResult pullResult))
                {
                    switch (pullResult.Status)
                    {
                        case FieldArrowPullStatus.InProgress:
                            input.EmbeddedArrowLateralDeviationMeters = pullResult.OffAxisDeviationMeters;
                            break;

                        case FieldArrowPullStatus.Completed:
                            input.IsEmbeddedArrowPullCompleted = true;
                            input.EmbeddedArrowLateralDeviationMeters = 0f;
                            break;

                        case FieldArrowPullStatus.CancelledRequiresFreshPress:
                            input.EmbeddedArrowLateralDeviationMeters = Mathf.Max(
                                pullResult.OffAxisDeviationMeters,
                                _recoveryConfig.PullLateralCancelDistanceMeters + 0.05f);
                            _pullingArrowId[idx] = 0;
                            break;

                        case FieldArrowPullStatus.NotGrabbed:
                        default:
                            _pullingArrowId[idx] = 0;
                            break;
                    }
                }
                else
                {
                    _pullingArrowId[idx] = 0;
                }

                return;
            }

            // 빈손 후보 조회 (이미 이 손이 화살을 들고 있거나 후보 목록이 없으면 생략)
            if (candidates == null || _heldArrowId[idx] > 0)
            {
                return;
            }

            if (!input.IsConnected || (!input.HasValidPosition && !input.HasEstimatedPosition))
            {
                return;
            }

            int count = _fieldManager.GetGrabCandidates(input.Position, _grabCandidateBuffer);
            for (int i = 0; i < count; i++)
            {
                FieldArrowGrabCandidate cand = _grabCandidateBuffer[i];
                GrabCandidateKind kind = cand.State == FieldArrowState.Embedded
                    ? GrabCandidateKind.EmbeddedArrow
                    : GrabCandidateKind.DroppedArrow;

                // 화살대 최근접점을 CenterPosition으로 넘겨 8cm 반경 및 양손 1mm 타이브레이커와 정확히 정합시킨다.
                candidates.Add(new GrabCandidate(kind, cand.ArrowId, cand.ClosestShaftPoint, isWithinRange: true));
            }
        }

        /// <summary>
        /// <see cref="WeaponControllerBehaviour.StepFrame"/> 호출 직후 호출한다.
        /// 발사·뽑기 시작/취소·화살 꺼내기·양손 2발 동시 보유·걸기/되찾기·낙하·화살통 반환·
        /// 위치/정렬 갱신·조준 보조(§4.3)를 같은 프레임에 일괄 반영한다.
        /// </summary>
        public void Apply(in WeaponFrameOutput frame)
        {
            if (IsStopped)
            {
                return;
            }

            if (!_useManualStep)
                foreach (var pair in _activeById) pair.Value.FadeTrail(Time.deltaTime);

            float poseDt = _useManualStep ? 0.0125f : Time.deltaTime;

            // 1) 같은 프레임 실제 발사 (§1.4 #5, §3.7)
            if (frame.Shot.HasShot)
            {
                HandleShotFired(in frame);
                if (IsStopped) return;
            }

            // 2) 뽑기 상태 완료·종료·취소 동기화 (H12 완료 / H13 놓기 / H23 안전잠금·텔레포트)
            SyncPullResolution(HandSide.Left, in frame.LeftHand, in frame);
            if (IsStopped) return;
            SyncPullResolution(HandSide.Right, in frame.RightHand, in frame);
            if (IsStopped) return;

            // 3) 시위 걸림 해제 (H18 되찾기 또는 조준 취소·막힘·활 놓기 낙하)
            SyncNockedReleaseOrRetrieve(in frame);
            if (IsStopped) return;

            // 4) 손 보유 화살 해제 (H9 화살통 반환 또는 H10/잠금해제 낙하)
            SyncHeldArrowRelease(HandSide.Left, in frame.LeftHand, in frame.Events);
            if (IsStopped) return;
            SyncHeldArrowRelease(HandSide.Right, in frame.RightHand, in frame.Events);
            if (IsStopped) return;

            // 5) 새 쥐기 적용 (화살통 꺼내기, 떨어진 화살 즉시 회수, 박힌 화살 뽑기 시작)
            ProcessGrabEvent(HandSide.Left, frame.Events.LeftGrabbedKind, frame.Events.LeftGrabbedTargetId, in frame.LeftHand, frame.Events.IsLeftRemoteGrab, in frame);
            if (IsStopped) return;
            ProcessGrabEvent(HandSide.Right, frame.Events.RightGrabbedKind, frame.Events.RightGrabbedTargetId, in frame.RightHand, frame.Events.IsRightRemoteGrab, in frame);
            if (IsStopped) return;

            // 6) 화살 걸기(H11) 또는 걸쇠 무기 장전(F2) 동기화
            SyncNockArrow(in frame);
            if (IsStopped) return;

            // 7) 보유·걸림 화살 시각 위치·회전·벽 막힘 표시 갱신 (가상 손/가상 활 자세 기준)
            UpdateHeldArrowPose(HandSide.Left, in frame.LeftHand, poseDt);
            UpdateHeldArrowPose(HandSide.Right, in frame.RightHand, poseDt);
            UpdateNockedArrowPose(in frame.Weapon, poseDt);
            if (IsStopped) return;

            // 8) 조준 보조 갱신 (§4.3, B3, B4)
            ArrowAimAssistOptions assistOptions = ReadAssistOptions();
            float assistArrowMassKg = ResolveAssistArrowMassKg(in frame.Weapon);
            _aimAssistVisual.UpdateAssist(
                in frame.Weapon,
                assistOptions,
                _flightConfig,
                assistArrowMassKg,
                ignoredColliders: null, showGuide: _settings?.ShowShortGuide ?? true);

            _isHandLockedPrevFrame[0] = frame.LeftHand.IsLocked;
            _isHandLockedPrevFrame[1] = frame.RightHand.IsLocked;
        }

        /// <summary>
        /// 수동 스텝 모드(PlayMode 테스트)에서 비행 중인 모든 화살과 60발·페이드 매니저를
        /// 지정한 <paramref name="deltaTime"/>만큼 동시에 진행한다.
        /// </summary>
        public void StepSimulation(float deltaTime)
        {
            if (IsStopped || deltaTime < 0f)
            {
                return;
            }

            _stepScratch.Clear();
            foreach (KeyValuePair<int, RangeArrowInstance> kvp in _activeById)
            {
                RangeArrowInstance inst = kvp.Value;
                if (_useManualStep) inst.FadeTrail(deltaTime);
                if (inst != null && inst.FlightController != null && inst.FlightController.IsFlying)
                {
                    _stepScratch.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _stepScratch.Count; i++)
            {
                if (IsStopped)
                {
                    break;
                }

                // 제거 콜백에서 재대여된 같은 객체를 이전 ID의 남은 시간으로 진행하지 않는다.
                if (_activeById.TryGetValue(_stepScratch[i], out var current))
                    current.FlightController.StepFlight(deltaTime);
            }

            _stepScratch.Clear();
            if (IsStopped)
            {
                return;
            }

            _fieldManager.Tick(deltaTime);
        }

        /// <summary>
        /// 테스트용 실제 발사 경로: <see cref="ArrowShotResult"/>를 실제 풀 화살·비행·착탄·득점·60발 파이프라인으로 발사한다.
        /// </summary>
        public int FireArrowForTest(in ArrowShotResult shot, bool? overrideHasAssist = null)
        {
            ArrowLaunchParams launchParams = new ArrowLaunchParams(
                shot.TipPosition,
                shot.Direction,
                shot.InitialSpeedMetersPerSecond,
                shot.ArrowMassKg > 0f ? shot.ArrowMassKg : ArrowBallisticsConstants.DefaultArrowMassKg);
            return FireArrowForTest(launchParams, overrideHasAssist);
        }

        /// <summary>
        /// 테스트용 실제 발사 경로: <see cref="ArrowLaunchParams"/>를 실제 풀 화살·비행·착탄·득점·60발 파이프라인으로 발사한다.
        /// </summary>
        public int FireArrowForTest(ArrowLaunchParams launchParams, bool? overrideHasAssist = null)
        {
            if (IsStopped)
            {
                return 0;
            }

            RangeArrowInstance instance = _pool.Rent();
            bool hasAssist = overrideHasAssist ?? (_settings != null && _settings.HasAssist);
            return LaunchInstanceInternal(instance, launchParams, hasAssist, existingTrackedId: 0);
        }

        /// <summary>
        /// 테스트용 떨어진 현장 화살 배치 헬퍼 (오늬 루트 위치·회전).
        /// </summary>
        public int SpawnDroppedArrowForTest(
            Vector3 rootPosition,
            Quaternion rootRotation,
            Vector3 initialVelocity = default,
            bool enableDropPhysics = false)
        {
            if (IsStopped)
            {
                return 0;
            }

            RangeArrowInstance instance = _pool.Rent();
            instance.FlightController.ApplyExternalRootPose(rootPosition, rootRotation);
            int id = _fieldManager.RegisterDroppedArrow(
                instance.FlightController,
                instance.VisualRoot,
                initialVelocity,
                enableDropPhysics);

            if (IsStopped || id <= 0)
            {
                return 0;
            }

            if (_fieldManager.TryGetArrowSnapshot(id, out _))
            {
                BindActiveId(instance, id);
            }
            else
            {
                // 구역 밖 낙하 등으로 즉시 제거된 경우 풀로 반환
                _pool.Return(instance);
            }

            return id;
        }

        /// <summary>
        /// 테스트용 박힌 현장 화살 배치 헬퍼 (오늬 루트 위치·회전·박힘 깊이).
        /// </summary>
        public int SpawnEmbeddedArrowForTest(
            Vector3 rootPosition,
            Quaternion rootRotation,
            float embedDepthMeters = 0.12f)
        {
            if (IsStopped)
            {
                return 0;
            }

            RangeArrowInstance instance = _pool.Rent();
            instance.FlightController.ApplyExternalRootPose(rootPosition, rootRotation);
            int id = _fieldManager.RegisterPreEmbeddedArrow(
                instance.FlightController,
                embedDepthMeters,
                instance.VisualRoot);

            if (IsStopped || id <= 0)
            {
                return 0;
            }

            BindActiveId(instance, id);
            return id;
        }

        internal bool TryGetDropped(int id, out Transform root)
        {
            root = null;
            if (IsStopped || !_fieldManager.TryGetArrowSnapshot(id, out var arrow) || arrow.State != FieldArrowState.Dropped)
                return false;
            root = arrow.VisualRoot;
            return root != null;
        }

        internal void ScanDropped(Core.RemoteGrab scan)
        {
            if (IsStopped) return;
            foreach (var pair in _activeById)
            {
                if (!TryGetDropped(pair.Key, out var root)) continue;
                pair.Value.FlightController.GetShaftSegmentWorld(ArrowVisual.LengthMeters, out var a, out var b);
                scan.Consider(GrabCandidateKind.DroppedArrow, pair.Key, root, a, b, 0.006f);
            }
        }

        public int GetHeldArrowId(HandSide side) => _heldArrowId[(int)side];

        public int GetPullingArrowId(HandSide side) => _pullingArrowId[(int)side];

        public bool TryGetArrowInstance(
            int arrowId,
            out Transform visualRoot,
            out ArrowFlightController flightController,
            out ArrowVisual visual)
        {
            if (!IsStopped && _activeById.TryGetValue(arrowId, out RangeArrowInstance inst))
            {
                visualRoot = inst.VisualRoot;
                flightController = inst.FlightController;
                visual = inst.Visual;
                return true;
            }

            visualRoot = null;
            flightController = null;
            visual = null;
            return false;
        }

        /// <summary>
        /// T0 종료 차단(CancelAllSources 전): 비행·현장·물리·발사·풀 대여·표면 등록·통지를 즉시 차단하고 실물 루트를 비활성화한다.
        /// 실물 파괴와 설정 에셋 파괴는 <see cref="Dispose"/>의 단일 소유를 유지한다.
        /// </summary>
        internal void StopForShutdown()
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            _isShutdownBlocked = true;

            OnArrowLaunched = null;
            OnArrowImpacted = null;
            EventDispatchCache.Clear(ref _cachedArrowLaunchedKey, ref _cachedArrowLaunchedList);
            EventDispatchCache.Clear(ref _cachedArrowImpactedKey, ref _cachedArrowImpactedList);
            _nockedArrowId = 0;
            Array.Clear(_heldArrowId, 0, _heldArrowId.Length);
            Array.Clear(_pullingArrowId, 0, _pullingArrowId.Length);
            Array.Clear(_isHandLockedPrevFrame, 0, _isHandLockedPrevFrame.Length);
            Array.Clear(_lastInputInQuiverEntrance, 0, _lastInputInQuiverEntrance.Length);
            Array.Clear(_lastInputHandPosition, 0, _lastInputHandPosition.Length);
            _grabCandidateBuffer.Clear();
            _stepScratch.Clear();

            if (_fieldManager != null)
            {
                _fieldManager.OnArrowFadeUpdated -= HandleArrowFadeUpdated;
                _fieldManager.OnArrowRemoved -= HandleArrowRemoved;
                _fieldManager.StopForShutdown();
            }

            foreach (KeyValuePair<int, RangeArrowInstance> pair in _activeById)
            {
                pair.Value?.StopForShutdown();
            }

            _activeById.Clear();
            _pool?.StopForShutdown();
            _aimAssistVisual?.StopForShutdown();
            _surfaceBinder?.StopForShutdown();

            if (_ownsImpactEffectInstance && _impactEffect != null && _impactEffect.gameObject.activeSelf)
            {
                _impactEffect.gameObject.SetActive(false);
            }

            if (_hostObject != null && _hostObject.activeSelf)
            {
                _hostObject.SetActive(false);
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            StopForShutdown();

            _pool?.Dispose();
            _aimAssistVisual?.Dispose();
            _surfaceBinder?.Dispose();

            if (_ownsImpactEffectInstance && _impactEffect != null)
            {
                if (_impactEffect.gameObject.activeSelf)
                {
                    _impactEffect.gameObject.SetActive(false);
                }

                UnityEngine.Object.Destroy(_impactEffect.gameObject);
            }

            if (_hostObject != null)
            {
                if (_hostObject.activeSelf)
                {
                    _hostObject.SetActive(false);
                }

                UnityEngine.Object.Destroy(_hostObject);
            }

            if (_ownsFlightConfig && _flightConfig != null)
            {
                UnityEngine.Object.Destroy(_flightConfig);
            }

            if (_ownsRecoveryConfig && _recoveryConfig != null)
            {
                UnityEngine.Object.Destroy(_recoveryConfig);
            }
        }

        private void HandleShotFired(in WeaponFrameOutput frame)
        {
            ArrowShotResult shot = frame.Shot;
            ArrowLaunchParams launchParams = new ArrowLaunchParams(
                shot.TipPosition,
                shot.Direction,
                shot.InitialSpeedMetersPerSecond,
                shot.ArrowMassKg > 0f ? shot.ArrowMassKg : ArrowBallisticsConstants.DefaultArrowMassKg);

            bool hasAssist = _settings != null && _settings.HasAssist;

            int trackedId = _nockedArrowId;
            RangeArrowInstance instance = null;

            if (trackedId > 0 && _activeById.TryGetValue(trackedId, out RangeArrowInstance nockedInst))
            {
                instance = nockedInst;
                _nockedArrowId = 0;
            }
            else
            {
                HandSide stringHand = frame.Weapon.StringHand;
                int strIdx = (int)stringHand;
                if (_heldArrowId[strIdx] > 0 && _activeById.TryGetValue(_heldArrowId[strIdx], out RangeArrowInstance heldInst))
                {
                    trackedId = _heldArrowId[strIdx];
                    instance = heldInst;
                    _heldArrowId[strIdx] = 0;
                }
            }

            if (instance == null)
            {
                trackedId = 0;
                instance = _pool.Rent();
            }

            if (_heldArrowId[0] == trackedId)
            {
                _heldArrowId[0] = 0;
            }

            if (_heldArrowId[1] == trackedId)
            {
                _heldArrowId[1] = 0;
            }

            LaunchInstanceInternal(instance, launchParams, hasAssist, trackedId);
        }

        private int LaunchInstanceInternal(
            RangeArrowInstance instance,
            ArrowLaunchParams launchParams,
            bool hasAssist,
            int existingTrackedId)
        {
            if (IsStopped || instance == null || instance.IsDisposed || instance.IsShutdownBlocked)
            {
                return 0;
            }

            instance.ClearPoseBlend();
            instance.Visual?.SetBlocked(false);
            instance.Visual?.SetOpacity(1f);

            // 득점 티켓은 발사 순간의 촉 위치와 조준 보조 활성 여부로 발급한다 (§5.3, C2, C3).
            _scoreSession?.Launch(instance.Ticket, launchParams.TipWorldPosition, hasAssist);

            if (IsStopped || instance.IsDisposed || instance.IsShutdownBlocked)
            {
                return 0;
            }

            int launchedId;
            if (existingTrackedId > 0 &&
                _fieldManager.LaunchTrackedArrow(existingTrackedId, launchParams, _flightConfig, _caster))
            {
                launchedId = existingTrackedId;
            }
            else
            {
                if (IsStopped || instance.IsDisposed || instance.IsShutdownBlocked)
                {
                    return 0;
                }

                if (existingTrackedId > 0)
                {
                    _activeById.Remove(existingTrackedId);
                }

                launchedId = _fieldManager.RegisterLaunchedArrow(
                    instance.FlightController,
                    launchParams,
                    _flightConfig,
                    _caster);
                if (IsStopped || instance.IsDisposed || instance.IsShutdownBlocked || launchedId <= 0)
                {
                    return 0;
                }

                BindActiveId(instance, launchedId);
            }

            if (IsStopped || instance.IsDisposed || instance.IsShutdownBlocked)
            {
                return 0;
            }

            instance.StartTrail();
            DispatchArrowLaunched(launchedId, in launchParams);
            return launchedId;
        }

        private void SyncPullResolution(HandSide side, in HandVisualState hand, in WeaponFrameOutput frame)
        {
            int idx = (int)side;
            int pullingId = _pullingArrowId[idx];
            if (pullingId <= 0)
            {
                return;
            }

            if (hand.State == HandState.HoldingEmbeddedArrow)
            {
                return;
            }

            bool hasCompletedIntoArrowOrNock =
                hand.State == HandState.HoldingArrow
                || ((hand.State == HandState.ArrowNocked || hand.State == HandState.Drawing)
                    && frame.Weapon.HasArrowNocked
                    && frame.Weapon.StringHand == side)
                || (hand.State == HandState.Empty
                    && frame.Events.HasArrowNocked
                    && frame.Weapon.HasArrowNocked
                    && side != frame.Weapon.BowHand);

            if (hasCompletedIntoArrowOrNock)
            {
                _pullingArrowId[idx] = 0;
                if (_fieldManager.CompleteEmbeddedPull(pullingId, out float alignDuration))
                {
                    if (IsStopped) return;
                    _heldArrowId[idx] = pullingId;
                    if (_activeById.TryGetValue(pullingId, out RangeArrowInstance recovered))
                    {
                        recovered.Ticket.End();
                        recovered.Visual?.ResetVisual();
                        recovered.StartPoseBlendFromCurrent(alignDuration);
                    }
                }

                return;
            }

            FieldArrowPullCancelReason reason;
            if (hand.State == HandState.Empty)
            {
                reason = FieldArrowPullCancelReason.ReleasedBeforeComplete;
            }
            else if (hand.IsLocked)
            {
                reason = FieldArrowPullCancelReason.SafetyLockStarted;
            }
            else if (hand.State == HandState.WaitingForNewPress)
            {
                reason = FieldArrowPullCancelReason.TeleportStarted;
            }
            else
            {
                reason = FieldArrowPullCancelReason.ExternalCancel;
            }

            _fieldManager.CancelEmbeddedPull(pullingId, reason, out _);
            _pullingArrowId[idx] = 0;
        }

        private void SyncNockedReleaseOrRetrieve(in WeaponFrameOutput frame)
        {
            if (_nockedArrowId <= 0 || frame.Weapon.HasArrowNocked)
            {
                return;
            }

            int arrowId = _nockedArrowId;
            _nockedArrowId = 0;

            if (_activeById.TryGetValue(arrowId, out RangeArrowInstance inst))
            {
                inst.ClearPoseBlend();
                inst.Visual?.SetBlocked(false);
            }

            if (frame.Events.HasArrowRetrieved)
            {
                HandSide holder = ResolveRetrievedArrowHand(in frame);
                int holderIdx = (int)holder;
                _fieldManager.TransitionToHeld(arrowId);
                if (IsStopped) return;
                _heldArrowId[holderIdx] = arrowId;
                return;
            }

            // 조준 취소·벽 막힘·활 먼저 놓기·잠금 중 놓기 -> 속도 0 낙하
            _fieldManager.DropTrackedArrow(arrowId, frame.Events.ArrowDropVelocity, enableDropPhysics: true);
        }

        private void SyncHeldArrowRelease(HandSide side, in HandVisualState hand, in WeaponActionEvent events)
        {
            int idx = (int)side;
            int heldId = _heldArrowId[idx];
            if (heldId <= 0)
            {
                return;
            }

            // 여전히 손에 들었거나 시위 걸림/당김 상태라면 유지 (걸기 전환은 SyncNockArrow가 처리)
            if (hand.State == HandState.HoldingArrow ||
                hand.State == HandState.ArrowNocked ||
                hand.State == HandState.Drawing)
            {
                return;
            }

            // F2 걸쇠 무기에서 손이 화살을 올리고 빈손이 되었으나 아직 HasArrowNocked인 경우는 SyncNockArrow에 위임
            if (events.HasArrowNocked)
            {
                return;
            }

            _heldArrowId[idx] = 0;

            if (_activeById.TryGetValue(heldId, out RangeArrowInstance inst))
            {
                inst.ClearPoseBlend();
                inst.Visual?.SetBlocked(false);
            }

            bool storedInQuiver = events.HasStoredArrowInQuiver &&
                                  (!events.HasDroppedArrow || _lastInputInQuiverEntrance[idx]);

            if (storedInQuiver)
            {
                _fieldManager.ReturnToQuiver(heldId);
                return;
            }

            if (inst != null && !_isHandLockedPrevFrame[idx])
            {
                inst.FlightController.ApplyExternalRootPose(hand.VirtualPosition, hand.VirtualRotation);
            }

            _fieldManager.DropTrackedArrow(heldId, events.ArrowDropVelocity, enableDropPhysics: true);
        }

        private void ProcessGrabEvent(
            HandSide side,
            GrabCandidateKind kind,
            int targetId,
            in HandVisualState hand,
            bool isRemote,
            in WeaponFrameOutput frame)
        {
            int idx = (int)side;

            switch (kind)
            {
                case GrabCandidateKind.WornQuiverArrow:
                {
                    if (hand.State != HandState.HoldingArrow)
                    {
                        return;
                    }

                    RangeArrowInstance inst = _pool.Rent();
                    inst.FlightController.ApplyExternalRootPose(hand.VirtualPosition, hand.VirtualRotation);
                    int arrowId = _fieldManager.RegisterHeldArrow(inst.FlightController, inst.VisualRoot);
                    if (IsStopped || arrowId <= 0) return;
                    BindActiveId(inst, arrowId);
                    _heldArrowId[idx] = arrowId;
                    break;
                }

                case GrabCandidateKind.DroppedArrow:
                {
                    bool isHeldOrSameFrameNocked = hand.State == HandState.HoldingArrow
                        || ((hand.State == HandState.ArrowNocked || hand.State == HandState.Drawing)
                            && frame.Weapon.HasArrowNocked
                            && frame.Weapon.StringHand == side)
                        || (hand.State == HandState.Empty
                            && frame.Events.HasArrowNocked
                            && frame.Weapon.HasArrowNocked
                            && side != frame.Weapon.BowHand);
                    if (!isHeldOrSameFrameNocked)
                    {
                        return;
                    }

                    if (_fieldManager.TryBeginGrab(targetId, hand.VirtualPosition, out FieldArrowGrabResult grabResult) &&
                        grabResult.Outcome == FieldArrowGrabOutcome.RecoveredImmediately)
                    {
                        if (IsStopped) return;
                        _heldArrowId[idx] = grabResult.ArrowId;
                        if (_activeById.TryGetValue(grabResult.ArrowId, out RangeArrowInstance inst))
                        {
                            inst.Ticket.End();
                            inst.Visual?.ResetVisual();
                            inst.StartPoseBlendFromCurrent(isRemote ? WeaponExecutionSession.RemoteGrabSeconds : DefaultHandAlignSeconds);
                        }
                    }

                    break;
                }

                case GrabCandidateKind.EmbeddedArrow:
                {
                    if (hand.State != HandState.HoldingEmbeddedArrow)
                    {
                        return;
                    }

                    Vector3 grabPos = _lastInputHandPosition[idx];
                    if (_fieldManager.TryBeginGrab(targetId, grabPos, out FieldArrowGrabResult grabResult) &&
                        grabResult.Outcome == FieldArrowGrabOutcome.StartedPullOut)
                    {
                        if (IsStopped) return;
                        _pullingArrowId[idx] = grabResult.ArrowId;
                    }

                    break;
                }
            }
        }

        private void SyncNockArrow(in WeaponFrameOutput frame)
        {
            if (!frame.Weapon.HasArrowNocked)
            {
                return;
            }

            if (_nockedArrowId > 0)
            {
                return;
            }

            int candidateId = 0;
            HandSide stringHand = frame.Weapon.StringHand;
            int strIdx = (int)stringHand;
            int otherIdx = strIdx == 0 ? 1 : 0;

            if (_heldArrowId[strIdx] > 0)
            {
                candidateId = _heldArrowId[strIdx];
                _heldArrowId[strIdx] = 0;
            }
            else if (_heldArrowId[otherIdx] > 0)
            {
                HandVisualState otherHand = otherIdx == 0 ? frame.LeftHand : frame.RightHand;
                if (otherHand.State != HandState.HoldingArrow)
                {
                    candidateId = _heldArrowId[otherIdx];
                    _heldArrowId[otherIdx] = 0;
                }
            }

            if (candidateId > 0)
            {
                _fieldManager.TransitionToNocked(candidateId);
                if (IsStopped) return;
                _nockedArrowId = candidateId;
            }
            else
            {
                // F2 걸쇠 무기 외부 로드 등 사전 보유 화살 없이 직접 장전된 경우 풀에서 1발 생성
                RangeArrowInstance inst = _pool.Rent();
                Quaternion nockRot = ComputeNockedArrowRotation(in frame.Weapon);
                inst.FlightController.ApplyExternalRootPose(frame.Weapon.NockPosition, nockRot);
                int newId = _fieldManager.RegisterNockedArrow(inst.FlightController, inst.VisualRoot);
                if (IsStopped || newId <= 0) return;
                BindActiveId(inst, newId);
                _nockedArrowId = newId;
            }

            if (_activeById.TryGetValue(_nockedArrowId, out RangeArrowInstance nockedInstance))
            {
                nockedInstance.StartPoseBlendFromCurrent(DefaultHandAlignSeconds);
                if (frame.Events.HasArrowNocked)
                {
                    nockedInstance.Visual?.PlayNockFlash();
                }
            }
        }

        private void UpdateHeldArrowPose(HandSide side, in HandVisualState hand, float deltaTime)
        {
            int idx = (int)side;
            int heldId = _heldArrowId[idx];
            if (heldId <= 0 || !_activeById.TryGetValue(heldId, out RangeArrowInstance inst))
            {
                return;
            }

            if (hand.TrackingState == TrackingState.FullLoss)
            {
                return;
            }

            inst.Visual?.SetBlocked(false);
            inst.ApplyTargetPose(hand.VirtualPosition, hand.VirtualRotation, deltaTime);
        }

        private void UpdateNockedArrowPose(in WeaponVisualPose weapon, float deltaTime)
        {
            if (_nockedArrowId <= 0 || !weapon.HasArrowNocked)
            {
                return;
            }

            if (!_activeById.TryGetValue(_nockedArrowId, out RangeArrowInstance inst))
            {
                return;
            }

            Quaternion rotation = ComputeNockedArrowRotation(in weapon);
            inst.ApplyTargetPose(weapon.NockPosition, rotation, deltaTime);

            // §6.9: 막힘과 안전 잠금이 겹치면 잠금 표시만 보인다.
            bool showBlocked = weapon.IsWallBlocked && !weapon.IsSafetyLocked;
            inst.Visual?.SetBlocked(showBlocked);
        }

        private void HandleArrowImpact(RangeArrowInstance instance, ArrowImpactInfo impact)
        {
            if (IsStopped || instance == null || instance.IsDisposed || instance.IsShutdownBlocked)
            {
                return;
            }

            // 1) 재질별 착탄 파편 재생 (§6.9)
            if (_impactEffect != null)
            {
                RangeSurfaceKind artKind = RangeSurfaceBinder.MapToRangeSurfaceKind(impact.SurfaceKind);
                if (impact.Outcome == ArrowImpactOutcome.Penetrate)
                {
                    _impactEffect.PlayPierce(artKind, impact.HitPoint, impact.ExitPoint, impact.IncomingDirection);
                }
                else
                {
                    ImpactResult artResult = RangeSurfaceBinder.MapToImpactResult(impact.Outcome);
                    _impactEffect.Play(artKind, artResult, impact.HitPoint, impact.HitNormal, impact.IncomingDirection);
                }
            }

            if (IsStopped || instance.IsDisposed || instance.IsShutdownBlocked)
            {
                return;
            }

            // 2) 박힌 직후 0.3초 떨림 재생 (§6.9)
            if (impact.Outcome == ArrowImpactOutcome.Embed)
            {
                instance.Visual?.PlayImpactTremor();
            }

            if (IsStopped || instance.IsDisposed || instance.IsShutdownBlocked)
            {
                return;
            }

            // 3) 점수판 기록 (§5.2, §5.3, N5, N6, C1~C3)
            RecordScoreIfApplicable(instance, in impact);

            if (IsStopped || instance.IsDisposed || instance.IsShutdownBlocked)
            {
                return;
            }

            DispatchArrowImpacted(instance.ArrowId, in impact);
        }

        private void DispatchArrowLaunched(int arrowId, in ArrowLaunchParams launchParams)
        {
            Delegate[] list = EventDispatchCache.Resolve(OnArrowLaunched, ref _cachedArrowLaunchedKey, ref _cachedArrowLaunchedList);
            if (list == null)
            {
                return;
            }

            Delegate snapshotAtStart = _cachedArrowLaunchedKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (IsStopped) return;
                Action<int, ArrowLaunchParams> current = OnArrowLaunched;
                if (current == null) return;
                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) &&
                    !EventDispatchCache.HasHandler(current, target, ref _cachedArrowLaunchedKey, ref _cachedArrowLaunchedList))
                {
                    continue;
                }

                ((Action<int, ArrowLaunchParams>)target).Invoke(arrowId, launchParams);
            }
        }

        private void DispatchArrowImpacted(int arrowId, in ArrowImpactInfo impact)
        {
            Delegate[] list = EventDispatchCache.Resolve(OnArrowImpacted, ref _cachedArrowImpactedKey, ref _cachedArrowImpactedList);
            if (list == null)
            {
                return;
            }

            Delegate snapshotAtStart = _cachedArrowImpactedKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (IsStopped) return;
                Action<int, ArrowImpactInfo> current = OnArrowImpacted;
                if (current == null) return;
                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) &&
                    !EventDispatchCache.HasHandler(current, target, ref _cachedArrowImpactedKey, ref _cachedArrowImpactedList))
                {
                    continue;
                }

                ((Action<int, ArrowImpactInfo>)target).Invoke(arrowId, impact);
            }
        }

        private void RecordScoreIfApplicable(RangeArrowInstance instance, in ArrowImpactInfo impact)
        {
            if (IsStopped || _scoreSession == null || instance.Ticket == null)
            {
                return;
            }

            // 다른 물체나 표적에서 튕긴 이력이 있으면 티켓에 반사 표시 (§5.3, N6)
            if (impact.HasRicochetedPreviously || impact.Outcome == ArrowImpactOutcome.Ricochet)
            {
                instance.Ticket.Rebound();
            }

            if (!_surfaceBinder.TryGetTargetIndex(impact.HitCollider, out int targetIndex))
            {
                return;
            }

            if (_range == null ||
                targetIndex < 0 ||
                targetIndex >= _range.TargetCount ||
                targetIndex >= RangeLayout.Targets.Count)
            {
                return;
            }

            Transform faceTransform = _range.GetTargetFace(targetIndex);
            if (faceTransform == null)
            {
                return;
            }

            // §5.2: 과녁 앞면(+Z = 사선 쪽)에 닿은 경우에만 기록. 옆면·뒷면은 제외.
            Vector3 faceNormal = faceTransform.forward.normalized;
            Vector3 hitNormal = impact.HitNormal.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                ? impact.HitNormal.normalized
                : Vector3.zero;
            if (Vector3.Dot(hitNormal, faceNormal) < TargetFrontFaceNormalDotThreshold)
            {
                return;
            }

            ImpactKind scoreImpactKind;
            switch (impact.Outcome)
            {
                case ArrowImpactOutcome.Embed:
                    scoreImpactKind = ImpactKind.Stuck;
                    break;
                case ArrowImpactOutcome.Ricochet:
                    scoreImpactKind = ImpactKind.Rebounded;
                    break;
                case ArrowImpactOutcome.Drop:
                    scoreImpactKind = ImpactKind.Dropped;
                    break;
                default:
                    return;
            }

            // faceTransform은 +Z가 사선 쪽이므로 +X는 플레이어 기준 왼쪽이다.
            // 점수판 확대 표적은 플레이어 기준 오른쪽이 +X이므로 X 부호를 반전한다.
            Vector3 localContact = faceTransform.InverseTransformPoint(impact.HitPoint);
            Vector2 faceOffset = new Vector2(-localContact.x, localContact.y);
            TargetFace targetFace = new TargetFace(RangeLayout.Targets[targetIndex].DistanceMeters);

            _scoreSession.TryRecord(instance.Ticket, targetFace, impact.HitPoint, faceOffset, scoreImpactKind);
        }

        private void HandleArrowFadeUpdated(FieldArrowFadeUpdate update)
        {
            if (IsStopped)
            {
                return;
            }

            if (_activeById.TryGetValue(update.ArrowId, out RangeArrowInstance inst))
            {
                if (inst.FlightController.FadeTarget == null) inst.Visual?.SetOpacity(update.NormalizedAlpha);
            }
        }

        private void HandleArrowRemoved(FieldArrowRemovalInfo info)
        {
            if (IsStopped)
            {
                return;
            }
            if (_heldArrowId[0] == info.ArrowId)
            {
                _heldArrowId[0] = 0;
            }

            if (_heldArrowId[1] == info.ArrowId)
            {
                _heldArrowId[1] = 0;
            }

            if (_pullingArrowId[0] == info.ArrowId)
            {
                _pullingArrowId[0] = 0;
            }

            if (_pullingArrowId[1] == info.ArrowId)
            {
                _pullingArrowId[1] = 0;
            }

            if (_nockedArrowId == info.ArrowId)
            {
                _nockedArrowId = 0;
            }

            // 같은 컨트롤러가 이미 새 ID로 대여되었으면 이전 제거 통지를 무시한다.
            if (_activeById.TryGetValue(info.ArrowId, out var instance) && instance.ArrowId == info.ArrowId)
            {
                _activeById.Remove(info.ArrowId);
                _pool.Return(instance);
            }
        }

        private void BindActiveId(RangeArrowInstance instance, int arrowId)
        {
            if (instance.ArrowId > 0 && instance.ArrowId != arrowId)
            {
                _activeById.Remove(instance.ArrowId);
            }

            instance.ArrowId = arrowId;
            _activeById[arrowId] = instance;
        }

        private ArrowAimAssistOptions ReadAssistOptions()
        {
            if (_settings == null)
            {
                return ArrowAimAssistOptions.AllDisabled;
            }

            return new ArrowAimAssistOptions(
                isReticleEnabled: _settings[RangeOption.Reticle] != 0,
                isTrajectoryEnabled: _settings[RangeOption.Trajectory] != 0,
                isImpactMarkerEnabled: _settings[RangeOption.Impact] != 0);
        }

        private HandSide ResolveRetrievedArrowHand(in WeaponFrameOutput frame)
        {
            if (frame.LeftHand.State == HandState.HoldingArrow && _heldArrowId[0] == 0)
            {
                return HandSide.Left;
            }

            if (frame.RightHand.State == HandState.HoldingArrow && _heldArrowId[1] == 0)
            {
                return HandSide.Right;
            }

            return frame.Weapon.StringHand;
        }

        private static float ResolveAssistArrowMassKg(in WeaponVisualPose weapon)
        {
            if (weapon.PredictedEnergyJoules > 1e-4f && weapon.PredictedSpeedMetersPerSecond > 0.1f)
            {
                float derivedMass = (2f * weapon.PredictedEnergyJoules) /
                    (weapon.PredictedSpeedMetersPerSecond * weapon.PredictedSpeedMetersPerSecond);
                if (derivedMass > 0.001f &&
                    Mathf.Abs(derivedMass - ArrowBallisticsConstants.DefaultArrowMassKg) > 0.001f)
                {
                    return derivedMass;
                }
            }

            return ArrowBallisticsConstants.DefaultArrowMassKg;
        }

        private static Quaternion ComputeNockedArrowRotation(in WeaponVisualPose weapon)
        {
            Vector3 forward = weapon.ArrowDirection.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                ? weapon.ArrowDirection.normalized
                : Vector3.forward;
            Vector3 up = weapon.BowRotation * Vector3.up;
            if (Vector3.Cross(forward, up).sqrMagnitude <= 1e-6f)
            {
                up = weapon.BowRotation * Vector3.right;
            }

            return Quaternion.LookRotation(forward, up);
        }
    }
}

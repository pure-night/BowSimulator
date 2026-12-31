using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using BowSimulator.Core;
using BowSimulator.Flight;
using BowSimulator.Locomotion;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

namespace BowSimulator.Tests.PlayMode.D5
{
    /// <summary>
    /// 04 §9.3·§9.4 타임라인·물리 5ms·보간·렌더 제출·정지 노이즈 바닥 관찰기.
    /// 관찰자 실행 순서 강제 금지, 원값 보존 원칙을 준수한다.
    /// </summary>
    public sealed class D5TimelineRecorder : ID5FlightObserver, IDisposable
    {
        private const float ExpectedWalkSpeedMps = 2.0f;
        private const float WalkSpeedToleranceMps = 0.05f;
        private const float WalkDirectionAngleToleranceDeg = 1.0f;
        private const float StationaryMaxDisplacementMeters = 1e-5f;
        private const float StationaryMaxSpeedMps = 1e-3f;

        private readonly struct RigFrameMotion
        {
            public readonly bool HasSample;
            public readonly int Frame;
            public readonly float DeltaTimeSeconds;
            public readonly Vector3 Displacement;
            public readonly float DisplacementMeters;
            public readonly float SpeedMps;
            public readonly Vector3 Direction;

            public RigFrameMotion(
                int frame,
                float deltaTimeSeconds,
                Vector3 displacement,
                float displacementMeters,
                float speedMps,
                Vector3 direction)
            {
                HasSample = true;
                Frame = frame;
                DeltaTimeSeconds = deltaTimeSeconds;
                Displacement = displacement;
                DisplacementMeters = displacementMeters;
                SpeedMps = speedMps;
                Direction = direction;
            }
        }

        private readonly List<D5TimelineEvent> _events = new List<D5TimelineEvent>(4096);
        private readonly List<D5TimelineEvent> _archivedSampleTimelines = new List<D5TimelineEvent>(16384);
        private readonly StringBuilder _orderBuilder = new StringBuilder(512);
        private readonly long _originTicks;

        private GameManager _gameManager;
        private LongbowVisual _bow;
        private Camera _mainCamera;
        private Transform _rigTransform;
        private WeaponControllerBehaviour _weapon;
        private RangeArrows _arrows;
        private RangeTravel _travel;
        private D5LongbowReferenceAdapter _longbowAdapter;
        private D5SynchronizedInputAdapter _inputAdapter;

        private int _nextSeq;
        private bool _isAttached;
        private bool _isManualMode;
        private int _manualLogicalFrame;

        // 프레임별 카운터
        private int _currentFrameTracked = -1;
        private int _gmUpdateCountThisFrame;
        private int _weaponStepCountThisFrame;
        private int _renderContextCountThisFrame;
        private int _cameraSubmissionCountThisFrame;
        private int _gameCameraSubmissionCountThisFrame;

        // P1-1: 매 프레임 실제 리그 변위·dt 추적
        private bool _hasRigPosBeforeCurrentTick;
        private Vector3 _rigPosBeforeCurrentTick;
        private float _currentTickDtSeconds;
        private RigFrameMotion _lastCompletedRigMotion;
        private RigFrameMotion _rigMotionOnFMinus1;
        private RigFrameMotion _rigMotionOnF;

        // 추적 화살 상태
        private ArrowFlightController _trackedController;
        private ArrowVisual _trackedVisual;
        private Renderer _trackedRenderer;
        private Vector3 _tipInRendererLocal;
        private bool _hasTrackedRenderer;
        private int _trackedArrowInstanceId;
        private string _trackedArrowObjectName = string.Empty;

        // P1-2: 발사 전 장전 실물 F-1 및 F 자세 갱신 분리 추적
        private bool _hasNockedFMinus1Sample;
        private int _lastNockedExternalPoseFrame = -1;
        private Vector3 _lastNockedExternalPoseTip;
        private Vector3 _lastNockedExternalPoseRootPosition;
        private Vector3 _lastNockedExternalPoseNockPosition;
        private int _lastNockedExternalPoseArrowInstanceId;
        private string _lastNockedExternalPoseArrowObjectName = string.Empty;
        private int _nockedExternalPoseSampleCountBeforeLaunch;

        private bool _hasExternalPoseOnF;
        private int _externalPoseFrameOnF = -1;
        private Vector3 _externalPoseTipOnF;

        // 발사 추적 상태
        private bool _isCapturingShot;
        private int _releaseFrame = -1;
        private bool _hasLaunchEntered;
        private bool _hasLaunchCompleted;
        private Vector3 _launchTipPosition;
        private Vector3 _postLaunchActualTip;
        private Vector3 _postLaunchRenderMatrixTip;
        private bool _hasPostLaunchRenderMatrixTip;
        private ArrowShotResult _capturedShotResult;
        private bool _hasCapturedShotResult;
        private int _launchedArrowId;
        private bool _hasAutoUpdateBeforeLaunchOnF;
        private bool _hasAutoUpdateAfterLaunchOnF;
        private int _physicsStepsOnF;
        private int _physicsStepsOnFPlus1;
        private float _simTimeEndOfF;
        private float _simTimeEndOfFPlus1;
        private float _deltaTimeOnF;
        private float _unscaledDeltaTimeOnF;
        private float _deltaTimeOnFPlus1;
        private float _unscaledDeltaTimeOnFPlus1;
        private int _gmUpdateCountOnF;
        private int _weaponStepCountOnF;
        private int _leftSeqOnF;
        private int _rightSeqOnF;
        private bool _isSampleSeqMatchedOnF;

        private int _firstPhysicsMoveOffset = -1;
        private float _firstPhysicsMoveMeters;
        private Vector3 _firstPhysicsMoveTip;
        private int _firstInterpolatedMoveOffset = -1;
        private float _firstInterpolatedMoveMeters;
        private Vector3 _firstInterpolatedMoveTip;
        private int _firstRenderMoveOffset = -1;
        private float _firstRenderMoveMeters;
        private Vector3 _firstRenderMoveTip;
        private int _impactCountDuringCapture;
        private bool _hasEndedBeforeInterpolation;
        private readonly List<string> _step5msSeqOnF = new List<string>(8);
        private readonly List<string> _step5msSeqOnFPlus1 = new List<string>(8);
        private int _renderSubmissionsOnF;
        private int _gameCameraSubmissionsOnF;
        private bool _isStereoEnabledObserved;

        // 정지 노이즈 측정
        private bool _isMeasuringNoise;
        private bool _hasPrevNoiseSample;
        private Vector3 _prevNoiseRenderTip;
        private float _noiseMaxDeltaMeters;
        private int _noiseSampleCount;
        private int _totalRenderContextSubmissions;
        private int _totalMainCameraSubmissions;

        public float StationaryNoiseFloorMeters { get; private set; }
        public float MovementDetectionThresholdMeters => Mathf.Max(StationaryNoiseFloorMeters * 2f, 1e-6f);
        public int TotalRenderContextSubmissions => _totalRenderContextSubmissions;
        public int TotalMainCameraSubmissions => _totalMainCameraSubmissions;
        public IReadOnlyList<D5TimelineEvent> CurrentShotEvents => _events;
        public IReadOnlyList<D5TimelineEvent> ArchivedTimelines => _archivedSampleTimelines;

        public D5TimelineRecorder()
        {
            _originTicks = Stopwatch.GetTimestamp();
        }

        public void Attach(
            GameManager gameManager,
            LongbowVisual bow,
            Camera mainCamera,
            Transform rigTransform,
            WeaponControllerBehaviour weapon,
            RangeArrows arrows,
            RangeTravel travel,
            D5LongbowReferenceAdapter longbowAdapter,
            D5SynchronizedInputAdapter inputAdapter,
            bool isManualMode)
        {
            Detach();

            _gameManager = gameManager;
            _bow = bow;
            _mainCamera = mainCamera;
            _rigTransform = rigTransform;
            _weapon = weapon;
            _arrows = arrows;
            _travel = travel;
            _longbowAdapter = longbowAdapter;
            _inputAdapter = inputAdapter;
            _isManualMode = isManualMode;
            _manualLogicalFrame = 0;

            _hasRigPosBeforeCurrentTick = false;
            _lastCompletedRigMotion = default;
            _rigMotionOnFMinus1 = default;
            _rigMotionOnF = default;
            ResetTrackedArrowBindingAndPreLaunchState();
            ResetPerShotCaptureState();

            GameManager.D5BeforeUpdate = HandleBeforeGameManagerUpdate;
            GameManager.D5AfterUpdate = HandleAfterGameManagerUpdate;
            LongbowVisual.D5OnSetDraw = HandleLongbowSetDraw;
            LongbowVisual.D5BeforePlayRelease = HandleLongbowBeforePlayRelease;
            LongbowVisual.D5OnLateUpdate = HandleLongbowLateUpdate;
            ArrowFlightController.D5Observer = this;

            if (_inputAdapter != null)
            {
                _inputAdapter.OnHandSampleRead += HandleHandSampleRead;
            }

            if (_weapon != null)
            {
                _weapon.OnArrowFired += HandleWeaponArrowFired;
            }

            if (_arrows != null)
            {
                _arrows.OnArrowLaunched += HandleRangeArrowsLaunched;
            }

            if (_travel != null)
            {
                _travel.OnPrepare += HandleWeaponStepPrepare;
            }

            RenderPipelineManager.beginContextRendering += HandleBeginContextRendering;
            RenderPipelineManager.beginCameraRendering += HandleBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += HandleEndCameraRendering;
            RenderPipelineManager.endContextRendering += HandleEndContextRendering;

            _isAttached = true;
        }

        public void Detach()
        {
            if (!_isAttached)
            {
                return;
            }

            _isAttached = false;
            GameManager.D5BeforeUpdate = null;
            GameManager.D5AfterUpdate = null;
            LongbowVisual.D5OnSetDraw = null;
            LongbowVisual.D5BeforePlayRelease = null;
            LongbowVisual.D5OnLateUpdate = null;
            ArrowFlightController.D5Observer = null;

            if (_inputAdapter != null)
            {
                _inputAdapter.OnHandSampleRead -= HandleHandSampleRead;
            }

            if (_weapon != null)
            {
                _weapon.OnArrowFired -= HandleWeaponArrowFired;
            }

            if (_arrows != null)
            {
                _arrows.OnArrowLaunched -= HandleRangeArrowsLaunched;
            }

            if (_travel != null)
            {
                _travel.OnPrepare -= HandleWeaponStepPrepare;
            }

            RenderPipelineManager.beginContextRendering -= HandleBeginContextRendering;
            RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= HandleEndCameraRendering;
            RenderPipelineManager.endContextRendering -= HandleEndContextRendering;
        }

        public void Dispose()
        {
            Detach();
        }

        public void SetManualLogicalFrame(int logicalFrame, float tickDt, float stepDt)
        {
            _manualLogicalFrame = logicalFrame;
            ResetFrameCountersIfNeeded(logicalFrame);
            if (_isCapturingShot && _releaseFrame >= 0 && logicalFrame == _releaseFrame + 1)
            {
                _deltaTimeOnFPlus1 = stepDt;
                _unscaledDeltaTimeOnFPlus1 = tickDt;
            }
        }

        public void NotifyManualTickBoundary(int logicalFrame, float tickDt, int sampleSeqId)
        {
            _manualLogicalFrame = logicalFrame;
            ResetFrameCountersIfNeeded(logicalFrame);
            _gmUpdateCountThisFrame++;
            BeginRigTickSample(tickDt);
            if (_isCapturingShot && _releaseFrame == logicalFrame)
            {
                _gmUpdateCountOnF = _gmUpdateCountThisFrame;
            }
            RecordEvent(D5TimelineEventKind.GameManagerUpdateEnter, 0, 0f, Vector3.zero, Vector3.zero, 0f, 0, 0f, $"ManualTick seq={sampleSeqId} dt={tickDt:F6}");
        }

        public void NotifyManualTickExit(int logicalFrame)
        {
            EndRigTickSample(logicalFrame);
            RecordEvent(D5TimelineEventKind.GameManagerUpdateExit, 0, 0f, Vector3.zero, Vector3.zero, 0f, 0, 0f, "ManualTickExit");
        }

        public void BeginNoiseFloorMeasurement(ArrowFlightController stationaryArrow, ArrowVisual visual)
        {
            BindTrackedArrow(stationaryArrow, visual);
            _isMeasuringNoise = true;
            _hasPrevNoiseSample = false;
            _noiseMaxDeltaMeters = 0f;
            _noiseSampleCount = 0;
        }

        public void EndNoiseFloorMeasurement()
        {
            _isMeasuringNoise = false;
            StationaryNoiseFloorMeters = _noiseMaxDeltaMeters;
        }

        public void SetStationaryNoiseFloor(float noiseFloorMeters)
        {
            StationaryNoiseFloorMeters = Mathf.Max(0f, noiseFloorMeters);
        }

        public int NoiseSampleCount => _noiseSampleCount;

        public void BindTrackedArrow(ArrowFlightController controller, ArrowVisual visual)
        {
            // P1-2: 새 화살 바인딩 시점부터 이전 발 상태를 완전히 분리한다.
            ResetPerShotCaptureState();
            ResetTrackedArrowBindingAndPreLaunchState();

            _trackedController = controller;
            _trackedVisual = visual;
            _trackedArrowInstanceId = controller != null ? controller.GetInstanceID() : 0;
            _trackedArrowObjectName = controller != null ? controller.gameObject.name : string.Empty;

            if (visual != null && visual.Tip != null)
            {
                MeshRenderer renderer = visual.GetComponentInChildren<MeshRenderer>(true);
                if (renderer != null)
                {
                    _trackedRenderer = renderer;
                    _tipInRendererLocal = renderer.transform.InverseTransformPoint(visual.Tip.position);
                    _hasTrackedRenderer = true;
                }
            }
        }

        public void BeginShotCapture()
        {
            // F 프레임 캡처 필드만 초기화하며, 현재 바인딩된 화살의 발사 전 F-1 장전 실물 기록은 유지한다.
            ResetPerShotCaptureState();
            _isCapturingShot = true;
        }

        public void EndShotCapture(bool shouldArchiveTimeline, string archiveTag)
        {
            if (shouldArchiveTimeline && _events.Count > 0)
            {
                for (int i = 0; i < _events.Count; i++)
                {
                    D5TimelineEvent ev = _events[i];
                    ev.Note = string.IsNullOrEmpty(ev.Note) ? archiveTag : archiveTag + " | " + ev.Note;
                    _archivedSampleTimelines.Add(ev);
                }
            }

            // P1-2: 발사 종료 시 이전 발 상태와 화살 추적을 정리해 다음 발로 잔존하지 않게 한다.
            ResetPerShotCaptureState();
            ResetTrackedArrowBindingAndPreLaunchState();
        }

        private void ResetTrackedArrowBindingAndPreLaunchState()
        {
            _trackedController = null;
            _trackedVisual = null;
            _trackedRenderer = null;
            _tipInRendererLocal = Vector3.zero;
            _hasTrackedRenderer = false;
            _trackedArrowInstanceId = 0;
            _trackedArrowObjectName = string.Empty;

            _hasNockedFMinus1Sample = false;
            _lastNockedExternalPoseFrame = -1;
            _lastNockedExternalPoseTip = Vector3.zero;
            _lastNockedExternalPoseRootPosition = Vector3.zero;
            _lastNockedExternalPoseNockPosition = Vector3.zero;
            _lastNockedExternalPoseArrowInstanceId = 0;
            _lastNockedExternalPoseArrowObjectName = string.Empty;
            _nockedExternalPoseSampleCountBeforeLaunch = 0;
        }

        private void ResetPerShotCaptureState()
        {
            _events.Clear();
            _longbowAdapter?.ResetShotCapture();
            _isCapturingShot = false;
            _releaseFrame = -1;
            _hasLaunchEntered = false;
            _hasLaunchCompleted = false;
            _hasExternalPoseOnF = false;
            _externalPoseFrameOnF = -1;
            _externalPoseTipOnF = Vector3.zero;
            _rigMotionOnFMinus1 = default;
            _rigMotionOnF = default;
            _launchTipPosition = Vector3.zero;
            _postLaunchActualTip = Vector3.zero;
            _postLaunchRenderMatrixTip = Vector3.zero;
            _hasPostLaunchRenderMatrixTip = false;
            _capturedShotResult = default;
            _hasCapturedShotResult = false;
            _launchedArrowId = 0;
            _hasAutoUpdateBeforeLaunchOnF = false;
            _hasAutoUpdateAfterLaunchOnF = false;
            _physicsStepsOnF = 0;
            _physicsStepsOnFPlus1 = 0;
            _simTimeEndOfF = 0f;
            _simTimeEndOfFPlus1 = 0f;
            _deltaTimeOnF = 0f;
            _unscaledDeltaTimeOnF = 0f;
            _deltaTimeOnFPlus1 = 0f;
            _unscaledDeltaTimeOnFPlus1 = 0f;
            _gmUpdateCountOnF = 0;
            _weaponStepCountOnF = 0;
            _leftSeqOnF = -1;
            _rightSeqOnF = -1;
            _isSampleSeqMatchedOnF = false;
            _firstPhysicsMoveOffset = -1;
            _firstPhysicsMoveMeters = 0f;
            _firstPhysicsMoveTip = Vector3.zero;
            _firstInterpolatedMoveOffset = -1;
            _firstInterpolatedMoveMeters = 0f;
            _firstInterpolatedMoveTip = Vector3.zero;
            _firstRenderMoveOffset = -1;
            _firstRenderMoveMeters = 0f;
            _firstRenderMoveTip = Vector3.zero;
            _impactCountDuringCapture = 0;
            _hasEndedBeforeInterpolation = false;
            _step5msSeqOnF.Clear();
            _step5msSeqOnFPlus1.Clear();
            _renderSubmissionsOnF = 0;
            _gameCameraSubmissionsOnF = 0;
            _isStereoEnabledObserved = false;
        }

        private void BeginRigTickSample(float tickDtSeconds)
        {
            if (_rigTransform != null)
            {
                _rigPosBeforeCurrentTick = _rigTransform.position;
                _currentTickDtSeconds = tickDtSeconds;
                _hasRigPosBeforeCurrentTick = true;
            }
            else
            {
                _hasRigPosBeforeCurrentTick = false;
                _currentTickDtSeconds = 0f;
            }
        }

        private void EndRigTickSample(int frame)
        {
            if (!_hasRigPosBeforeCurrentTick || _rigTransform == null)
            {
                return;
            }

            _hasRigPosBeforeCurrentTick = false;
            Vector3 displacement = _rigTransform.position - _rigPosBeforeCurrentTick;
            float displacementMeters = displacement.magnitude;
            float dt = _currentTickDtSeconds;
            float speedMps = dt > 1e-7f ? displacementMeters / dt : 0f;
            Vector3 direction = displacementMeters > 1e-7f ? displacement / displacementMeters : Vector3.zero;

            var motion = new RigFrameMotion(frame, dt, displacement, displacementMeters, speedMps, direction);
            _lastCompletedRigMotion = motion;
            if (_isCapturingShot && _releaseFrame >= 0 && frame == _releaseFrame)
            {
                _rigMotionOnF = motion;
            }
        }

        public void PopulateShotRecord(D5ShotRecord record, float arrowLengthL, float arrowScaledLengthL, float arrowAxisAngleDeg, bool hasValidArrowAnchors)
        {
            D5LongbowSnapshot bowSnap = _longbowAdapter != null ? _longbowAdapter.LatestReleaseSnapshot : default;

            record.ReleaseFrameF = _releaseFrame;
            record.LeftSampleSeqId = _leftSeqOnF;
            record.RightSampleSeqId = _rightSeqOnF;
            record.IsSampleSeqMatched = _isSampleSeqMatchedOnF;
            record.GameManagerUpdateCountOnF = _gmUpdateCountOnF;
            record.WeaponStepCountOnF = _weaponStepCountOnF;
            record.ActualDeltaTimeOnF = _deltaTimeOnF;
            record.ActualUnscaledDeltaTimeOnF = _unscaledDeltaTimeOnF;
            record.ActualDeltaTimeOnFPlus1 = _deltaTimeOnFPlus1;
            record.ActualUnscaledDeltaTimeOnFPlus1 = _unscaledDeltaTimeOnFPlus1;
            record.LaunchedArrowId = _launchedArrowId;

            // P1-1: F 직전(F-1) 및 F 실제 리그 변위·dt·속도·방향 기록 및 유효성 평가
            PopulateRigMotion(record);

            record.HasValidLongbowAnchors = bowSnap.HasCaptured && bowSnap.HasValidAnchors;
            record.HasValidArrowAnchors = hasValidArrowAnchors;
            record.SelectedNockSide = _hasCapturedShotResult ? _capturedShotResult.NockSide : NockSide.None;
            record.HasLongbowSetDrawCalledOnF = bowSnap.HasSetDrawCalledOnFrame;
            record.LongbowLastSetDrawFrame = bowSnap.LastSetDrawFrame;
            record.LongbowDrawMetersAtPlayRelease = bowSnap.DrawMeters;
            record.WeaponShotDrawDistanceMeters = _hasCapturedShotResult ? _capturedShotResult.DrawDistanceMeters : 0f;
            record.DrawResidualDeltaMeters = Mathf.Abs(record.LongbowDrawMetersAtPlayRelease - record.WeaponShotDrawDistanceMeters);

            record.NockWorldN = bowSnap.NockWorldPosition;
            record.GripWorld = bowSnap.GripWorldPosition;
            record.BowRootPosition = bowSnap.BowRootPosition;
            record.BowRootForward = bowSnap.BowRootForward;
            record.ArrowLengthL = arrowLengthL;
            record.ArrowScaledAxisLengthL = arrowScaledLengthL;
            record.ArrowAxisAngleDeg = arrowAxisAngleDeg;

            bool hasIndependentRef = D5LongbowReferenceAdapter.ComputeIndependentReferenceTip(
                in bowSnap,
                record.SelectedNockSide,
                arrowLengthL,
                out Vector3 restWorldR,
                out Vector3 nockToRestDir,
                out Vector3 independentRefTip,
                out float bowForwardAngleDeg);

            record.RestWorldR = restWorldR;
            record.NockToRestDirection = nockToRestDir;
            record.BowForwardToNockRestAngleDeg = bowForwardAngleDeg;
            record.IndependentReferenceTip = independentRefTip;

            // P1-2: F 갱신 여부와 직전 장전 실물(F-1) 기록을 분리 보존 (F 미관측 시 F-1 대체 금지)
            bool isUpdatedOnF = _hasExternalPoseOnF && _releaseFrame >= 0 && _externalPoseFrameOnF == _releaseFrame;
            bool hasValidFMinus1 =
                _hasNockedFMinus1Sample &&
                _releaseFrame > 0 &&
                _lastNockedExternalPoseFrame == _releaseFrame - 1 &&
                _lastNockedExternalPoseArrowInstanceId == _trackedArrowInstanceId &&
                _trackedArrowInstanceId != 0 &&
                string.Equals(_lastNockedExternalPoseArrowObjectName, record.ArrowObjectName, StringComparison.Ordinal) &&
                _nockedExternalPoseSampleCountBeforeLaunch > 0 &&
                IsFiniteVector3(_lastNockedExternalPoseTip) &&
                _lastNockedExternalPoseTip.sqrMagnitude > 1e-6f;

            record.IsNockedArrowUpdatedOnF = isUpdatedOnF;
            record.HasValidNockedFMinus1Sample = hasValidFMinus1;
            record.NockedArrowLastUpdateFrame = isUpdatedOnF ? _externalPoseFrameOnF : _lastNockedExternalPoseFrame;
            record.NockedArrowFMinus1ResidualTip = _lastNockedExternalPoseTip;
            record.NockedFMinus1ArrowInstanceId = _lastNockedExternalPoseArrowInstanceId;
            record.NockedFMinus1ArrowObjectName = _lastNockedExternalPoseArrowObjectName;
            record.NockedFMinus1SampleCountBeforeLaunch = _nockedExternalPoseSampleCountBeforeLaunch;
            record.NockedFMinus1RootPosition = _lastNockedExternalPoseRootPosition;
            record.NockedFMinus1NockPosition = _lastNockedExternalPoseNockPosition;

            if (isUpdatedOnF && hasIndependentRef)
            {
                record.NockedArrowTipVsRefMeters = Vector3.Distance(_externalPoseTipOnF, independentRefTip);
                record.NockedArrowObservationStatus = "ObservedOnF";
            }
            else if (isUpdatedOnF)
            {
                record.NockedArrowTipVsRefMeters = float.NaN;
                record.NockedArrowObservationStatus = "Unverified_NoAnchors";
            }
            else
            {
                // F 자체 미관측은 원값 NaN으로 보존하고 F-1 값으로 대체하지 않는다.
                record.NockedArrowTipVsRefMeters = float.NaN;
                if (hasValidFMinus1)
                {
                    record.NockedArrowObservationStatus = "UnobservedOnF_ResidualOnly";
                }
                else if (!_hasNockedFMinus1Sample)
                {
                    record.NockedArrowObservationStatus = "UnobservedOnF_NoResidualSample";
                }
                else if (_lastNockedExternalPoseArrowInstanceId != _trackedArrowInstanceId ||
                         !string.Equals(_lastNockedExternalPoseArrowObjectName, record.ArrowObjectName, StringComparison.Ordinal))
                {
                    record.NockedArrowObservationStatus = "UnobservedOnF_ResidualArrowMismatch";
                }
                else
                {
                    record.NockedArrowObservationStatus = "UnobservedOnF_StaleResidualFrame";
                }
            }

            record.ShotTipPosition = _hasCapturedShotResult ? _capturedShotResult.TipPosition : Vector3.zero;
            record.ShotDirection = _hasCapturedShotResult ? _capturedShotResult.Direction : Vector3.zero;
            record.ShotSpeedMps = _hasCapturedShotResult ? _capturedShotResult.InitialSpeedMetersPerSecond : 0f;
            record.LaunchTipPosition = _launchTipPosition;
            record.PostLaunchActualTipPosition = _postLaunchActualTip;

            if (hasIndependentRef && _hasCapturedShotResult)
            {
                record.ShotTipVsIndependentRefMeters = Vector3.Distance(record.ShotTipPosition, independentRefTip);
                record.PostLaunchTipVsIndependentRefMeters = Vector3.Distance(record.PostLaunchActualTipPosition, independentRefTip);
            }
            else
            {
                record.ShotTipVsIndependentRefMeters = float.NaN;
                record.PostLaunchTipVsIndependentRefMeters = float.NaN;
            }

            record.ShotTipVsPostLaunchMeters = Vector3.Distance(record.ShotTipPosition, record.PostLaunchActualTipPosition);

            record.HasAutoUpdateBeforeLaunchOnF = _hasAutoUpdateBeforeLaunchOnF;
            record.HasAutoUpdateAfterLaunchOnF = _hasAutoUpdateAfterLaunchOnF;
            record.OrderSummaryOnF = BuildOrderSummaryForFrame(_releaseFrame);
            record.PhysicsStepsOnF = _physicsStepsOnF;
            record.PhysicsStepsOnFPlus1 = _physicsStepsOnFPlus1;
            record.Step5msSeqOnF = string.Join(";", _step5msSeqOnF);
            record.Step5msSeqOnFPlus1 = string.Join(";", _step5msSeqOnFPlus1);
            record.SimulatedTimeEndOfF = _simTimeEndOfF;
            record.SimulatedTimeEndOfFPlus1 = _simTimeEndOfFPlus1;
            record.ImpactCountDuringCapture = _impactCountDuringCapture;
            record.HasEndedBeforeInterpolation = _hasEndedBeforeInterpolation;

            record.StationaryNoiseFloorMeters = StationaryNoiseFloorMeters;
            record.MovementDetectionThresholdMeters = MovementDetectionThresholdMeters;
            record.FirstPhysicsMoveFrameOffset = _firstPhysicsMoveOffset;
            record.FirstPhysicsMoveMeters = _firstPhysicsMoveMeters;
            record.FirstPhysicsMoveTip = _firstPhysicsMoveTip;
            record.FirstInterpolatedMoveFrameOffset = _firstInterpolatedMoveOffset;
            record.FirstInterpolatedMoveMeters = _firstInterpolatedMoveMeters;
            record.FirstInterpolatedMoveTip = _firstInterpolatedMoveTip;
            record.FirstRenderSubmissionMoveFrameOffset = _firstRenderMoveOffset;
            record.FirstRenderSubmissionMoveMeters = _firstRenderMoveMeters;
            record.FirstRenderSubmissionMoveTip = _firstRenderMoveTip;

            if (_firstInterpolatedMoveOffset >= 0)
            {
                record.InterpolationStatus = "Observed";
            }
            else if (_hasEndedBeforeInterpolation || _impactCountDuringCapture > 0)
            {
                record.InterpolationStatus = "Unobserved_EarlyImpactEnded";
            }
            else
            {
                record.InterpolationStatus = "Unobserved_NoInterpolation";
            }
            record.RenderSubmissionCountOnF = _renderSubmissionsOnF;
            record.GameCameraSubmissionsOnF = _gameCameraSubmissionsOnF;
            record.DuplicateGameSubmissionsOnF = Mathf.Max(0, _gameCameraSubmissionsOnF - 1);
            record.IsStereoEnabled = _isStereoEnabledObserved;

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || _gameCameraSubmissionsOnF <= 0)
            {
                record.DisplayStatus = "Unverified_NoRender";
            }
            else if (!hasIndependentRef)
            {
                record.DisplayStatus = "Unverified_NoAnchors";
            }
            else
            {
                record.DisplayStatus = "Observed";
            }
        }

        private void PopulateRigMotion(D5ShotRecord record)
        {
            Vector3 expectedDirection = GetExpectedWorldDirection(record.MotionState);
            bool isStationary = record.MotionState == D5MotionState.Stationary;

            record.RigFrameBeforeRelease = _rigMotionOnFMinus1.HasSample ? _rigMotionOnFMinus1.Frame : -1;
            record.RigDeltaTimeBeforeReleaseSeconds = _rigMotionOnFMinus1.DeltaTimeSeconds;
            record.RigDisplacementBeforeRelease = _rigMotionOnFMinus1.Displacement;
            record.RigDisplacementBeforeReleaseMeters = _rigMotionOnFMinus1.DisplacementMeters;
            record.RigSpeedBeforeReleaseMps = _rigMotionOnFMinus1.SpeedMps;
            record.RigDirectionBeforeRelease = _rigMotionOnFMinus1.Direction;
            record.MeasuredRigSpeedBeforeReleaseMps = _rigMotionOnFMinus1.SpeedMps;
            record.RigDirectionAngleErrorBeforeReleaseDeg = ComputeDirectionAngleError(
                in _rigMotionOnFMinus1, isStationary, expectedDirection);
            record.IsRigMotionValidBeforeRelease = EvaluateRigMotionValidity(
                in _rigMotionOnFMinus1,
                expectedFrame: _releaseFrame - 1,
                isStationary,
                record.RigDirectionAngleErrorBeforeReleaseDeg);

            record.RigFrameOnF = _rigMotionOnF.HasSample ? _rigMotionOnF.Frame : -1;
            record.RigDeltaTimeOnFSeconds = _rigMotionOnF.DeltaTimeSeconds;
            record.RigDisplacementOnF = _rigMotionOnF.Displacement;
            record.RigDisplacementOnFMeters = _rigMotionOnF.DisplacementMeters;
            record.RigSpeedOnFMps = _rigMotionOnF.SpeedMps;
            record.RigDirectionOnF = _rigMotionOnF.Direction;
            record.RigDirectionAngleErrorOnFDeg = ComputeDirectionAngleError(
                in _rigMotionOnF, isStationary, expectedDirection);
            record.IsRigMotionValidOnF = EvaluateRigMotionValidity(
                in _rigMotionOnF,
                expectedFrame: _releaseFrame,
                isStationary,
                record.RigDirectionAngleErrorOnFDeg);
        }

        private static Vector3 GetExpectedWorldDirection(D5MotionState motion)
        {
            switch (motion)
            {
                case D5MotionState.Forward: return Vector3.forward;
                case D5MotionState.Backward: return Vector3.back;
                case D5MotionState.Left: return Vector3.left;
                case D5MotionState.Right: return Vector3.right;
                default: return Vector3.zero;
            }
        }

        private static float ComputeDirectionAngleError(in RigFrameMotion motion, bool isStationary, Vector3 expectedDirection)
        {
            if (isStationary)
            {
                return 0f;
            }

            if (!motion.HasSample || motion.DisplacementMeters <= 1e-6f || expectedDirection.sqrMagnitude <= 1e-6f)
            {
                return 180f;
            }

            return Vector3.Angle(motion.Direction, expectedDirection);
        }

        private static bool EvaluateRigMotionValidity(
            in RigFrameMotion motion,
            int expectedFrame,
            bool isStationary,
            float directionAngleErrorDeg)
        {
            if (!motion.HasSample || expectedFrame < 0 || motion.Frame != expectedFrame || motion.DeltaTimeSeconds <= 0f)
            {
                return false;
            }

            if (isStationary)
            {
                return motion.DisplacementMeters <= StationaryMaxDisplacementMeters &&
                       motion.SpeedMps <= StationaryMaxSpeedMps;
            }

            return motion.DisplacementMeters > StationaryMaxDisplacementMeters &&
                   Mathf.Abs(motion.SpeedMps - ExpectedWalkSpeedMps) <= WalkSpeedToleranceMps &&
                   directionAngleErrorDeg <= WalkDirectionAngleToleranceDeg;
        }

        private static bool IsFiniteVector3(Vector3 v)
        {
            return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        }

        private int ActiveFrame => _isManualMode ? _manualLogicalFrame : Time.frameCount;

        private double NowMs => (Stopwatch.GetTimestamp() - _originTicks) * 1000.0 / Stopwatch.Frequency;

        private void ResetFrameCountersIfNeeded(int frame)
        {
            if (_currentFrameTracked == frame)
            {
                return;
            }

            _currentFrameTracked = frame;
            _gmUpdateCountThisFrame = 0;
            _weaponStepCountThisFrame = 0;
            _renderContextCountThisFrame = 0;
            _cameraSubmissionCountThisFrame = 0;
            _gameCameraSubmissionCountThisFrame = 0;
        }

        private void HandleBeforeGameManagerUpdate(GameManager manager)
        {
            if (manager != _gameManager)
            {
                return;
            }

            int frame = ActiveFrame;
            ResetFrameCountersIfNeeded(frame);
            _gmUpdateCountThisFrame++;
            BeginRigTickSample(Time.unscaledDeltaTime);

            if (!_isManualMode && _inputAdapter != null)
            {
                _inputAdapter.PrepareFrameBundle();
            }

            if (_isCapturingShot && _releaseFrame >= 0 && frame == _releaseFrame + 1)
            {
                _deltaTimeOnFPlus1 = Time.deltaTime;
                _unscaledDeltaTimeOnFPlus1 = Time.unscaledDeltaTime;
            }

            if (_isCapturingShot)
            {
                RecordEvent(D5TimelineEventKind.GameManagerUpdateEnter, 0, 0f, Vector3.zero, Vector3.zero, 0f, 0, 0f,
                    _inputAdapter != null ? $"seq={_inputAdapter.CurrentSampleSeqId}" : string.Empty);
            }
        }

        private void HandleAfterGameManagerUpdate(GameManager manager)
        {
            if (manager != _gameManager)
            {
                return;
            }

            int frame = ActiveFrame;
            EndRigTickSample(frame);

            if (_isCapturingShot && frame == _releaseFrame)
            {
                _gmUpdateCountOnF = _gmUpdateCountThisFrame;
                _weaponStepCountOnF = _weaponStepCountThisFrame;
                if (_inputAdapter != null)
                {
                    _leftSeqOnF = _inputAdapter.LeftSampleSeqOnFrame;
                    _rightSeqOnF = _inputAdapter.RightSampleSeqOnFrame;
                    _isSampleSeqMatchedOnF = _inputAdapter.LeftReadCountOnFrame == 1
                        && _inputAdapter.RightReadCountOnFrame == 1
                        && _leftSeqOnF == _rightSeqOnF
                        && _leftSeqOnF > 0;
                }
            }

            if (_isCapturingShot)
            {
                RecordEvent(D5TimelineEventKind.GameManagerUpdateExit, 0, 0f, Vector3.zero, Vector3.zero, 0f, 0, 0f, string.Empty);
            }
        }

        private void HandleHandSampleRead(bool isLeft, int sampleSeqId)
        {
            if (!_isCapturingShot)
            {
                return;
            }

            RecordEvent(
                isLeft ? D5TimelineEventKind.InputReadLeft : D5TimelineEventKind.InputReadRight,
                0, 0f, Vector3.zero, Vector3.zero, 0f, 0, 0f, $"seq={sampleSeqId}");
        }

        private void HandleWeaponStepPrepare(ref WeaponFrameInput input, bool isPaused)
        {
            int frame = ActiveFrame;
            ResetFrameCountersIfNeeded(frame);
            _weaponStepCountThisFrame++;

            if (_isCapturingShot)
            {
                RecordEvent(D5TimelineEventKind.WeaponStepPrepare, 0, 0f, Vector3.zero, Vector3.zero, 0f, 0, 0f,
                    $"stepCount={_weaponStepCountThisFrame}");
            }
        }

        private void HandleWeaponArrowFired(ArrowShotResult shot)
        {
            if (!_isCapturingShot)
            {
                return;
            }

            int frame = ActiveFrame;
            _releaseFrame = frame;
            _rigMotionOnFMinus1 = _lastCompletedRigMotion;
            _capturedShotResult = shot;
            _hasCapturedShotResult = true;
            _deltaTimeOnF = _isManualMode ? _deltaTimeOnF : Time.deltaTime;
            _unscaledDeltaTimeOnF = _isManualMode ? _unscaledDeltaTimeOnF : Time.unscaledDeltaTime;
            _gmUpdateCountOnF = _gmUpdateCountThisFrame;
            _weaponStepCountOnF = _weaponStepCountThisFrame;

            if (_isManualMode)
            {
                _isSampleSeqMatchedOnF = true;
            }
            else if (_inputAdapter != null)
            {
                _leftSeqOnF = _inputAdapter.LeftSampleSeqOnFrame;
                _rightSeqOnF = _inputAdapter.RightSampleSeqOnFrame;
                _isSampleSeqMatchedOnF = _inputAdapter.LeftReadCountOnFrame == 1
                    && _inputAdapter.RightReadCountOnFrame == 1
                    && _leftSeqOnF == _rightSeqOnF
                    && _leftSeqOnF > 0;
            }

            RecordEvent(D5TimelineEventKind.WeaponArrowFired, _trackedArrowInstanceId, 0f,
                shot.TipPosition, Vector3.zero, 0f, 0, 0f,
                $"speed={shot.InitialSpeedMetersPerSecond:F4} draw={shot.DrawDistanceMeters:F4}");
        }

        public void SetManualReleaseDeltaTimes(float tickDt, float stepDt, int sampleSeqId)
        {
            _deltaTimeOnF = stepDt;
            _unscaledDeltaTimeOnF = tickDt;
            _leftSeqOnF = sampleSeqId;
            _rightSeqOnF = sampleSeqId;
            _isSampleSeqMatchedOnF = true;
        }

        private void HandleRangeArrowsLaunched(int arrowId, ArrowLaunchParams launchParams)
        {
            if (_isCapturingShot)
            {
                _launchedArrowId = arrowId;
            }
        }

        private void HandleLongbowSetDraw(LongbowVisual bow, float drawMeters)
        {
            int frame = ActiveFrame;
            _longbowAdapter?.NotifySetDraw(bow, drawMeters, frame);
            if (_isCapturingShot && bow == _bow)
            {
                RecordEvent(D5TimelineEventKind.LongbowSetDraw, 0, 0f, Vector3.zero, Vector3.zero, 0f, 0, 0f,
                    $"draw={drawMeters:F5}");
            }
        }

        private void HandleLongbowBeforePlayRelease(LongbowVisual bow)
        {
            if (bow != _bow)
            {
                return;
            }

            int frame = ActiveFrame;
            int seq = _nextSeq + 1;
            double ts = NowMs;
            _longbowAdapter?.CaptureBeforePlayRelease(bow, frame, seq, ts);

            if (_isCapturingShot)
            {
                RecordEvent(D5TimelineEventKind.LongbowBeforePlayRelease, 0, 0f,
                    bow.NockPoint != null ? bow.NockPoint.position : Vector3.zero,
                    Vector3.zero, 0f, 0, 0f, $"draw={bow.DrawMeters:F5}");
            }
        }

        private void HandleLongbowLateUpdate(LongbowVisual bow, bool isAfter)
        {
            if (!_isCapturingShot || bow != _bow)
            {
                return;
            }

            RecordEvent(
                isAfter ? D5TimelineEventKind.LongbowLateUpdateExit : D5TimelineEventKind.LongbowLateUpdateEnter,
                0, 0f, bow.NockPoint != null ? bow.NockPoint.position : Vector3.zero,
                Vector3.zero, 0f, 0, 0f, $"draw={bow.DrawMeters:F5}");
        }

        public void OnExternalRootPoseApplied(ArrowFlightController controller, Vector3 rootWorldPosition, Quaternion rootWorldRotation)
        {
            if (controller != _trackedController)
            {
                return;
            }

            int frame = ActiveFrame;
            Vector3 actualTip = controller.TipPoint != null ? controller.TipPoint.position : controller.VisualRoot.position;
            if (!_hasLaunchEntered)
            {
                if (_isCapturingShot)
                {
                    _hasExternalPoseOnF = true;
                    _externalPoseFrameOnF = frame;
                    _externalPoseTipOnF = actualTip;
                }
                else
                {
                    bool isNockedFrame = _gameManager != null && _gameManager.LastFrame.Weapon.HasArrowNocked;
                    if (isNockedFrame)
                    {
                        _hasNockedFMinus1Sample = true;
                        _lastNockedExternalPoseFrame = frame;
                        _lastNockedExternalPoseTip = actualTip;
                        _lastNockedExternalPoseRootPosition = rootWorldPosition;
                        _lastNockedExternalPoseNockPosition = _trackedVisual != null && _trackedVisual.Nock != null
                            ? _trackedVisual.Nock.position
                            : rootWorldPosition;
                        _lastNockedExternalPoseArrowInstanceId = controller.GetInstanceID();
                        _lastNockedExternalPoseArrowObjectName = controller.gameObject.name;
                        _nockedExternalPoseSampleCountBeforeLaunch++;
                    }
                }
            }

            if (_isCapturingShot)
            {
                RecordEvent(D5TimelineEventKind.ArrowExternalPoseApplied, _trackedArrowInstanceId,
                    controller.SimulatedFlightTime, actualTip, Vector3.zero, 0f, 0, 0f, string.Empty);
            }
        }

        public void OnLaunchEnter(ArrowFlightController controller, in ArrowLaunchParams launchParams)
        {
            if (!_isCapturingShot || controller != _trackedController)
            {
                return;
            }

            _hasLaunchEntered = true;
            _launchTipPosition = launchParams.TipWorldPosition;
            RecordEvent(D5TimelineEventKind.ArrowLaunchEnter, _trackedArrowInstanceId, 0f,
                launchParams.TipWorldPosition, Vector3.zero, 0f, 0, 0f,
                $"speed={launchParams.SpeedMetersPerSecond:F4}");
        }

        public void OnLaunchComplete(ArrowFlightController controller, in ArrowLaunchParams launchParams)
        {
            if (!_isCapturingShot || controller != _trackedController)
            {
                return;
            }

            _hasLaunchCompleted = true;
            _postLaunchActualTip = controller.TipPoint != null ? controller.TipPoint.position : controller.VisualRoot.position;
            _postLaunchRenderMatrixTip = ReadTrackedRenderMatrixTip(out _hasPostLaunchRenderMatrixTip);
            RecordEvent(D5TimelineEventKind.ArrowLaunchComplete, _trackedArrowInstanceId, controller.SimulatedFlightTime,
                _postLaunchActualTip, Vector3.zero,
                Vector3.Distance(_postLaunchActualTip, _launchTipPosition), 0, 0f, string.Empty);
        }

        public void OnAutoUpdateEnter(ArrowFlightController controller, float deltaTime, bool isFlying, bool isManualStepping)
        {
            if (!_isCapturingShot || controller != _trackedController)
            {
                return;
            }

            if (!_isManualMode)
            {
                int frame = ActiveFrame;
                if (_releaseFrame >= 0 && frame == _releaseFrame)
                {
                    if (!_hasLaunchEntered)
                    {
                        _hasAutoUpdateBeforeLaunchOnF = true;
                    }
                    else
                    {
                        _hasAutoUpdateAfterLaunchOnF = true;
                    }
                }
                else if (_releaseFrame < 0 && !isFlying)
                {
                    _hasAutoUpdateBeforeLaunchOnF = true;
                }
            }

            RecordEvent(D5TimelineEventKind.ArrowAutoUpdateEnter, _trackedArrowInstanceId,
                controller.SimulatedFlightTime,
                controller.TipPoint != null ? controller.TipPoint.position : Vector3.zero,
                Vector3.zero, 0f, 0, 0f, $"isFlying={isFlying} manual={isManualStepping}");
        }

        public void OnAutoUpdateExit(ArrowFlightController controller, float deltaTime, bool isFlyingBeforeStep)
        {
            if (!_isCapturingShot || controller != _trackedController)
            {
                return;
            }

            if (_hasLaunchCompleted)
            {
                if (controller.ImpactCount > _impactCountDuringCapture)
                {
                    _impactCountDuringCapture = controller.ImpactCount;
                }
                if (!controller.IsFlying && _firstInterpolatedMoveOffset < 0)
                {
                    _hasEndedBeforeInterpolation = true;
                }
            }

            int frame = ActiveFrame;
            if (_releaseFrame >= 0)
            {
                if (frame == _releaseFrame)
                {
                    _simTimeEndOfF = controller.SimulatedFlightTime;
                }
                else if (frame == _releaseFrame + 1)
                {
                    _simTimeEndOfFPlus1 = controller.SimulatedFlightTime;
                }
            }

            RecordEvent(D5TimelineEventKind.ArrowAutoUpdateExit, _trackedArrowInstanceId,
                controller.SimulatedFlightTime,
                controller.TipPoint != null ? controller.TipPoint.position : Vector3.zero,
                Vector3.zero, 0f, 0, 0f, $"isFlyingBeforeStep={isFlyingBeforeStep}");
        }

        public void OnStepFlightEnter(ArrowFlightController controller, float deltaTime)
        {
            if (!_isCapturingShot || controller != _trackedController)
            {
                return;
            }

            RecordEvent(D5TimelineEventKind.ArrowStepFlightEnter, _trackedArrowInstanceId,
                controller.SimulatedFlightTime, controller.CurrentTipPosition, Vector3.zero, 0f, 0, 0f,
                $"dt={deltaTime:F6}");
        }

        public void OnPhysicsFixedStep(
            ArrowFlightController controller,
            int stepIndex,
            float stepSeconds,
            Vector3 prevTipPosition,
            Vector3 currentTipPosition,
            Vector3 currentVelocity,
            float simulatedTime,
            float remainingAccumulator)
        {
            if (!_isCapturingShot || controller != _trackedController || !_hasLaunchCompleted)
            {
                return;
            }

            int frame = ActiveFrame;
            int offset = _releaseFrame >= 0 ? frame - _releaseFrame : -1;
            float disp = Vector3.Distance(currentTipPosition, _launchTipPosition);
            int stepEventSeq = _nextSeq + 1;
            if (offset == 0)
            {
                _physicsStepsOnF++;
                _simTimeEndOfF = simulatedTime;
                _step5msSeqOnF.Add($"seq{stepEventSeq}:step{stepIndex}@{simulatedTime * 1000f:F2}ms:{disp * 1000f:F3}mm");
            }
            else if (offset == 1)
            {
                _physicsStepsOnFPlus1++;
                _simTimeEndOfFPlus1 = simulatedTime;
                _step5msSeqOnFPlus1.Add($"seq{stepEventSeq}:step{stepIndex}@{simulatedTime * 1000f:F2}ms:{disp * 1000f:F3}mm");
            }

            if (_firstPhysicsMoveOffset < 0 && offset >= 0 && disp > MovementDetectionThresholdMeters)
            {
                _firstPhysicsMoveOffset = offset;
                _firstPhysicsMoveMeters = disp;
                _firstPhysicsMoveTip = currentTipPosition;
            }

            RecordEvent(D5TimelineEventKind.PhysicsStep5ms, _trackedArrowInstanceId,
                simulatedTime, currentTipPosition, Vector3.zero, disp, stepIndex, remainingAccumulator,
                $"v={currentVelocity.magnitude:F3}");
        }

        public void OnInterpolatedPoseApplied(
            ArrowFlightController controller,
            Vector3 interpolatedTipPosition,
            Vector3 interpolatedForward,
            float alpha,
            float simulatedTime)
        {
            if (!_isCapturingShot || controller != _trackedController || !_hasLaunchCompleted)
            {
                return;
            }

            int frame = ActiveFrame;
            int offset = _releaseFrame >= 0 ? frame - _releaseFrame : -1;
            Vector3 actualTip = controller.TipPoint != null ? controller.TipPoint.position : interpolatedTipPosition;
            float disp = Vector3.Distance(actualTip, _launchTipPosition);

            if (_firstInterpolatedMoveOffset < 0 && offset >= 0 && disp > MovementDetectionThresholdMeters)
            {
                _firstInterpolatedMoveOffset = offset;
                _firstInterpolatedMoveMeters = disp;
                _firstInterpolatedMoveTip = actualTip;
            }

            RecordEvent(D5TimelineEventKind.ArrowInterpolatedPoseApplied, _trackedArrowInstanceId,
                simulatedTime, actualTip, Vector3.zero, disp, 0, alpha,
                $"interpTipDisp={Vector3.Distance(interpolatedTipPosition, _launchTipPosition):F6}");
        }

        public void OnStepFlightExit(ArrowFlightController controller, float deltaTime)
        {
            if (!_isCapturingShot || controller != _trackedController)
            {
                return;
            }

            if (_hasLaunchCompleted)
            {
                if (controller.ImpactCount > _impactCountDuringCapture)
                {
                    _impactCountDuringCapture = controller.ImpactCount;
                }
                if (!controller.IsFlying && _firstInterpolatedMoveOffset < 0)
                {
                    _hasEndedBeforeInterpolation = true;
                }
            }

            int frame = ActiveFrame;
            if (_releaseFrame >= 0)
            {
                if (frame == _releaseFrame)
                {
                    _simTimeEndOfF = controller.SimulatedFlightTime;
                }
                else if (frame == _releaseFrame + 1)
                {
                    _simTimeEndOfFPlus1 = controller.SimulatedFlightTime;
                }
            }

            RecordEvent(D5TimelineEventKind.ArrowStepFlightExit, _trackedArrowInstanceId,
                controller.SimulatedFlightTime,
                controller.TipPoint != null ? controller.TipPoint.position : Vector3.zero,
                Vector3.zero, 0f, 0, 0f, string.Empty);
        }

        private void HandleBeginContextRendering(ScriptableRenderContext context, List<Camera> cameras)
        {
            _totalRenderContextSubmissions++;
            int frame = ActiveFrame;
            ResetFrameCountersIfNeeded(frame);
            _renderContextCountThisFrame++;
            if (_isCapturingShot)
            {
                RecordEvent(D5TimelineEventKind.RenderContextBegin, _trackedArrowInstanceId,
                    _trackedController != null ? _trackedController.SimulatedFlightTime : 0f,
                    Vector3.zero, Vector3.zero, 0f, 0, 0f,
                    $"cameras={cameras.Count} ctxIdx={_renderContextCountThisFrame}");
            }
        }

        private void HandleBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == null)
            {
                return;
            }

            int frame = ActiveFrame;
            ResetFrameCountersIfNeeded(frame);
            _cameraSubmissionCountThisFrame++;
            bool isMainGameCamera = camera == _mainCamera || (camera.cameraType == CameraType.Game && camera.CompareTag("MainCamera"));
            if (camera.cameraType == CameraType.Game)
            {
                _gameCameraSubmissionCountThisFrame++;
            }

            if (isMainGameCamera)
            {
                _totalMainCameraSubmissions++;
            }

            Vector3 renderMatrixTip = ReadTrackedRenderMatrixTip(out bool hasRenderTip);

            if (_isMeasuringNoise && isMainGameCamera && hasRenderTip)
            {
                if (_hasPrevNoiseSample)
                {
                    float delta = Vector3.Distance(renderMatrixTip, _prevNoiseRenderTip);
                    if (delta > _noiseMaxDeltaMeters)
                    {
                        _noiseMaxDeltaMeters = delta;
                    }
                }

                _prevNoiseRenderTip = renderMatrixTip;
                _hasPrevNoiseSample = true;
                _noiseSampleCount++;
            }

            if (!_isCapturingShot)
            {
                return;
            }

            if (camera.stereoEnabled)
            {
                _isStereoEnabledObserved = true;
            }

            int offset = _releaseFrame >= 0 ? frame - _releaseFrame : -1;
            if (offset == 0)
            {
                _renderSubmissionsOnF++;
                if (camera.cameraType == CameraType.Game)
                {
                    _gameCameraSubmissionsOnF++;
                }
            }

            float renderDisp = 0f;
            if (_hasLaunchCompleted && isMainGameCamera && hasRenderTip)
            {
                Vector3 renderOriginTip = _hasPostLaunchRenderMatrixTip ? _postLaunchRenderMatrixTip : _launchTipPosition;
                renderDisp = Vector3.Distance(renderMatrixTip, renderOriginTip);
                if (_firstRenderMoveOffset < 0 && offset >= 0 && renderDisp > MovementDetectionThresholdMeters)
                {
                    _firstRenderMoveOffset = offset;
                    _firstRenderMoveMeters = renderDisp;
                    _firstRenderMoveTip = renderMatrixTip;
                }
            }

            RecordEvent(
                D5TimelineEventKind.CameraRenderBegin,
                _trackedArrowInstanceId,
                _trackedController != null ? _trackedController.SimulatedFlightTime : 0f,
                _trackedController != null && _trackedController.TipPoint != null ? _trackedController.TipPoint.position : Vector3.zero,
                renderMatrixTip,
                renderDisp,
                0,
                0f,
                isMainGameCamera ? "MainGameCamera" : camera.cameraType.ToString(),
                camera);
        }

        private void HandleEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (!_isCapturingShot || camera == null)
            {
                return;
            }

            RecordEvent(
                D5TimelineEventKind.CameraRenderEnd,
                _trackedArrowInstanceId,
                _trackedController != null ? _trackedController.SimulatedFlightTime : 0f,
                Vector3.zero,
                Vector3.zero,
                0f,
                0,
                0f,
                string.Empty,
                camera);
        }

        private void HandleEndContextRendering(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (!_isCapturingShot)
            {
                return;
            }

            RecordEvent(D5TimelineEventKind.RenderContextEnd, _trackedArrowInstanceId,
                _trackedController != null ? _trackedController.SimulatedFlightTime : 0f,
                Vector3.zero, Vector3.zero, 0f, 0, 0f, string.Empty);
        }

        private Vector3 ReadTrackedRenderMatrixTip(out bool hasValid)
        {
            if (_hasTrackedRenderer && _trackedRenderer != null)
            {
                hasValid = true;
                return _trackedRenderer.localToWorldMatrix.MultiplyPoint3x4(_tipInRendererLocal);
            }

            if (_trackedController != null && _trackedController.TipPoint != null)
            {
                hasValid = true;
                return _trackedController.TipPoint.position;
            }

            hasValid = false;
            return Vector3.zero;
        }

        private void RecordEvent(
            D5TimelineEventKind kind,
            int arrowInstanceId,
            float simulatedFlightTime,
            Vector3 tipWorldPosition,
            Vector3 renderMatrixTipPosition,
            float displacementMeters,
            int stepIndex,
            float alpha,
            string note,
            Camera camera = null)
        {
            _events.Add(new D5TimelineEvent
            {
                Seq = ++_nextSeq,
                TimestampMs = NowMs,
                FrameCount = ActiveFrame,
                DeltaTime = Time.deltaTime,
                UnscaledDeltaTime = Time.unscaledDeltaTime,
                Kind = kind,
                ArrowInstanceId = arrowInstanceId,
                SimulatedFlightTime = simulatedFlightTime,
                TipWorldPosition = tipWorldPosition,
                RenderMatrixTipPosition = renderMatrixTipPosition,
                DisplacementMeters = displacementMeters,
                StepIndex = stepIndex,
                Alpha = alpha,
                CameraName = camera != null ? camera.name : string.Empty,
                CameraType = camera != null ? camera.cameraType : CameraType.Game,
                IsStereoEnabled = camera != null && camera.stereoEnabled,
                StereoTargetEye = camera != null ? camera.stereoTargetEye : StereoTargetEyeMask.None,
                SubmissionIndexInFrame = camera != null ? _cameraSubmissionCountThisFrame : 0,
                Note = note
            });
        }

        private string BuildOrderSummaryForFrame(int frame)
        {
            if (frame < 0)
            {
                return "NoReleaseFrame";
            }

            _orderBuilder.Clear();
            bool hasBeforeLaunchAuto = false;
            bool hasAfterLaunchAuto = false;
            bool hasSeenLaunch = false;

            for (int i = 0; i < _events.Count; i++)
            {
                D5TimelineEvent ev = _events[i];
                if (ev.FrameCount != frame)
                {
                    continue;
                }

                if (ev.Kind == D5TimelineEventKind.ArrowLaunchEnter)
                {
                    hasSeenLaunch = true;
                }
                else if (ev.Kind == D5TimelineEventKind.ArrowAutoUpdateEnter && !_isManualMode)
                {
                    if (!hasSeenLaunch)
                    {
                        hasBeforeLaunchAuto = true;
                    }
                    else
                    {
                        hasAfterLaunchAuto = true;
                    }
                }

                if (_orderBuilder.Length > 0)
                {
                    _orderBuilder.Append(" -> ");
                }

                _orderBuilder.Append(ev.Kind);
                if (ev.Kind == D5TimelineEventKind.PhysicsStep5ms)
                {
                    _orderBuilder.Append('#').Append(ev.StepIndex);
                }
                else if (ev.Kind == D5TimelineEventKind.CameraRenderBegin)
                {
                    _orderBuilder.Append('(').Append(ev.CameraName).Append(')');
                }
            }

            _hasAutoUpdateBeforeLaunchOnF = hasBeforeLaunchAuto;
            _hasAutoUpdateAfterLaunchOnF = hasAfterLaunchAuto;
            return _orderBuilder.ToString();
        }
    }
}

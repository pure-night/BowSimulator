using System;
using UnityEngine;

namespace BowSimulator.Weapons
{
    public sealed class WeaponExecutionSession
    {
        private WeaponProfile _profile;
        private readonly BowInteractionConfig _config;
        private readonly IWeaponLoadingProcedure _loadingProcedure;
        private readonly IWeaponFireSignal _fireSignal;
        private readonly IWeaponObstacleQuery _obstacleQuery;
        private readonly PersonalDrawSettings _personalDrawSettings;

        private readonly GripInputDetector[] _gripDetectors = new GripInputDetector[2];
        private readonly HandTrackingMonitor[] _trackingMonitors = new HandTrackingMonitor[2];
        private readonly GhostControllerTracker[] _ghostTrackers = new GhostControllerTracker[2];
        private readonly HandState[] _handStates = new HandState[2];
        private readonly Vector3[] _prevVirtualHandPositions = new Vector3[2];
        private readonly Quaternion[] _prevVirtualHandRotations = { Quaternion.identity, Quaternion.identity };
        internal const float RemoteGrabSeconds = 0.18f;
        private readonly float[] _remoteTravel = new float[2];
        private readonly bool[] _hasTrackedOrigin = new bool[2];
        private readonly bool[] _hasPrevVirtualHand = new bool[2];
        private readonly Vector3[] _lastDisplayedHandPositions = new Vector3[2];
        private readonly Quaternion[] _lastDisplayedHandRotations = { Quaternion.identity, Quaternion.identity };
        private readonly bool[] _hasLastDisplayedPose = new bool[2];
        private readonly bool[] _wasHandLocked = new bool[2];
        private readonly TrackingState[] _prevTrackingStates = new TrackingState[2];

        private readonly BowAlignmentSolver _alignmentSolver = new BowAlignmentSolver();
        private readonly WallBlockTracker _wallBlockTracker = new WallBlockTracker();
        private readonly SafetyLockController _safetyLockController = new SafetyLockController();
        private readonly HandSide[] _activeHandsBuffer = new HandSide[2];

        private bool _isStringAligned;
        private bool _retrieveArmed;
        private bool _requiresRetrieveRearmAfterBlend;
        private float _renockCooldownRemaining;
        private bool _hasTriggeredMaxDrawHaptic;

        private Vector3 _lastVisibleGripPos;
        private Quaternion _lastVisibleBowRot = Quaternion.identity;
        private float _lastVisibleDrawDist;
        private Vector3 _lastVisibleNockPos;
        private bool _hasVisibleBowPose;
        private bool _isShutdownStopped;
        private Delegate _cachedOnArrowFiredKey;
        private Delegate[] _cachedOnArrowFiredList;

        public event Action<ArrowShotResult> OnArrowFired;

        public bool IsShutdownStopped => _isShutdownStopped;
        public WeaponProfile Profile => _profile;
        public BowInteractionConfig Config => _config;
        public PersonalDrawSettings PersonalDrawSettings => _personalDrawSettings;
        public IWeaponLoadingProcedure LoadingProcedure => _loadingProcedure;
        public IWeaponFireSignal FireSignal => _fireSignal;
        public bool CanStartTeleport => !TryGetStringHand(out _) && !_loadingProcedure.HasLoadedProjectile && !_safetyLockController.HasAnyGlobalOrHandLock && !_safetyLockController.IsWeaponLocked;
        public bool CanRemoveWornQuiver => !TryGetStringHand(out _) && !_loadingProcedure.HasLoadedProjectile && !_safetyLockController.IsWeaponLocked;
        public bool CanMountHeldBow => TryGetBowHand(out _) && !TryGetStringHand(out _) && !_loadingProcedure.HasLoadedProjectile;

        public WeaponExecutionSession(
            WeaponProfile profile,
            BowInteractionConfig config,
            IWeaponLoadingProcedure loadingProcedure = null,
            IWeaponFireSignal fireSignal = null,
            IWeaponObstacleQuery obstacleQuery = null,
            int initialPersonalMaxDrawCm = BowInteractionConfig.DefaultPersonalMaxDrawCm,
            GripMode leftGripMode = GripMode.Hold,
            GripMode rightGripMode = GripMode.Hold)
        {
            _profile = profile != null ? profile : WeaponProfile.CreateDefaultLongbow();
            _config = config != null ? config : BowInteractionConfig.CreateDefault();
            _loadingProcedure = loadingProcedure ?? new LongbowLoadingProcedure();
            _fireSignal = fireSignal ?? new StringReleaseFireSignal();
            _obstacleQuery = obstacleQuery ?? new NullWeaponObstacleQuery();
            _personalDrawSettings = new PersonalDrawSettings(initialPersonalMaxDrawCm);

            _gripDetectors[0] = new GripInputDetector(leftGripMode);
            _gripDetectors[1] = new GripInputDetector(rightGripMode);
            _trackingMonitors[0] = new HandTrackingMonitor();
            _trackingMonitors[1] = new HandTrackingMonitor();
            _ghostTrackers[0] = new GhostControllerTracker();
            _ghostTrackers[1] = new GhostControllerTracker();
            _handStates[0] = HandState.Empty;
            _handStates[1] = HandState.Empty;
        }

        /// <summary>
        /// 종료 T0 차단: 진행 중인 OnArrowFired 후속 구독자, 진행 스택 후속 쓰기, 후속 Step 및 설정 쓰기를 즉시 차단한다.
        /// 같은 Runtime 내부 종료 소유자(WeaponManager·WeaponControllerBehaviour)에서만 호출한다.
        /// </summary>
        internal void StopForShutdown()
        {
            if (_isShutdownStopped)
            {
                return;
            }

            _isShutdownStopped = true;
            OnArrowFired = null;
            _cachedOnArrowFiredKey = null;
            _cachedOnArrowFiredList = null;
        }

        public void SetWeaponProfile(WeaponProfile profile)
        {
            if (_isShutdownStopped) return;
            if (profile != null)
            {
                _profile = profile;
            }
        }

        public void SetHandGripMode(HandSide hand, GripMode mode)
        {
            if (_isShutdownStopped) return;
            _gripDetectors[(int)hand].SetConfiguredMode(mode);
        }

        public GripMode GetConfiguredGripMode(HandSide hand)
        {
            return _gripDetectors[(int)hand].ConfiguredMode;
        }

        public GripMode GetActiveGripMode(HandSide hand)
        {
            return _gripDetectors[(int)hand].ActiveMode;
        }

        public HandState GetHandState(HandSide hand)
        {
            return _handStates[(int)hand];
        }

        public bool TrySetPersonalMaxDrawCm(int centimeters)
        {
            if (_isShutdownStopped) return false;
            return _personalDrawSettings.TrySetMaxDrawCm(centimeters, _loadingProcedure.HasLoadedProjectile);
        }

        public void ResetSession()
        {
            if (_isShutdownStopped) return;
            _loadingProcedure.Reset();
            _fireSignal.ClearUnconsumedSignal();
            _alignmentSolver.Reset();
            _wallBlockTracker.Reset();
            _safetyLockController.Reset();
            _personalDrawSettings.ApplyPendingIfAny();

            for (int i = 0; i < 2; i++)
            {
                GripMode configured = _gripDetectors[i].ConfiguredMode;
                _gripDetectors[i] = new GripInputDetector(configured);
                _trackingMonitors[i] = new HandTrackingMonitor();
                _ghostTrackers[i].Reset();
                _handStates[i] = HandState.Empty;
                _remoteTravel[i] = 0f;
                _hasTrackedOrigin[i] = _hasPrevVirtualHand[i] = false;
                _hasLastDisplayedPose[i] = false;
                _lastDisplayedHandPositions[i] = Vector3.zero;
                _lastDisplayedHandRotations[i] = Quaternion.identity;
                _wasHandLocked[i] = false;
                _prevTrackingStates[i] = TrackingState.Normal;
            }

            _isStringAligned = false;
            _retrieveArmed = false;
            _requiresRetrieveRearmAfterBlend = false;
            _renockCooldownRemaining = 0f;
            _hasTriggeredMaxDrawHaptic = false;
            _hasVisibleBowPose = false;
        }

        public IFrameMotion Motion { get; set; }
        public bool IsHandPaused(HandSide side) => _safetyLockController.IsHandLocked(side);

        private void AdvanceRig(ref WeaponFrameInput input, bool isPaused)
        {
            if (_isShutdownStopped) return;
            IFrameMotion motion = Motion;
            if (motion == null) return;
            var delta = motion.Move(in input, isPaused);
            if (_isShutdownStopped) return;
            if (!isPaused && delta.HasMotion)
            {
                delta.Apply(ref input.LeftHand);
                delta.Apply(ref input.RightHand);
                input.HeadCenterPosition = delta.Point(input.HeadCenterPosition);
                input.HeadRotation = delta.Rotation * input.HeadRotation;
                for (int i = 0; i < 2; i++)
                {
                    _trackingMonitors[i].MoveWithRig(in delta);
                    if (_hasPrevVirtualHand[i])
                    {
                        _prevVirtualHandPositions[i] = delta.Point(_prevVirtualHandPositions[i]);
                        _prevVirtualHandRotations[i] = delta.Rotation * _prevVirtualHandRotations[i];
                    }

                    if (_hasLastDisplayedPose[i])
                    {
                        _lastDisplayedHandPositions[i] = delta.Point(_lastDisplayedHandPositions[i]);
                        _lastDisplayedHandRotations[i] = delta.Rotation * _lastDisplayedHandRotations[i];
                    }
                }
                if (_hasVisibleBowPose)
                {
                    _lastVisibleGripPos = delta.Point(_lastVisibleGripPos);
                    _lastVisibleNockPos = delta.Point(_lastVisibleNockPos);
                    _lastVisibleBowRot = delta.Rotation * _lastVisibleBowRot;
                }
                _alignmentSolver.MoveWithRig(in delta);
            }
            if (_isShutdownStopped) return;
            motion.PrepareHands(ref input, isPaused);
        }

        public void ResetHandOrigins()
        {
            if (_isShutdownStopped) return;
            for (int i = 0; i < 2; ++i)
            {
                _hasTrackedOrigin[i] = false;
                _hasPrevVirtualHand[i] = false;
                _prevVirtualHandPositions[i] = Vector3.zero;
            }
        }

        private void CheckHandOrigin(int index, in HandFrameInput hand, in WeaponFrameInput frame)
        {
            if (!hand.IsConnected || !hand.HasValidRotation || !hand.HasValidButtons ||
                (!hand.HasValidPosition && !hand.HasEstimatedPosition))
            {
                _hasTrackedOrigin[index] = _hasPrevVirtualHand[index] = false;
                return;
            }

            // Estimates before the first tracked sample cannot establish a sweep origin.
            if (_hasTrackedOrigin[index]) return;
            _trackingMonitors[index].RebasePosition(hand.Position, frame.HeadCenterPosition, frame.HeadRotation);
            _prevVirtualHandPositions[index] = hand.Position;
            _hasPrevVirtualHand[index] = false;
            _hasTrackedOrigin[index] = hand.HasValidPosition;
        }

        public WeaponFrameOutput Step(in WeaponFrameInput source)
        {
            if (_isShutdownStopped) return default;
            var input = source;
            float dt = Mathf.Max(0f, input.DeltaTime);
            WeaponActionEvent events = WeaponActionEvent.CreateEmpty();
            ArrowShotResult shotResult = default;

            if (_renockCooldownRemaining > 0f)
            {
                _renockCooldownRemaining = Mathf.Max(0f, _renockCooldownRemaining - dt);
            }

            bool hasBowInHand = TryGetBowHand(out HandSide bowHand);
            bool hasStringHand = TryGetStringHand(out HandSide stringHand);
            int activeHandCount = _loadingProcedure.GetActiveHands(
                hasBowInHand,
                bowHand,
                hasStringHand,
                stringHand,
                _activeHandsBuffer);

            bool isLeftActiveLoaded = IsHandInBuffer(HandSide.Left, activeHandCount);
            bool isRightActiveLoaded = IsHandInBuffer(HandSide.Right, activeHandCount);

            // Stage 1: Connection & tracking update (§1.4 #1, §6.3)
            CheckHandOrigin(0, in input.LeftHand, in input);
            CheckHandOrigin(1, in input.RightHand, in input);
            _trackingMonitors[0].Update(
                in input.LeftHand,
                input.HeadCenterPosition,
                input.HeadRotation,
                isLeftActiveLoaded,
                dt,
                _config);
            _trackingMonitors[1].Update(
                in input.RightHand,
                input.HeadCenterPosition,
                input.HeadRotation,
                isRightActiveLoaded,
                dt,
                _config);

            _gripDetectors[0].Update(
                input.LeftHand.GripValue,
                _trackingMonitors[0].IsHardLost,
                _config.GripPressThreshold,
                _config.GripReleaseThreshold);
            _gripDetectors[1].Update(
                input.RightHand.GripValue,
                _trackingMonitors[1].IsHardLost,
                _config.GripPressThreshold,
                _config.GripReleaseThreshold);

            bool hasBowResumedFromFullLoss = hasBowInHand
                && _prevTrackingStates[(int)bowHand] == TrackingState.FullLoss
                && _trackingMonitors[(int)bowHand].State == TrackingState.Normal;
            if (hasBowResumedFromFullLoss && !_safetyLockController.IsWeaponLocked && !_loadingProcedure.HasLoadedProjectile)
            {
                // Unloaded bow resuming from FullLoss starts immediately at its rebased pose without sweeping from pre-loss pose.
                _alignmentSolver.Reset();
            }

            bool bowTrackingRecovered = hasBowInHand
                && _prevTrackingStates[(int)bowHand] == TrackingState.BriefOcclusion
                && _trackingMonitors[(int)bowHand].State == TrackingState.Normal;
            bool stringTrackingRecovered = hasStringHand
                && _prevTrackingStates[(int)stringHand] == TrackingState.BriefOcclusion
                && _trackingMonitors[(int)stringHand].State == TrackingState.Normal;
            if ((bowTrackingRecovered || stringTrackingRecovered) && _hasVisibleBowPose && !_safetyLockController.IsWeaponLocked)
            {
                _alignmentSolver.StartFullPoseRecoveryBlend(_config.TrackingRecoveryBlendSeconds);
            }

            _prevTrackingStates[0] = _trackingMonitors[0].State;
            _prevTrackingStates[1] = _trackingMonitors[1].State;

            SafetyLockCause allLockCauses = SafetyLockController.ComputeAllCauses(
                input.IsSettingsMenuOpen,
                input.IsHeadsetWorn,
                input.IsHeadsetTrackingValid,
                input.IsSystemOverlayActive,
                _trackingMonitors[0].State,
                _trackingMonitors[1].State);

            // Stage 2: Safety lock start & release (§1.4 #2, §6.5, §6.6)
            HandlePreLockStringAndEmbeddedStates(allLockCauses, ref events);

            hasBowInHand = TryGetBowHand(out bowHand);
            hasStringHand = TryGetStringHand(out stringHand);
            activeHandCount = _loadingProcedure.GetActiveHands(
                hasBowInHand,
                bowHand,
                hasStringHand,
                stringHand,
                _activeHandsBuffer);

            Vector3 fallbackBowPos = hasBowInHand ? _trackingMonitors[(int)bowHand].ResolvedPosition : Vector3.zero;
            Quaternion fallbackBowRot = hasBowInHand ? _trackingMonitors[(int)bowHand].ResolvedRotation : Quaternion.identity;
            Vector3 currentVisibleGrip = _hasVisibleBowPose ? _lastVisibleGripPos : fallbackBowPos;
            Quaternion currentVisibleRot = _hasVisibleBowPose ? _lastVisibleBowRot : fallbackBowRot;
            float currentVisibleDraw = _hasVisibleBowPose ? _lastVisibleDrawDist : 0f;
            Vector3 currentVisibleNock = _hasVisibleBowPose
                ? _lastVisibleNockPos
                : (hasStringHand ? _trackingMonitors[(int)stringHand].ResolvedPosition : fallbackBowPos);

            Vector3 actualLeftPos = input.LeftHand.HasValidPosition
                ? input.LeftHand.Position
                : _trackingMonitors[0].ResolvedPosition;
            Vector3 actualRightPos = input.RightHand.HasValidPosition
                ? input.RightHand.Position
                : _trackingMonitors[1].ResolvedPosition;

            _safetyLockController.Update(
                allLockCauses,
                _loadingProcedure.HasLoadedProjectile,
                bowHand,
                _activeHandsBuffer,
                activeHandCount,
                currentVisibleGrip,
                currentVisibleRot,
                currentVisibleDraw,
                currentVisibleNock,
                actualLeftPos,
                actualRightPos,
                dt,
                _config,
                out bool didWeaponLockStart,
                out bool didWeaponLockRelease);

            if (didWeaponLockStart)
            {
                _fireSignal.ClearUnconsumedSignal();
                _retrieveArmed = false;
            }

            if (didWeaponLockRelease)
            {
                _alignmentSolver.SetCurrentVisiblePose(_lastVisibleGripPos, _lastVisibleBowRot, _lastVisibleDrawDist);
                _alignmentSolver.StartFullPoseRecoveryBlend(_config.LockReleaseBlendSeconds);
                _requiresRetrieveRearmAfterBlend = true;
                _retrieveArmed = false;
                _fireSignal.ClearUnconsumedSignal();
            }

            // Inputs during active weapon lock (§6.6)
            if (_safetyLockController.IsWeaponLocked)
            {
                HandleLockedWeaponInputs(hasBowInHand, bowHand, hasStringHand, stringHand, ref events);
            }

            // Lock release transition for non-loaded hands (§6.6, S2, S3)
            HandleNonLoadedLockEndTransitions(ref events);

            // H3: WaitingForNewPress -> Empty once button is released and hand is unlocked
            for (int i = 0; i < 2; i++)
            {
                HandSide side = (HandSide)i;
                if (_handStates[i] == HandState.WaitingForNewPress
                    && !_safetyLockController.IsHandLocked(side)
                    && !_safetyLockController.IsWeaponLocked
                    && !_gripDetectors[i].IsWaitingForNewPress)
                {
                    _handStates[i] = HandState.Empty;
                }
            }

            // Stage 3: Locomotion pause flag (§1.4 #3, §6.5)
            events.ShouldPauseLocomotion = _safetyLockController.HasAnyGlobalOrHandLock
                || _safetyLockController.IsWeaponLocked;
            if (Motion != null)
            {
                AdvanceRig(ref input, events.ShouldPauseLocomotion);
                if (_isShutdownStopped) return default;
            }
            events.HasLeftTargetPulse = input.LeftHand.HasTargetPulse;
            events.HasRightTargetPulse = input.RightHand.HasTargetPulse;
            for (int i = 0; i < 2; i++)
                _remoteTravel[i] = _handStates[i] == HandState.Empty ? 0f : Mathf.Max(0f, _remoteTravel[i] - dt);

            // Stage 4: Two-hand alignment, draw calculation & wall blocking (§1.4 #4, §2.5, §3.4)
            hasBowInHand = TryGetBowHand(out bowHand);
            hasStringHand = TryGetStringHand(out stringHand);
            float maxDrawMeters = _personalDrawSettings.ComputeWeaponMaxDrawMeters(_profile);

            BowAlignmentSnapshot unobstructedSnapshot = default;
            BowAlignmentSnapshot finalSnapshot = default;

            if (_safetyLockController.IsWeaponLocked && hasBowInHand)
            {
                bool usesRestAxis = _loadingProcedure.UsesTwoHandAlignmentWhenLoaded
                    && _loadingProcedure.CurrentNockSide != NockSide.None;
                finalSnapshot = BowAlignmentSolver.BuildSnapshot(
                    _safetyLockController.FrozenGripPosition,
                    _safetyLockController.FrozenBowRotation,
                    _safetyLockController.FrozenDrawDistanceMeters,
                    _safetyLockController.FrozenDrawDistanceMeters,
                    maxDrawMeters,
                    _loadingProcedure.CurrentNockSide,
                    usesRestAxis,
                    _profile,
                    false,
                    false);
                unobstructedSnapshot = finalSnapshot;
            }
            else if (hasBowInHand && _safetyLockController.IsHandFrozenByNonMenuCause(bowHand) && _hasVisibleBowPose)
            {
                bool shouldUseRestAxis = _loadingProcedure.UsesTwoHandAlignmentWhenLoaded
                    && _loadingProcedure.CurrentNockSide != NockSide.None;
                finalSnapshot = BowAlignmentSolver.BuildSnapshot(
                    _lastVisibleGripPos,
                    _lastVisibleBowRot,
                    _lastVisibleDrawDist,
                    _lastVisibleDrawDist,
                    maxDrawMeters,
                    _loadingProcedure.CurrentNockSide,
                    shouldUseRestAxis,
                    _profile,
                    false,
                    false);
                unobstructedSnapshot = finalSnapshot;
            }
            else if (hasBowInHand)
            {
                EvaluateBowAlignmentAndWallBlock(
                    bowHand,
                    hasStringHand,
                    stringHand,
                    maxDrawMeters,
                    dt,
                    ref events,
                    out unobstructedSnapshot,
                    out finalSnapshot);
            }
            else
            {
                _wallBlockTracker.Reset();
                _isStringAligned = false;
                _hasTriggeredMaxDrawHaptic = false;
                _hasVisibleBowPose = false;
            }

            if (hasBowInHand)
            {
                _lastVisibleGripPos = finalSnapshot.GripPosition;
                _lastVisibleBowRot = finalSnapshot.BowRotation;
                _lastVisibleDrawDist = finalSnapshot.DrawDistanceMeters;
                _lastVisibleNockPos = finalSnapshot.NockPosition;
                _hasVisibleBowPose = true;
            }

            bool isLeftPullingEmbedded = _handStates[0] == HandState.HoldingEmbeddedArrow;
            bool isRightPullingEmbedded = _handStates[1] == HandState.HoldingEmbeddedArrow;

            // Stage 5: Release input & firing (§1.4 #5, §2.3, §3.7)
            HandleReleaseAndFiring(
                in input,
                in finalSnapshot,
                ref events,
                ref shotResult);
            if (_isShutdownStopped) return default;

            // Stage 6: Retrieve, grab & nock (§1.4 #6, §2.3, §2.4, §3.2, §3.3)
            HandleRetrieveGrabAndNock(
                in input,
                in unobstructedSnapshot,
                maxDrawMeters,
                ref events,
                ref finalSnapshot);
            if (_isShutdownStopped) return default;

            // Stage 7: Teleport eligibility (§1.4 #7, §6.2, R0-D3)
            hasStringHand = TryGetStringHand(out stringHand);
            bool isTeleportStartRequested = input.LeftHand.IsTeleportStartRequested || input.RightHand.IsTeleportStartRequested;
            if (isTeleportStartRequested)
            {
                if (hasStringHand || _loadingProcedure.HasLoadedProjectile)
                {
                    events.HasTeleportRejected = true;
                }
                else if (!_safetyLockController.HasAnyGlobalOrHandLock && !_safetyLockController.IsWeaponLocked)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        bool isPullingEmbedded = i == 0 ? isLeftPullingEmbedded : isRightPullingEmbedded;
                        if (_handStates[i] == HandState.HoldingEmbeddedArrow
                            || (isPullingEmbedded && _handStates[i] == HandState.HoldingArrow))
                        {
                            ForceHandEmptyOrWaitingForNewPress((HandSide)i);
                        }
                    }
                }
            }

            // Refresh visible bow pose if grab/nock/handoff/drop changed state during Stages 5-6
            hasBowInHand = TryGetBowHand(out bowHand);
            hasStringHand = TryGetStringHand(out stringHand);
            if (hasBowInHand && !_safetyLockController.IsWeaponLocked && (events.HasArrowNocked || events.HasBowHandedOff || !_hasVisibleBowPose))
            {
                Vector3 resolvedBowPos = _trackingMonitors[(int)bowHand].ResolvedPosition;
                Vector3 prevBowPos = _hasPrevVirtualHand[(int)bowHand]
                    ? _prevVirtualHandPositions[(int)bowHand]
                    : resolvedBowPos;
                Vector3 gPos = _obstacleQuery.ResolveHandPosition(
                    bowHand,
                    prevBowPos,
                    resolvedBowPos,
                    _config.HandColliderRadiusMeters);
                Quaternion gRot = _trackingMonitors[(int)bowHand].ResolvedRotation;
                float drawDist = 0f;
                if (hasStringHand)
                {
                    drawDist = BowAlignmentSolver.ComputeNockedTargetDrawDistance(
                        gPos,
                        gRot,
                        _trackingMonitors[(int)stringHand].ResolvedPosition,
                        maxDrawMeters,
                        _profile);
                }
                else if (_loadingProcedure.IsTensionLatched)
                {
                    drawDist = maxDrawMeters;
                }

                bool usesRestAxis = _loadingProcedure.UsesTwoHandAlignmentWhenLoaded
                    && _loadingProcedure.CurrentNockSide != NockSide.None;
                finalSnapshot = BowAlignmentSolver.BuildSnapshot(
                    gPos,
                    gRot,
                    drawDist,
                    drawDist,
                    maxDrawMeters,
                    _loadingProcedure.CurrentNockSide,
                    usesRestAxis,
                    _profile,
                    _alignmentSolver.IsBlendingRotation,
                    _alignmentSolver.IsBlendingPosition);
                _alignmentSolver.SetCurrentVisiblePose(gPos, gRot, drawDist);
                _lastVisibleGripPos = finalSnapshot.GripPosition;
                _lastVisibleBowRot = finalSnapshot.BowRotation;
                _lastVisibleDrawDist = finalSnapshot.DrawDistanceMeters;
                _lastVisibleNockPos = finalSnapshot.NockPosition;
                _hasVisibleBowPose = true;
            }
            else if (!hasBowInHand)
            {
                _hasVisibleBowPose = false;
            }

            // Record lock state for next frame's end-of-lock edge detection
            _wasHandLocked[0] = _safetyLockController.IsHandLocked(HandSide.Left);
            _wasHandLocked[1] = _safetyLockController.IsHandLocked(HandSide.Right);

            // Build final frame output
            HandVisualState leftVisual = BuildHandVisualState(
                HandSide.Left,
                in input.LeftHand,
                hasBowInHand,
                bowHand,
                hasStringHand,
                stringHand,
                in finalSnapshot,
                dt);
            HandVisualState rightVisual = BuildHandVisualState(
                HandSide.Right,
                in input.RightHand,
                hasBowInHand,
                bowHand,
                hasStringHand,
                stringHand,
                in finalSnapshot,
                dt);

            WeaponVisualPose weaponVisual = BuildWeaponVisualPose(
                hasBowInHand,
                bowHand,
                hasStringHand,
                stringHand,
                in finalSnapshot);

            return new WeaponFrameOutput
            {
                LeftHand = leftVisual,
                RightHand = rightVisual,
                Weapon = weaponVisual,
                Shot = shotResult,
                Events = events
            };
        }

        private void HandlePreLockStringAndEmbeddedStates(SafetyLockCause allLockCauses, ref WeaponActionEvent events)
        {
            for (int i = 0; i < 2; i++)
            {
                HandSide side = (HandSide)i;
                SafetyLockCause handMask = SafetyLockCause.SettingsMenu | SafetyLockCause.HeadsetOrSystem;
                handMask |= side == HandSide.Left
                    ? SafetyLockCause.LeftHandFullLoss
                    : SafetyLockCause.RightHandFullLoss;

                if (_handStates[i] == HandState.HoldingEmbeddedArrow && (allLockCauses & handMask) != SafetyLockCause.None)
                {
                    ForceHandEmptyOrWaitingForNewPress(side);
                }

                if (_handStates[i] == HandState.HoldingString)
                {
                    SafetyLockCause stringMask = handMask;
                    if (TryGetBowHand(out HandSide bowHand))
                    {
                        stringMask |= bowHand == HandSide.Left
                            ? SafetyLockCause.LeftHandFullLoss
                            : SafetyLockCause.RightHandFullLoss;
                    }

                    if ((allLockCauses & stringMask) != SafetyLockCause.None)
                    {
                        ForceHandEmptyOrWaitingForNewPress(side);
                        if (_isStringAligned)
                        {
                            _isStringAligned = false;
                            _alignmentSolver.StartAlignmentBlend(_config.AlignmentBlendSeconds);
                        }

                        events.HasStringReleasedEmpty = true;
                        events.StringReturnDurationSeconds = _config.StringReturnCancelSeconds;
                    }
                }
            }
        }

        private void HandleLockedWeaponInputs(
            bool hasBowInHand,
            HandSide bowHand,
            bool hasStringHand,
            HandSide stringHand,
            ref WeaponActionEvent events)
        {
            _fireSignal.ClearUnconsumedSignal();

            bool bowReleased = hasBowInHand && _gripDetectors[(int)bowHand].IsReleaseRequested();
            bool stringReleased = hasStringHand
                && _loadingProcedure.DoesStringHandReleaseCancelOnLock
                && _gripDetectors[(int)stringHand].IsReleaseRequested();

            if (bowReleased)
            {
                ForceHandEmptyOrWaitingForNewPress(bowHand);

                if (hasStringHand)
                {
                    ForceHandEmptyOrWaitingForNewPress(stringHand);
                }

                bool hadProjectile = _loadingProcedure.HasLoadedProjectile;
                _loadingProcedure.OnCancelled();
                _safetyLockController.ClearWeaponLockOnCancel();
                _wallBlockTracker.Reset();
                _personalDrawSettings.ApplyPendingIfAny();
                _isStringAligned = false;
                _hasTriggeredMaxDrawHaptic = false;

                events.HasAimCancelled = true;
                events.HasDroppedBow = true;
                events.BowDropVelocity = Vector3.zero;
                if (hadProjectile)
                {
                    events.HasDroppedArrow = true;
                    events.ArrowDropVelocity = Vector3.zero;
                }

                events.StringReturnDurationSeconds = _config.StringReturnCancelSeconds;
                return;
            }

            if (stringReleased)
            {
                ForceHandEmptyOrWaitingForNewPress(stringHand);

                _loadingProcedure.OnCancelled();
                _safetyLockController.ClearWeaponLockOnCancel();
                _wallBlockTracker.Reset();
                _personalDrawSettings.ApplyPendingIfAny();
                _isStringAligned = false;
                _hasTriggeredMaxDrawHaptic = false;

                // §6.6: Immediately clear 10cm/0.2s realignment and blend bow back to bow hand in 0.1s.
                _alignmentSolver.SetCurrentVisiblePose(_lastVisibleGripPos, _lastVisibleBowRot, 0f);
                _alignmentSolver.StartFullPoseRecoveryBlend(_config.LockReleaseBlendSeconds);

                events.HasAimCancelled = true;
                events.HasDroppedArrow = true;
                events.ArrowDropVelocity = Vector3.zero;
                events.StringReturnDurationSeconds = _config.StringReturnCancelSeconds;
            }
        }

        private void HandleNonLoadedLockEndTransitions(ref WeaponActionEvent events)
        {
            for (int i = 0; i < 2; i++)
            {
                HandSide side = (HandSide)i;
                bool isLockedNow = _safetyLockController.IsHandLocked(side);
                if (!_wasHandLocked[i] || isLockedNow)
                {
                    continue;
                }

                if (_safetyLockController.IsWeaponLocked && IsHandActiveForWeapon(side))
                {
                    continue;
                }

                HandState state = _handStates[i];
                if (state == HandState.HoldingBow || state == HandState.HoldingQuiver || state == HandState.HoldingArrow)
                {
                    if (_gripDetectors[i].ActiveMode == GripMode.Hold && !_gripDetectors[i].IsPressed)
                    {
                        _handStates[i] = HandState.Empty;
                        _gripDetectors[i].ClearLockedGrabMode();

                        if (state == HandState.HoldingBow)
                        {
                            events.HasDroppedBow = true;
                            events.BowDropVelocity = Vector3.zero;
                            _loadingProcedure.OnCancelled();
                        }
                        else if (state == HandState.HoldingQuiver)
                        {
                            events.HasDroppedQuiver = true;
                            events.QuiverDropVelocity = Vector3.zero;
                        }
                        else if (state == HandState.HoldingArrow)
                        {
                            events.HasDroppedArrow = true;
                            events.ArrowDropVelocity = Vector3.zero;
                        }
                    }
                }
                else if ((state == HandState.Empty || state == HandState.WaitingForNewPress) && _gripDetectors[i].IsPressed)
                {
                    _handStates[i] = HandState.WaitingForNewPress;
                    _gripDetectors[i].ForceWaitingForNewPress();
                }
            }
        }

        private void EvaluateBowAlignmentAndWallBlock(
            HandSide bowHand,
            bool hasStringHand,
            HandSide stringHand,
            float maxDrawMeters,
            float dt,
            ref WeaponActionEvent events,
            out BowAlignmentSnapshot unobstructedSnapshot,
            out BowAlignmentSnapshot finalSnapshot)
        {
            Vector3 bowHandPos = _trackingMonitors[(int)bowHand].ResolvedPosition;
            Quaternion bowHandRot = _trackingMonitors[(int)bowHand].ResolvedRotation;
            Vector3 stringHandPos = hasStringHand ? _trackingMonitors[(int)stringHand].ResolvedPosition : bowHandPos;

            Quaternion targetRot = bowHandRot;
            float targetDraw = 0f;
            bool usesRestAxis = _loadingProcedure.HasLoadedProjectile
                && _loadingProcedure.UsesTwoHandAlignmentWhenLoaded
                && _loadingProcedure.CurrentNockSide != NockSide.None;

            bool allowTwoHandAlign = _profile.UsesTwoHandAlignment
                && (!_loadingProcedure.HasLoadedProjectile || _loadingProcedure.UsesTwoHandAlignmentWhenLoaded);

            if (_loadingProcedure.IsTensionLatched && !hasStringHand)
            {
                targetRot = bowHandRot;
                targetDraw = maxDrawMeters;
                _isStringAligned = false;
            }
            else if (hasStringHand)
            {
                if (!allowTwoHandAlign)
                {
                    _isStringAligned = false;
                    targetRot = bowHandRot;
                    targetDraw = BowAlignmentSolver.ComputeNockedTargetDrawDistance(
                        bowHandPos,
                        bowHandRot,
                        stringHandPos,
                        maxDrawMeters,
                        _profile);
                }
                else if (!_isStringAligned)
                {
                    targetDraw = BowAlignmentSolver.ComputeNockedTargetDrawDistance(
                        bowHandPos,
                        bowHandRot,
                        stringHandPos,
                        maxDrawMeters,
                        _profile);
                    float ratio = maxDrawMeters > 1e-5f ? targetDraw / maxDrawMeters : 0f;

                    if (ratio >= BowInteractionConfig.FixedMinDrawRatio)
                    {
                        _isStringAligned = true;
                        _retrieveArmed = false;
                        _alignmentSolver.StartAlignmentBlend(_config.AlignmentBlendSeconds);
                        _alignmentSolver.ComputeAlignedTargetPose(
                            bowHandPos,
                            bowHandRot,
                            stringHandPos,
                            maxDrawMeters,
                            _profile,
                            _config,
                            out targetRot,
                            out targetDraw);
                    }
                    else
                    {
                        targetRot = bowHandRot;
                    }
                }
                else
                {
                    _alignmentSolver.ComputeAlignedTargetPose(
                        bowHandPos,
                        bowHandRot,
                        stringHandPos,
                        maxDrawMeters,
                        _profile,
                        _config,
                        out targetRot,
                        out targetDraw);
                    float ratio = maxDrawMeters > 1e-5f ? targetDraw / maxDrawMeters : 0f;

                    if (ratio < BowInteractionConfig.FixedMinDrawRatio)
                    {
                        _isStringAligned = false;
                        _requiresRetrieveRearmAfterBlend = true;
                        _retrieveArmed = false;
                        float handDraw = BowAlignmentSolver.ComputeTwoHandDrawDistance(bowHandPos, stringHandPos, _profile);
                        if (handDraw > targetDraw + 1e-5f)
                            _alignmentSolver.BeginReturnToWrist(_config.AlignmentBlendSeconds, targetDraw);
                        else
                            _alignmentSolver.StartAlignmentBlend(_config.AlignmentBlendSeconds);
                        targetRot = bowHandRot;
                        targetDraw = BowAlignmentSolver.ComputeNockedTargetDrawDistance(
                            bowHandPos,
                            bowHandRot,
                            stringHandPos,
                            maxDrawMeters,
                            _profile);
                    }
                }
            }
            else
            {
                _isStringAligned = false;
                targetRot = bowHandRot;
                targetDraw = 0f;
            }

            // Wall Block Step 1: Unobstructed pose
            unobstructedSnapshot = _alignmentSolver.EvaluateFrame(
                bowHandPos,
                targetRot,
                targetDraw,
                maxDrawMeters,
                _loadingProcedure.CurrentNockSide,
                usesRestAxis,
                dt,
                _profile);

            // Wall Block Step 2: Clamp virtual hand positions against obstacles
            Vector3 prevBowPos = _hasPrevVirtualHand[(int)bowHand]
                ? _prevVirtualHandPositions[(int)bowHand]
                : unobstructedSnapshot.GripPosition;
            Vector3 stoppedBowPos = _obstacleQuery.ResolveHandPosition(
                bowHand,
                prevBowPos,
                unobstructedSnapshot.GripPosition,
                _config.HandColliderRadiusMeters);

            Vector3 stoppedStringPos = stringHandPos;
            bool isStringHandStopped = false;
            if (hasStringHand)
            {
                Vector3 prevStrPos = _hasPrevVirtualHand[(int)stringHand]
                    ? _prevVirtualHandPositions[(int)stringHand]
                    : stringHandPos;
                stoppedStringPos = _obstacleQuery.ResolveHandPosition(
                    stringHand,
                    prevStrPos,
                    stringHandPos,
                    _config.HandColliderRadiusMeters);
                isStringHandStopped = (stoppedStringPos - stringHandPos).sqrMagnitude > 1e-10f;
            }

            bool isBowHandStopped = (stoppedBowPos - unobstructedSnapshot.GripPosition).sqrMagnitude > 1e-10f;

            Quaternion preLimbBowRot = unobstructedSnapshot.BowRotation;
            float preLimbDraw = unobstructedSnapshot.DrawDistanceMeters;

            if ((isBowHandStopped || isStringHandStopped) && hasStringHand)
            {
                if (_isStringAligned && allowTwoHandAlign)
                {
                    _alignmentSolver.ComputeAlignedTargetPose(
                        stoppedBowPos,
                        bowHandRot,
                        stoppedStringPos,
                        maxDrawMeters,
                        _profile,
                        _config,
                        out preLimbBowRot,
                        out preLimbDraw);
                }
                else
                {
                    preLimbBowRot = targetRot;
                    preLimbDraw = BowAlignmentSolver.ComputeNockedTargetDrawDistance(
                        stoppedBowPos,
                        bowHandRot,
                        stoppedStringPos,
                        maxDrawMeters,
                        _profile);
                }
                _alignmentSolver.ApplyCurrentAlignment(ref preLimbBowRot, ref preLimbDraw);
            }

            // Wall Block Step 3: Clamp bow rotation against limb/arrow collisions
            Quaternion finalBowRot = _obstacleQuery.ResolveBowRotation(
                stoppedBowPos,
                preLimbBowRot,
                _hasVisibleBowPose ? _lastVisibleBowRot : bowHandRot,
                preLimbDraw,
                _loadingProcedure.HasLoadedProjectile && !usesRestAxis
                    ? NockSide.Center : _loadingProcedure.CurrentNockSide,
                _profile);

            finalSnapshot = BowAlignmentSolver.BuildSnapshot(
                stoppedBowPos,
                finalBowRot,
                preLimbDraw,
                unobstructedSnapshot.TargetDrawDistanceMeters,
                maxDrawMeters,
                _loadingProcedure.CurrentNockSide,
                usesRestAxis,
                _profile,
                unobstructedSnapshot.IsBlendingRotation,
                unobstructedSnapshot.IsBlendingPosition);

            _loadingProcedure.UpdateTensionState(finalSnapshot.DrawRatio, hasStringHand);
            if (hasStringHand && _loadingProcedure.HasLoadedProjectile &&
                (_handStates[(int)stringHand] == HandState.ArrowNocked || _handStates[(int)stringHand] == HandState.Drawing))
            {
                _handStates[(int)stringHand] = finalSnapshot.DrawRatio >= BowInteractionConfig.FixedMinDrawRatio
                    ? HandState.Drawing : HandState.ArrowNocked;
            }

            // Wall Block Step 4: Obstacle offset & tip check
            bool isBlocked = _wallBlockTracker.Update(
                _loadingProcedure.HasLoadedProjectile,
                unobstructedSnapshot.GripPosition,
                finalSnapshot.GripPosition,
                unobstructedSnapshot.NockPosition,
                finalSnapshot.NockPosition,
                finalSnapshot.RestPosition,
                finalSnapshot.ArrowTipPosition,
                finalSnapshot.ArrowDirection,
                _obstacleQuery,
                _config);

            if (isBlocked)
            {
                _requiresRetrieveRearmAfterBlend = true;
                _retrieveArmed = false;
            }

            // §6.9 Max draw haptic trigger with 0.95 reset hysteresis
            if (hasStringHand)
            {
                if (finalSnapshot.DrawRatio >= 1.0f - 1e-4f && !_hasTriggeredMaxDrawHaptic)
                {
                    events.HasReachedMaxDraw = true;
                    _hasTriggeredMaxDrawHaptic = true;
                }
                else if (finalSnapshot.DrawRatio < _config.MaxDrawHapticResetRatio)
                {
                    _hasTriggeredMaxDrawHaptic = false;
                }
            }
            else
            {
                _hasTriggeredMaxDrawHaptic = false;
            }
        }

        private void HandleReleaseAndFiring(
            in WeaponFrameInput input,
            in BowAlignmentSnapshot finalSnapshot,
            ref WeaponActionEvent events,
            ref ArrowShotResult shotResult)
        {
            bool leftRelease = !_safetyLockController.IsHandLocked(HandSide.Left)
                && !_safetyLockController.IsWeaponLocked
                && _gripDetectors[0].IsReleaseRequested();
            bool rightRelease = !_safetyLockController.IsHandLocked(HandSide.Right)
                && !_safetyLockController.IsWeaponLocked
                && _gripDetectors[1].IsReleaseRequested();

            bool hasBowInHand = TryGetBowHand(out HandSide bowHand);
            bool hasStringHand = TryGetStringHand(out HandSide stringHand);

            // §2.3 Simultaneous: opposite hand bow handoff + original bow hand release -> handoff wins
            if (hasBowInHand && !_loadingProcedure.HasLoadedProjectile && !hasStringHand)
            {
                bool bowHandReleased = bowHand == HandSide.Left ? leftRelease : rightRelease;
                HandSide otherHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                if (bowHandReleased
                    && !_safetyLockController.IsHandLocked(otherHand)
                    && _handStates[(int)otherHand] == HandState.Empty
                    && _gripDetectors[(int)otherHand].IsGrabRequested())
                {
                    HandFrameInput otherInput = otherHand == HandSide.Left ? input.LeftHand : input.RightHand;
                    if (GrabTargetSelector.TrySelectBestCandidate(
                        _trackingMonitors[(int)otherHand].ResolvedPosition,
                        otherInput.GrabCandidates,
                        allowBowHandoff: true,
                        allowStringGrab: false,
                        allowWornQuiverRemove: true,
                        _config,
                        out GrabCandidate candidate,
                        out _)
                        && candidate.Kind == GrabCandidateKind.OppositeBowGrip)
                    {
                        TransferBowToHand(bowHand, otherHand, candidate.TargetId, ref events);
                        leftRelease = false;
                        rightRelease = false;
                        hasBowInHand = TryGetBowHand(out bowHand);
                    }
                }
            }

            // Loaded weapon release / fire decision (§3.7)
            if (!_safetyLockController.IsWeaponLocked && _loadingProcedure.HasLoadedProjectile)
            {
                bool bowHandReleased = hasBowInHand && (bowHand == HandSide.Left ? leftRelease : rightRelease);
                bool stringHandReleased = hasStringHand && (stringHand == HandSide.Left ? leftRelease : rightRelease);

                WeaponFireSignalContext signalCtx = new WeaponFireSignalContext(
                    stringHandReleased,
                    bowHandReleased,
                    input.ExternalFireSignal,
                    false);
                bool fireRequested = _fireSignal.EvaluateFireRequest(in signalCtx);

                if (bowHandReleased)
                {
                    // §3.7 Priority 2 (H7): Bow released first or same frame -> no fire, bow & arrow drop speed 0.
                    _handStates[(int)bowHand] = HandState.Empty;
                    _gripDetectors[(int)bowHand].ClearLockedGrabMode();
                    _gripDetectors[(int)bowHand].ConsumeNewPress();
                    if (hasStringHand)
                    {
                        ForceHandEmptyOrWaitingForNewPress(stringHand);
                    }

                    _loadingProcedure.OnCancelled();
                    _wallBlockTracker.Reset();
                    _personalDrawSettings.ApplyPendingIfAny();
                    _isStringAligned = false;
                    _hasTriggeredMaxDrawHaptic = false;

                    events.HasAimCancelled = true;
                    events.HasDroppedBow = true;
                    events.BowDropVelocity = Vector3.zero;
                    events.HasDroppedArrow = true;
                    events.ArrowDropVelocity = Vector3.zero;
                    events.StringReturnDurationSeconds = _config.StringReturnCancelSeconds;

                    if (bowHand == HandSide.Left)
                    {
                        leftRelease = false;
                    }
                    else
                    {
                        rightRelease = false;
                    }

                    if (hasStringHand)
                    {
                        if (stringHand == HandSide.Left)
                        {
                            leftRelease = false;
                        }
                        else
                        {
                            rightRelease = false;
                        }
                    }
                }
                else if ((fireRequested || stringHandReleased) && _wallBlockTracker.IsBlocked)
                {
                    // §3.7 Priority 3 (H20): Wall blocked -> no fire, arrow drops speed 0, bow stays.
                    if (hasStringHand)
                    {
                        _handStates[(int)stringHand] = HandState.Empty;
                        _gripDetectors[(int)stringHand].ClearLockedGrabMode();
                        _gripDetectors[(int)stringHand].ConsumeNewPress();
                    }

                    _loadingProcedure.OnCancelled();
                    _wallBlockTracker.Reset();
                    _personalDrawSettings.ApplyPendingIfAny();
                    if (_isStringAligned)
                    {
                        _isStringAligned = false;
                        _alignmentSolver.StartAlignmentBlend(_config.AlignmentBlendSeconds);
                    }

                    _hasTriggeredMaxDrawHaptic = false;

                    events.HasAimCancelled = true;
                    events.HasDroppedArrow = true;
                    events.ArrowDropVelocity = Vector3.zero;
                    events.StringReturnDurationSeconds = _config.StringReturnCancelSeconds;

                    if (hasStringHand)
                    {
                        if (stringHand == HandSide.Left)
                        {
                            leftRelease = false;
                        }
                        else
                        {
                            rightRelease = false;
                        }
                    }
                }
                else if (fireRequested && _loadingProcedure.CanFireNow(finalSnapshot.DrawRatio, _wallBlockTracker.IsBlocked))
                {
                    // §3.7 Priority 5 (H19): Fire on this exact frame (0ms delay)!
                    float energy = _profile.EvaluateEnergyJoules(finalSnapshot.DrawRatio);
                    float speed = _profile.EvaluateInitialSpeedMetersPerSecond(finalSnapshot.DrawRatio);
                    shotResult = new ArrowShotResult
                    {
                        HasShot = true,
                        TipPosition = finalSnapshot.ArrowTipPosition,
                        NockPosition = finalSnapshot.NockPosition,
                        Direction = finalSnapshot.ArrowDirection,
                        InitialSpeedMetersPerSecond = speed,
                        EnergyJoules = energy,
                        ArrowMassKg = _profile.ArrowMassKg,
                        DrawRatio = finalSnapshot.DrawRatio,
                        DrawDistanceMeters = finalSnapshot.DrawDistanceMeters,
                        NockSide = _loadingProcedure.CurrentNockSide,
                        ShooterBowHand = bowHand,
                        ShotTime = input.CurrentTime,
                        WeaponId = _profile.WeaponId
                    };

                    if (hasStringHand)
                    {
                        _handStates[(int)stringHand] = HandState.Empty;
                        _gripDetectors[(int)stringHand].ClearLockedGrabMode();
                        _gripDetectors[(int)stringHand].ConsumeNewPress();
                    }

                    _loadingProcedure.OnFired();
                    _wallBlockTracker.Reset();
                    _personalDrawSettings.ApplyPendingIfAny();
                    if (_isStringAligned)
                    {
                        _isStringAligned = false;
                        _alignmentSolver.StartAlignmentBlend(_config.AlignmentBlendSeconds);
                    }

                    _hasTriggeredMaxDrawHaptic = false;
                    events.StringReturnDurationSeconds = _config.StringReturnFireSeconds;

                    InvokeArrowFired(shotResult);
                    if (_isShutdownStopped)
                    {
                        return;
                    }

                    if (hasStringHand)
                    {
                        if (stringHand == HandSide.Left)
                        {
                            leftRelease = false;
                        }
                        else
                        {
                            rightRelease = false;
                        }
                    }
                }
                else if (stringHandReleased)
                {
                    // §3.7 Priority 4 (H17): Draw < 5% -> no fire, arrow drops speed 0.
                    _handStates[(int)stringHand] = HandState.Empty;
                    _gripDetectors[(int)stringHand].ClearLockedGrabMode();
                    _gripDetectors[(int)stringHand].ConsumeNewPress();
                    _loadingProcedure.OnCancelled();
                    _wallBlockTracker.Reset();
                    _personalDrawSettings.ApplyPendingIfAny();
                    if (_isStringAligned)
                    {
                        _isStringAligned = false;
                        _alignmentSolver.StartAlignmentBlend(_config.AlignmentBlendSeconds);
                    }

                    _hasTriggeredMaxDrawHaptic = false;

                    events.HasAimCancelled = true;
                    events.HasDroppedArrow = true;
                    events.ArrowDropVelocity = Vector3.zero;
                    events.StringReturnDurationSeconds = _config.StringReturnCancelSeconds;

                    if (stringHand == HandSide.Left)
                    {
                        leftRelease = false;
                    }
                    else
                    {
                        rightRelease = false;
                    }
                }
            }
            else if (input.ExternalFireSignal)
            {
                // F2-4: External fire signal without loaded projectile is discarded, never queued.
                _fireSignal.ClearUnconsumedSignal();
            }

            // Remaining non-loaded releases (H4, H6, H8, H9, H10, H12, H13, H14, H22, H23)
            for (int i = 0; i < 2; i++)
            {
                HandSide side = (HandSide)i;
                if (_safetyLockController.IsHandLocked(side) || _safetyLockController.IsWeaponLocked)
                {
                    continue;
                }

                HandFrameInput handInput = side == HandSide.Left ? input.LeftHand : input.RightHand;
                bool released = side == HandSide.Left ? leftRelease : rightRelease;
                HandState state = _handStates[i];

                if (state == HandState.HoldingEmbeddedArrow)
                {
                    if (handInput.EmbeddedArrowLateralDeviationMeters > _config.EmbeddedArrowMaxLateralDeviationMeters)
                    {
                        ForceHandEmptyOrWaitingForNewPress(side);
                    }
                    else if (handInput.IsEmbeddedArrowPullCompleted)
                    {
                        _handStates[i] = HandState.HoldingArrow;
                    }
                    else if (released)
                    {
                        _handStates[i] = HandState.Empty;
                        _gripDetectors[i].ClearLockedGrabMode();
                        _gripDetectors[i].ConsumeNewPress();
                    }

                    continue;
                }

                if (!released)
                {
                    continue;
                }

                switch (state)
                {
                    case HandState.HoldingBow:
                    {
                        HandSide otherHand = side == HandSide.Left ? HandSide.Right : HandSide.Left;
                        if (_handStates[(int)otherHand] == HandState.HoldingString)
                        {
                            // H6: Bow drops even in mount zone, string releases, string hand -> WaitingForNewPress.
                            _handStates[i] = HandState.Empty;
                            _gripDetectors[i].ClearLockedGrabMode();
                            _gripDetectors[i].ConsumeNewPress();
                            ForceHandEmptyOrWaitingForNewPress(otherHand);
                            _loadingProcedure.OnCancelled();
                            _isStringAligned = false;
                            _hasTriggeredMaxDrawHaptic = false;

                            events.HasDroppedBow = true;
                            events.BowDropVelocity = Vector3.zero;
                            events.HasStringReleasedEmpty = true;
                            events.StringReturnDurationSeconds = _config.StringReturnCancelSeconds;
                        }
                        else if (handInput.IsInEmptyMountSlot)
                        {
                            _handStates[i] = HandState.Empty;
                            _gripDetectors[i].ClearLockedGrabMode();
                            _gripDetectors[i].ConsumeNewPress();
                            _loadingProcedure.OnCancelled();
                            events.MountedBowSlotId = handInput.MountSlotId;
                        }
                        else if (handInput.IsInOccupiedMountSlot
                            && _gripDetectors[i].ActiveMode == GripMode.Toggle)
                        {
                            // H22: Toggle hand in occupied slot rejects release and stays in hand.
                            _gripDetectors[i].ConsumeNewPress();
                            events.HasToggleOccupiedMountRejected = true;
                        }
                        else
                        {
                            // H4: Drop bow (including Hold in occupied slot, N2).
                            _handStates[i] = HandState.Empty;
                            _gripDetectors[i].ClearLockedGrabMode();
                            _gripDetectors[i].ConsumeNewPress();
                            _loadingProcedure.OnCancelled();
                            events.HasDroppedBow = true;
                            events.BowDropVelocity = ClampDropVelocity(handInput.Velocity);
                        }

                        break;
                    }
                    case HandState.HoldingQuiver:
                    {
                        if (handInput.IsInEmptyMountSlot)
                        {
                            _handStates[i] = HandState.Empty;
                            _gripDetectors[i].ClearLockedGrabMode();
                            _gripDetectors[i].ConsumeNewPress();
                            events.MountedQuiverSlotId = handInput.MountSlotId;
                        }
                        else if (handInput.IsInOccupiedMountSlot
                            && _gripDetectors[i].ActiveMode == GripMode.Toggle)
                        {
                            // H22: Toggle hand in occupied slot rejects release.
                            _gripDetectors[i].ConsumeNewPress();
                            events.HasToggleOccupiedMountRejected = true;
                        }
                        else
                        {
                            // H8: Drop quiver (including Hold in occupied slot, N2).
                            _handStates[i] = HandState.Empty;
                            _gripDetectors[i].ClearLockedGrabMode();
                            _gripDetectors[i].ConsumeNewPress();
                            events.HasDroppedQuiver = true;
                            events.QuiverDropVelocity = ClampDropVelocity(handInput.Velocity);
                        }

                        break;
                    }
                    case HandState.HoldingArrow:
                    {
                        _handStates[i] = HandState.Empty;
                        _gripDetectors[i].ClearLockedGrabMode();
                        _gripDetectors[i].ConsumeNewPress();
                        if (handInput.IsInWornQuiverEntrance)
                        {
                            // H9
                            events.HasStoredArrowInQuiver = true;
                        }
                        else
                        {
                            // H10
                            events.HasDroppedArrow = true;
                            events.ArrowDropVelocity = ClampDropVelocity(handInput.Velocity);
                        }

                        break;
                    }
                    case HandState.HoldingString:
                    {
                        // H14: Empty string release (or F2-2 unlatched release)
                        _handStates[i] = HandState.Empty;
                        _gripDetectors[i].ClearLockedGrabMode();
                        _gripDetectors[i].ConsumeNewPress();
                        _loadingProcedure.UpdateTensionState(0f, false);
                        if (_isStringAligned)
                        {
                            _isStringAligned = false;
                            _alignmentSolver.StartAlignmentBlend(_config.AlignmentBlendSeconds);
                        }

                        _hasTriggeredMaxDrawHaptic = false;
                        events.HasStringReleasedEmpty = true;
                        events.StringReturnDurationSeconds = _config.StringReturnCancelSeconds;
                        break;
                    }
                }
            }
        }

        private void HandleRetrieveGrabAndNock(
            in WeaponFrameInput input,
            in BowAlignmentSnapshot unobstructedSnapshot,
            float maxDrawMeters,
            ref WeaponActionEvent events,
            ref BowAlignmentSnapshot finalSnapshot)
        {
            // 1. Arrow Retrieve (H18, §3.3)
            if (!_safetyLockController.IsWeaponLocked
                && _loadingProcedure.CanRetrieveProjectile
                && TryGetBowHand(out HandSide bowHand)
                && TryGetStringHand(out HandSide stringHand)
                && _handStates[(int)stringHand] == HandState.ArrowNocked)
            {
                bool suppressed = _wallBlockTracker.IsBlocked
                    || _trackingMonitors[(int)bowHand].IsOccludedOrRecovering
                    || _trackingMonitors[(int)stringHand].IsOccludedOrRecovering
                    || _alignmentSolver.IsAnyBlendActive;

                if (!suppressed)
                {
                    BowAlignmentSolver.MeasureRetrieveOffsets(
                        unobstructedSnapshot.GripPosition,
                        _trackingMonitors[(int)bowHand].ResolvedRotation,
                        _trackingMonitors[(int)stringHand].ResolvedPosition,
                        _profile,
                        out float forwardMeters,
                        out float sideMeters,
                        out float upDownMeters);

                    if (_requiresRetrieveRearmAfterBlend)
                    {
                        if (BowAlignmentSolver.IsWithinRetrieveRearm(forwardMeters, sideMeters, upDownMeters, _config))
                        {
                            _requiresRetrieveRearmAfterBlend = false;
                            _retrieveArmed = true;
                        }
                    }

                    if (_retrieveArmed
                        && BowAlignmentSolver.ShouldTriggerRetrieve(forwardMeters, sideMeters, upDownMeters, _config))
                    {
                        _handStates[(int)stringHand] = HandState.HoldingArrow;
                        _loadingProcedure.OnRetrieved();
                        _wallBlockTracker.Reset();
                        _personalDrawSettings.ApplyPendingIfAny();
                        _renockCooldownRemaining = _config.RetrieveRenockCooldownSeconds;
                        _hasTriggeredMaxDrawHaptic = false;
                        events.HasArrowRetrieved = true;
                    }
                }
            }

            // 2. Grab requests (H1, H2, H5 + simultaneous tie-breaker)
            bool hasBowNow = TryGetBowHand(out HandSide currentBowHand);
            bool hasStringNow = TryGetStringHand(out _);
            bool isTeleportStartRequested = input.LeftHand.IsTeleportStartRequested || input.RightHand.IsTeleportStartRequested;
            bool isAnyTeleportAiming = !isTeleportStartRequested
                && (input.LeftHand.IsTeleportAiming || input.RightHand.IsTeleportAiming);

            bool leftWantsGrab = !_safetyLockController.IsHandLocked(HandSide.Left)
                && !_safetyLockController.IsWeaponLocked
                && _handStates[0] == HandState.Empty
                && _gripDetectors[0].IsGrabRequested();
            bool rightWantsGrab = !_safetyLockController.IsHandLocked(HandSide.Right)
                && !_safetyLockController.IsWeaponLocked
                && _handStates[1] == HandState.Empty
                && _gripDetectors[1].IsGrabRequested();

            bool hasLeftCand = false;
            GrabCandidate leftCand = default;
            float leftDist = float.MaxValue;
            if (leftWantsGrab)
            {
                hasLeftCand = GrabTargetSelector.TrySelectBestCandidate(
                    _trackingMonitors[0].ResolvedPosition,
                    input.LeftHand.GrabCandidates,
                    allowBowHandoff: hasBowNow && currentBowHand == HandSide.Right && !_loadingProcedure.HasLoadedProjectile,
                    allowStringGrab: hasBowNow && currentBowHand == HandSide.Right && !isAnyTeleportAiming,
                    allowWornQuiverRemove: !hasStringNow && !_loadingProcedure.HasLoadedProjectile,
                    _config,
                    out leftCand,
                    out leftDist);
            }

            bool hasRightCand = false;
            GrabCandidate rightCand = default;
            float rightDist = float.MaxValue;
            if (rightWantsGrab)
            {
                hasRightCand = GrabTargetSelector.TrySelectBestCandidate(
                    _trackingMonitors[1].ResolvedPosition,
                    input.RightHand.GrabCandidates,
                    allowBowHandoff: hasBowNow && currentBowHand == HandSide.Left && !_loadingProcedure.HasLoadedProjectile,
                    allowStringGrab: hasBowNow && currentBowHand == HandSide.Left && !isAnyTeleportAiming,
                    allowWornQuiverRemove: !hasStringNow && !_loadingProcedure.HasLoadedProjectile,
                    _config,
                    out rightCand,
                    out rightDist);
            }

            // Direct contact (including handoff, string and quiver) always wins.
            bool leftRemote = leftWantsGrab && !hasLeftCand && input.LeftHand.RemoteTarget.HasValue;
            bool rightRemote = rightWantsGrab && !hasRightCand && input.RightHand.RemoteTarget.HasValue;
            if (leftRemote)
            {
                leftCand = input.LeftHand.RemoteTarget.Value;
                leftDist = Vector3.Distance(input.LeftHand.Position, leftCand.CenterPosition);
                hasLeftCand = true;
            }
            if (rightRemote)
            {
                rightCand = input.RightHand.RemoteTarget.Value;
                rightDist = Vector3.Distance(input.RightHand.Position, rightCand.CenterPosition);
                hasRightCand = true;
            }

            if (hasLeftCand && hasRightCand
                && leftCand.Kind == rightCand.Kind
                && leftCand.TargetId == rightCand.TargetId)
            {
                float diff = Mathf.Abs(leftDist - rightDist);
                if (leftRemote != rightRemote ? leftRemote :
                    diff <= _config.SimultaneousGrabTieToleranceMeters || rightDist < leftDist)
                {
                    hasLeftCand = false;
                    _handStates[0] = HandState.WaitingForNewPress;
                    _gripDetectors[0].ForceWaitingForNewPress();
                }
                else
                {
                    hasRightCand = false;
                    _handStates[1] = HandState.WaitingForNewPress;
                    _gripDetectors[1].ForceWaitingForNewPress();
                }
            }

            if (hasLeftCand)
            {
                events.IsLeftRemoteGrab = leftRemote;
                if (leftRemote) _remoteTravel[0] = RemoteGrabSeconds;
                ApplyGrab(HandSide.Left, leftCand, ref events);
            }

            if (hasRightCand)
            {
                events.IsRightRemoteGrab = rightRemote;
                if (rightRemote) _remoteTravel[1] = RemoteGrabSeconds;
                ApplyGrab(HandSide.Right, rightCand, ref events);
            }

            // 3. Projectile loading / arrow nocking (H11, §3.2, F2 load)
            if (!_safetyLockController.IsWeaponLocked
                && !_loadingProcedure.HasLoadedProjectile
                && _renockCooldownRemaining <= 1e-6f
                && !isAnyTeleportAiming
                && _remoteTravel[0] <= 0f && _remoteTravel[1] <= 0f
                && TryGetBowHand(out HandSide activeBowHand)
                && !_safetyLockController.IsHandLocked(activeBowHand))
            {
                HandSide oppositeHand = activeBowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                bool oppositeHoldingArrow = _handStates[(int)oppositeHand] == HandState.HoldingArrow
                    && !_safetyLockController.IsHandLocked(oppositeHand);

                bool canNockByGeometry = false;
                NockSide candidateSide = NockSide.None;

                if (oppositeHoldingArrow)
                {
                    HandFrameInput arrowInput = oppositeHand == HandSide.Left ? input.LeftHand : input.RightHand;
                    Vector3 arrowNockPos = arrowInput.HasExplicitArrowPose
                        ? arrowInput.ArrowNockPosition
                        : _trackingMonitors[(int)oppositeHand].ResolvedPosition;
                    Vector3 arrowForward = arrowInput.HasExplicitArrowPose
                        ? arrowInput.ArrowForward
                        : (_trackingMonitors[(int)oppositeHand].ResolvedRotation * Vector3.forward);

                    Vector3 bowPos = _trackingMonitors[(int)activeBowHand].ResolvedPosition;
                    Quaternion bowWristRot = _trackingMonitors[(int)activeBowHand].ResolvedRotation;

                    canNockByGeometry = BowAlignmentSolver.CanNockArrow(
                        bowPos,
                        bowWristRot,
                        arrowNockPos,
                        arrowForward,
                        maxDrawMeters,
                        _profile,
                        _config);

                    if (canNockByGeometry)
                    {
                        candidateSide = BowAlignmentSolver.DetermineNockSide(
                            bowPos,
                            bowWristRot,
                            activeBowHand,
                            arrowNockPos,
                            arrowForward,
                            _profile,
                            _config);
                    }
                }

                if (_loadingProcedure.TryLoadProjectile(
                    hasBowInHand: true,
                    isStringHandHoldingArrow: oppositeHoldingArrow,
                    canNockByGeometry: canNockByGeometry,
                    candidateNockSide: candidateSide,
                    externalLoadRequested: input.ExternalLoadProjectileRequested,
                    out bool shouldReleaseArrowHandToEmpty))
                {
                    if (shouldReleaseArrowHandToEmpty)
                    {
                        if (oppositeHoldingArrow)
                        {
                            _handStates[(int)oppositeHand] = HandState.Empty;
                            _gripDetectors[(int)oppositeHand].ClearLockedGrabMode();
                        }
                    }
                    else if (oppositeHoldingArrow)
                    {
                        _handStates[(int)oppositeHand] = HandState.ArrowNocked;
                        _retrieveArmed = true;
                        _requiresRetrieveRearmAfterBlend = false;
                    }

                    _isStringAligned = false;
                    events.HasArrowNocked = true;
                }
            }
        }

        private void ApplyGrab(HandSide hand, GrabCandidate candidate, ref WeaponActionEvent events)
        {
            int idx = (int)hand;
            if (hand == HandSide.Left)
            {
                events.LeftGrabbedKind = candidate.Kind;
                events.LeftGrabbedTargetId = candidate.TargetId;
            }
            else
            {
                events.RightGrabbedKind = candidate.Kind;
                events.RightGrabbedTargetId = candidate.TargetId;
            }

            switch (candidate.Kind)
            {
                case GrabCandidateKind.OppositeBowGrip:
                {
                    HandSide prevBowHand = hand == HandSide.Left ? HandSide.Right : HandSide.Left;
                    TransferBowToHand(prevBowHand, hand, candidate.TargetId, ref events);
                    break;
                }
                case GrabCandidateKind.OppositeBowString:
                {
                    _handStates[idx] = HandState.HoldingString;
                    _gripDetectors[idx].LockModeForCurrentGrab();
                    _isStringAligned = false;
                    break;
                }
                case GrabCandidateKind.WornQuiverArrow:
                case GrabCandidateKind.DroppedArrow:
                {
                    _handStates[idx] = HandState.HoldingArrow;
                    _gripDetectors[idx].LockModeForCurrentGrab();
                    break;
                }
                case GrabCandidateKind.EmbeddedArrow:
                {
                    _handStates[idx] = HandState.HoldingEmbeddedArrow;
                    _gripDetectors[idx].LockModeForCurrentGrab();
                    break;
                }
                case GrabCandidateKind.WornBow:
                case GrabCandidateKind.GroundBow:
                {
                    _handStates[idx] = HandState.HoldingBow;
                    _gripDetectors[idx].LockModeForCurrentGrab();
                    break;
                }
                case GrabCandidateKind.WornQuiver:
                case GrabCandidateKind.GroundQuiver:
                {
                    _handStates[idx] = HandState.HoldingQuiver;
                    _gripDetectors[idx].LockModeForCurrentGrab();
                    break;
                }
            }
        }

        private void TransferBowToHand(
            HandSide fromHand,
            HandSide toHand,
            int targetId,
            ref WeaponActionEvent events)
        {
            ForceHandEmptyOrWaitingForNewPress(fromHand);

            _handStates[(int)toHand] = HandState.HoldingBow;
            _gripDetectors[(int)toHand].LockModeForCurrentGrab();
            _gripDetectors[(int)toHand].ConsumeNewPress();

            if (toHand == HandSide.Left)
            {
                events.LeftGrabbedKind = GrabCandidateKind.OppositeBowGrip;
                events.LeftGrabbedTargetId = targetId;
            }
            else
            {
                events.RightGrabbedKind = GrabCandidateKind.OppositeBowGrip;
                events.RightGrabbedTargetId = targetId;
            }

            events.HasBowHandedOff = true;
        }

        private HandVisualState BuildHandVisualState(
            HandSide side,
            in HandFrameInput handInput,
            bool hasBowInHand,
            HandSide bowHand,
            bool hasStringHand,
            HandSide stringHand,
            in BowAlignmentSnapshot finalSnapshot,
            float dt)
        {
            int idx = (int)side;
            Vector3 actualPos = _trackingMonitors[idx].ResolvedPosition;
            Quaternion actualRot = _trackingMonitors[idx].ResolvedRotation;
            Vector3 virtualPos = actualPos;
            Quaternion virtualRot = actualRot;

            bool isActiveFrozenByWeaponLock = _safetyLockController.IsWeaponLocked && IsHandActiveForWeapon(side);
            bool isFrozenByNonMenuCause = _safetyLockController.IsHandFrozenByNonMenuCause(side);
            if (isActiveFrozenByWeaponLock)
            {
                if (hasBowInHand && side == bowHand)
                {
                    virtualPos = _safetyLockController.FrozenGripPosition;
                    virtualRot = _safetyLockController.FrozenBowRotation;
                }
                else
                {
                    virtualPos = _safetyLockController.FrozenNockPosition;
                    virtualRot = ComputeStringHandRotation(in finalSnapshot);
                }
            }
            else if (isFrozenByNonMenuCause && _hasLastDisplayedPose[idx])
            {
                virtualPos = _lastDisplayedHandPositions[idx];
                virtualRot = _lastDisplayedHandRotations[idx];
            }
            else if (hasBowInHand && side == bowHand)
            {
                virtualPos = finalSnapshot.GripPosition;
                virtualRot = finalSnapshot.BowRotation;
            }
            else if (hasStringHand && side == stringHand)
            {
                virtualPos = finalSnapshot.NockPosition;
                virtualRot = ComputeStringHandRotation(in finalSnapshot);
            }
            else
            {
                Vector3 prevPos = _hasPrevVirtualHand[idx] ? _prevVirtualHandPositions[idx] : actualPos;
                virtualPos = _obstacleQuery.ResolveHandPosition(
                    side,
                    prevPos,
                    actualPos,
                    _config.HandColliderRadiusMeters);
                virtualRot = actualRot;
            }

            if (!isActiveFrozenByWeaponLock && !isFrozenByNonMenuCause)
            {
                if (_hasTrackedOrigin[idx])
                {
                    _prevVirtualHandPositions[idx] = virtualPos;
                    _prevVirtualHandRotations[idx] = virtualRot;
                    _hasPrevVirtualHand[idx] = true;
                }

                _lastDisplayedHandPositions[idx] = virtualPos;
                _lastDisplayedHandRotations[idx] = virtualRot;
                _hasLastDisplayedPose[idx] = true;
            }

            // §2.5: Hand offset is position-only (never wrist angle difference!)
            float offsetMeters = Vector3.Distance(actualPos, virtualPos);
            _ghostTrackers[idx].Update(offsetMeters, dt, _config);

            bool requiresRealign = _safetyLockController.TryGetReturnTargetForHand(side, bowHand, out Vector3 returnTarget);
            float realignProgress = requiresRealign ? _safetyLockController.GetReleaseProgress(_config) : 0f;

            HandState state = _handStates[idx];
            bool isHoldingUnloadedItem = state == HandState.HoldingBow
                || state == HandState.HoldingQuiver
                || state == HandState.HoldingArrow;
            bool pendingHoldDropWarning = isHoldingUnloadedItem
                && !_loadingProcedure.HasLoadedProjectile
                && (_safetyLockController.GetCausesForHand(side) & SafetyLockCause.SettingsMenu) != SafetyLockCause.None
                && _gripDetectors[idx].ActiveMode == GripMode.Hold
                && !_gripDetectors[idx].IsPressed;

            bool isShowingFist = (state == HandState.Empty || state == HandState.WaitingForNewPress)
                && _gripDetectors[idx].IsPressed;

            return new HandVisualState
            {
                Hand = side,
                State = state,
                TrackingState = _trackingMonitors[idx].State,
                ActiveGripMode = _gripDetectors[idx].ActiveMode,
                VirtualPosition = virtualPos,
                VirtualRotation = virtualRot,
                ActualPosition = actualPos,
                ActualRotation = actualRot,
                HasConfirmedPosition = _trackingMonitors[idx].HasConfirmedOnce,
                LastConfirmedPosition = _trackingMonitors[idx].LastConfirmedPosition,
                IsGhostControllerVisible = _ghostTrackers[idx].IsVisible,
                GhostControllerAlpha = _ghostTrackers[idx].Alpha,
                HandOffsetMeters = offsetMeters,
                IsLocked = _safetyLockController.IsHandLocked(side) || isActiveFrozenByWeaponLock,
                RequiresRealignment = requiresRealign,
                ReturnTargetPosition = returnTarget,
                RealignmentProgress = realignProgress,
                HasPendingHoldDropWarning = pendingHoldDropWarning,
                IsShowingFistPose = isShowingFist
            };
        }

        private WeaponVisualPose BuildWeaponVisualPose(
            bool hasBowInHand,
            HandSide bowHand,
            bool hasStringHand,
            HandSide stringHand,
            in BowAlignmentSnapshot snapshot)
        {
            float drawRatio = hasBowInHand ? snapshot.DrawRatio : 0f;
            float forceRatio = hasBowInHand ? _profile.EvaluateForceRatio(drawRatio) : 0f;
            float energy = hasBowInHand ? _profile.EvaluateEnergyJoules(drawRatio) : 0f;
            float speed = hasBowInHand ? _profile.EvaluateInitialSpeedMetersPerSecond(drawRatio) : 0f;

            return new WeaponVisualPose
            {
                HasBowInHand = hasBowInHand,
                BowHand = bowHand,
                StringHand = hasStringHand ? stringHand : (bowHand == HandSide.Left ? HandSide.Right : HandSide.Left),
                GripPosition = snapshot.GripPosition,
                BowRotation = hasBowInHand ? snapshot.BowRotation : Quaternion.identity,
                RestPosition = snapshot.RestPosition,
                RestingNockPosition = snapshot.RestingNockPosition,
                NockPosition = snapshot.NockPosition,
                ArrowTipPosition = snapshot.ArrowTipPosition,
                ArrowDirection = hasBowInHand ? snapshot.ArrowDirection : Vector3.forward,
                NockSide = _loadingProcedure.CurrentNockSide,
                HasArrowNocked = _loadingProcedure.HasLoadedProjectile,
                IsLatched = _loadingProcedure.IsTensionLatched,
                DrawDistanceMeters = hasBowInHand ? snapshot.DrawDistanceMeters : 0f,
                DrawRatio = drawRatio,
                ForceRatio = forceRatio,
                PredictedEnergyJoules = energy,
                PredictedSpeedMetersPerSecond = speed,
                IsWallBlocked = _wallBlockTracker.IsBlocked,
                IsSafetyLocked = _safetyLockController.IsWeaponLocked,
                ActiveLockCauses = _safetyLockController.WeaponCauses,
                LockReleaseProgress = _safetyLockController.GetReleaseProgress(_config),
                BowHandObstacleOffsetMeters = _wallBlockTracker.BowHandObstacleOffsetMeters,
                StringHandObstacleOffsetMeters = _wallBlockTracker.StringHandObstacleOffsetMeters,
                IsAligning = _isStringAligned || snapshot.IsBlendingRotation,
                IsRecoveringPose = snapshot.IsBlendingPosition
            };
        }

        private static Quaternion ComputeStringHandRotation(in BowAlignmentSnapshot snapshot)
        {
            Vector3 forward = snapshot.ArrowDirection.sqrMagnitude > 1e-8f
                ? snapshot.ArrowDirection.normalized
                : Vector3.forward;
            Vector3 up = snapshot.BowRotation * Vector3.up;
            if (Vector3.Cross(forward, up).sqrMagnitude <= 1e-6f)
            {
                up = snapshot.BowRotation * Vector3.right;
            }

            return Quaternion.LookRotation(forward, up);
        }

        private Vector3 ClampDropVelocity(Vector3 rawVelocity)
        {
            float maxSpeed = _config.MaxDropSpeedMetersPerSecond;
            float sqrMag = rawVelocity.sqrMagnitude;
            if (sqrMag > maxSpeed * maxSpeed && sqrMag > 1e-8f)
            {
                return rawVelocity.normalized * maxSpeed;
            }

            return rawVelocity;
        }

        private bool TryGetBowHand(out HandSide bowHand)
        {
            if (_handStates[0] == HandState.HoldingBow)
            {
                bowHand = HandSide.Left;
                return true;
            }

            if (_handStates[1] == HandState.HoldingBow)
            {
                bowHand = HandSide.Right;
                return true;
            }

            bowHand = HandSide.Left;
            return false;
        }

        private bool TryGetStringHand(out HandSide stringHand)
        {
            if (IsStringState(_handStates[0]))
            {
                stringHand = HandSide.Left;
                return true;
            }

            if (IsStringState(_handStates[1]))
            {
                stringHand = HandSide.Right;
                return true;
            }

            stringHand = HandSide.Right;
            return false;
        }

        private static bool IsStringState(HandState state)
        {
            return state == HandState.HoldingString
                || state == HandState.ArrowNocked
                || state == HandState.Drawing;
        }

        private bool IsHandInBuffer(HandSide side, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_activeHandsBuffer[i] == side)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsHandActiveForWeapon(HandSide side)
        {
            bool hasBow = TryGetBowHand(out HandSide bowHand);
            bool hasString = TryGetStringHand(out HandSide stringHand);
            int count = _loadingProcedure.GetActiveHands(hasBow, bowHand, hasString, stringHand, _activeHandsBuffer);
            return IsHandInBuffer(side, count);
        }

        private void ForceHandEmptyOrWaitingForNewPress(HandSide hand)
        {
            int idx = (int)hand;
            _gripDetectors[idx].ClearLockedGrabMode();
            _gripDetectors[idx].ConsumeNewPress();
            if (_gripDetectors[idx].IsPressed)
            {
                _handStates[idx] = HandState.WaitingForNewPress;
                _gripDetectors[idx].ForceWaitingForNewPress();
            }
            else
            {
                _handStates[idx] = HandState.Empty;
                _gripDetectors[idx].ClearWaitingForNewPress();
            }
        }

        private void InvokeArrowFired(ArrowShotResult shotResult)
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

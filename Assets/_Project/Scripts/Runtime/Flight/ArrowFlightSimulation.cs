using System;
using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 단일 화살의 독립 시계(발사 순간 0초) 기반 결정론적 5ms 탄도·충돌 시뮬레이션 (§4.1, §4.2, §4.4).
    /// 프레임 주사율과 무관하게 동일한 5ms 간격으로 적분·선분 검사를 수행하며,
    /// 화면 표시에는 직전·현재 계산 위치 사이의 보간 자세를 제공한다.
    /// </summary>
    public sealed class ArrowFlightSimulation
    {
        private const int MaxPenetrationIgnoreCapacity = 4;
        private const float TimeComparisonEpsilon = 1e-5f;

        private readonly ArrowPenetrationIgnoreEntry[] _penetrationIgnores =
            new ArrowPenetrationIgnoreEntry[MaxPenetrationIgnoreCapacity];

        private ArrowFlightState _state = ArrowFlightState.Idle;
        private ArrowLaunchParams _launchParams;
        private IArrowSegmentCaster _segmentCaster;
        private Collider[] _selfIgnoredColliders;

        private float _dragCoefficient;
        private float _maxFlightTime;
        private float _minRicochetEnergy;
        private float _dropOutwardSpeed;
        private int _collisionLayerMask;
        private bool _useRangeBounds;
        private Vector3 _rangeBoundsMin;
        private Vector3 _rangeBoundsMax;
        private ArrowSurfaceMaterialSpec _defaultMaterialSpec;

        private float _accumulator;
        private float _simulatedTime;
        private int _stepCount;

        private Vector3 _prevTipPosition;
        private Vector3 _prevVelocity;
        private Vector3 _currentTipPosition;
        private Vector3 _currentVelocity;
        private Vector3 _lastValidDirection = Vector3.forward;

        private int _penetrationIgnoreCount;
        private int _impactCount;
        private int _ricochetCount;
        private bool _hasRicocheted;
        private bool _hasPenetrated;
        private bool _hasFirstImpact;
        private ArrowImpactInfo _firstImpact;
        private bool _hasLastImpact;
        private ArrowImpactInfo _lastImpact;
        private ArrowFlightEndInfo _lastEndInfo;
        private bool _isHalted;

        public ArrowFlightState State => _state;
        public bool IsFlying => !_isHalted && _state == ArrowFlightState.Flying;
        public bool IsHalted => _isHalted;
        public Vector3 CurrentTipPosition => _currentTipPosition;
        public Vector3 CurrentVelocity => _currentVelocity;
        public Vector3 LastValidDirection => _lastValidDirection;
        public float SimulatedFlightTime => _simulatedTime;
        public int CompletedStepCount => _stepCount;
        public int ImpactCount => _impactCount;
        public int RicochetCount => _ricochetCount;
        public bool HasRicocheted => _hasRicocheted;
        public bool HasPenetrated => _hasPenetrated;
        public bool HasFirstImpact => _hasFirstImpact;
        public ArrowImpactInfo FirstImpact => _firstImpact;
        public bool HasLastImpact => _hasLastImpact;
        public ArrowImpactInfo LastImpact => _lastImpact;
        public ArrowFlightEndInfo LastEndInfo => _lastEndInfo;

#if UNITY_INCLUDE_TESTS
        internal delegate void D5FixedStepCallback(
            int stepIndex,
            float stepSeconds,
            Vector3 prevTipPosition,
            Vector3 currentTipPosition,
            Vector3 currentVelocity,
            float simulatedTime,
            float remainingAccumulator);

        internal D5FixedStepCallback D5OnFixedStep { get; set; }
        internal float D5Accumulator => _accumulator;
#endif

        /// <summary>
        /// 새 발사로 시뮬레이션을 초기화하고 화살 독립 시계를 0초부터 시작한다.
        /// </summary>
        public void Launch(
            ArrowLaunchParams launchParams,
            ArrowFlightConfig config,
            IArrowSegmentCaster segmentCaster,
            Collider[] selfIgnoredColliders = null)
        {
            if (_isHalted)
            {
                return;
            }

            _launchParams = launchParams;
            _segmentCaster = segmentCaster ?? throw new System.ArgumentNullException(nameof(segmentCaster));
            _selfIgnoredColliders = selfIgnoredColliders;

            if (config != null)
            {
                _dragCoefficient = config.DragCoefficientKgPerMeter;
                _maxFlightTime = config.MaxFlightTimeSeconds;
                _minRicochetEnergy = config.MinRicochetEnergyJoules;
                _dropOutwardSpeed = config.DropOutwardSpeedMetersPerSecond;
                _collisionLayerMask = config.CollisionLayerMask;
                _useRangeBounds = config.UseRangeBounds;
                _rangeBoundsMin = config.RangeBoundsMin;
                _rangeBoundsMax = config.RangeBoundsMax;
                _defaultMaterialSpec = config.ResolveDefaultMaterialSpec();
            }
            else
            {
                _dragCoefficient = ArrowBallisticsConstants.DefaultDragCoefficientKgPerMeter;
                _maxFlightTime = ArrowBallisticsConstants.DefaultMaxFlightTimeSeconds;
                _minRicochetEnergy = ArrowBallisticsConstants.DefaultMinRicochetEnergyJoules;
                _dropOutwardSpeed = ArrowBallisticsConstants.DefaultDropOutwardSpeedMetersPerSecond;
                _collisionLayerMask = ~0;
                _useRangeBounds = true;
                _rangeBoundsMin = ArrowBallisticsConstants.DefaultRangeBoundsMin;
                _rangeBoundsMax = ArrowBallisticsConstants.DefaultRangeBoundsMax;
                _defaultMaterialSpec = ArrowSurfaceMaterialSpec.CreatePreset(ArrowSurfaceKind.StoneMetal);
            }

            _accumulator = 0f;
            _simulatedTime = 0f;
            _stepCount = 0;

            _prevTipPosition = launchParams.TipWorldPosition;
            _prevVelocity = launchParams.InitialVelocity;
            _currentTipPosition = launchParams.TipWorldPosition;
            _currentVelocity = launchParams.InitialVelocity;
            _lastValidDirection = launchParams.Direction;

            ClearPenetrationIgnores();
            _impactCount = 0;
            _ricochetCount = 0;
            _hasRicocheted = false;
            _hasPenetrated = false;
            _hasFirstImpact = false;
            _firstImpact = default;
            _hasLastImpact = false;
            _lastImpact = default;
            _lastEndInfo = default;

            _state = ArrowFlightState.Flying;
        }

        /// <summary>
        /// 회수·재사용을 위해 모든 속도·충돌·관통 기록을 초기 상태로 지운다 (§4.6).
        /// </summary>
        public void ResetToIdle()
        {
            if (_isHalted)
            {
                return;
            }

            _state = ArrowFlightState.Idle;
            _accumulator = 0f;
            _simulatedTime = 0f;
            _stepCount = 0;
            _prevTipPosition = Vector3.zero;
            _prevVelocity = Vector3.zero;
            _currentTipPosition = Vector3.zero;
            _currentVelocity = Vector3.zero;
            _lastValidDirection = Vector3.forward;

            ClearPenetrationIgnores();
            _impactCount = 0;
            _ricochetCount = 0;
            _hasRicocheted = false;
            _hasPenetrated = false;
            _hasFirstImpact = false;
            _firstImpact = default;
            _hasLastImpact = false;
            _lastImpact = default;
            _lastEndInfo = default;
        }

        /// <summary>
        /// T0 종료 차단: 이미 실행 중인 비행 스택을 포함해 후속 적분·충돌·쓰기·종료 통지를 즉시 영구 중지한다.
        /// 이미 기록된 비행 시각·충돌 이력은 덮어쓰지 않고 보존한다.
        /// </summary>
        public void HaltForShutdown()
        {
            _isHalted = true;
            _state = ArrowFlightState.Idle;
            _accumulator = 0f;
            ClearPenetrationIgnores();
        }

        /// <summary>
        /// 진행 중인 비행을 외부 사유로 중단하고 종료 콜백을 호출한다.
        /// </summary>
        public void CancelFlight(Action<ArrowFlightEndInfo> onFlightEnded = null)
        {
            if (_isHalted || !IsFlying)
            {
                return;
            }

            EndFlight(
                ArrowFlightState.Idle,
                ArrowFlightEndReason.Cancelled,
                _currentTipPosition,
                _lastValidDirection,
                _currentVelocity,
                Vector3.zero,
                onFlightEnded);
        }

        /// <summary>
        /// 경과 시간만큼 화살 독립 시계를 진행하고, 누적된 5ms 간격을 순차 계산한다.
        /// </summary>
        public void Advance(
            float deltaTime,
            Action<ArrowImpactInfo> onImpact = null,
            Action<ArrowFlightEndInfo> onFlightEnded = null)
        {
            if (_isHalted || !IsFlying || deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            {
                return;
            }

            _accumulator += deltaTime;

            while (!_isHalted && IsFlying && _accumulator + TimeComparisonEpsilon >= ArrowBallisticsConstants.StepSeconds)
            {
                _accumulator = Mathf.Max(0f, _accumulator - ArrowBallisticsConstants.StepSeconds);
                ExecuteSingleFixedStep(ArrowBallisticsConstants.StepSeconds, onImpact, onFlightEnded);
            }
        }

        /// <summary>
        /// 직전 계산 위치와 현재 계산 위치 사이를 보간한 시각 표시용 촉 위치와 방향을 반환한다 (§4.1).
        /// </summary>
        public void GetInterpolatedPose(out Vector3 tipPosition, out Vector3 forwardDirection)
        {
            if (!IsFlying)
            {
                tipPosition = _currentTipPosition;
                forwardDirection = _lastValidDirection;
                return;
            }

            float alpha = Mathf.Clamp01(_accumulator / ArrowBallisticsConstants.StepSeconds);
            tipPosition = Vector3.Lerp(_prevTipPosition, _currentTipPosition, alpha);

            Vector3 interpolatedVelocity = Vector3.Lerp(_prevVelocity, _currentVelocity, alpha);
            if (interpolatedVelocity.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude)
            {
                forwardDirection = interpolatedVelocity.normalized;
            }
            else
            {
                forwardDirection = _lastValidDirection;
            }
        }

        private void ExecuteSingleFixedStep(
            float stepSeconds,
            Action<ArrowImpactInfo> onImpact,
            Action<ArrowFlightEndInfo> onFlightEnded)
        {
            _prevTipPosition = _currentTipPosition;
            _prevVelocity = _currentVelocity;

            float remainingDt = stepSeconds;
            int collisionsInThisStep = 0;

            while (!_isHalted && IsFlying && remainingDt > TimeComparisonEpsilon)
            {
                ArrowBallisticsIntegrator.StepMidpoint(
                    _currentTipPosition,
                    _currentVelocity,
                    remainingDt,
                    _launchParams.MassKg,
                    _dragCoefficient,
                    _launchParams.WindVelocity,
                    out Vector3 nextTipPosition,
                    out Vector3 nextVelocity);

                bool hasHit = _segmentCaster.TryCastSegment(
                    _currentTipPosition,
                    nextTipPosition,
                    _collisionLayerMask,
                    in _defaultMaterialSpec,
                    _selfIgnoredColliders,
                    _penetrationIgnores,
                    _penetrationIgnoreCount,
                    out ArrowSegmentHit segmentHit);

                if (_isHalted || !IsFlying)
                {
                    return;
                }

                if (!hasHit)
                {
                    _currentTipPosition = nextTipPosition;
                    _currentVelocity = nextVelocity;
                    _simulatedTime += remainingDt;
                    UpdateLastValidDirection(_currentVelocity);
                    PruneClearedPenetrationIgnores(_currentTipPosition);
                    remainingDt = 0f;

                    if (_useRangeBounds && !ArrowBallisticsIntegrator.IsWithinBounds(_currentTipPosition, _rangeBoundsMin, _rangeBoundsMax))
                    {
                        EndFlight(
                            ArrowFlightState.EndedOutOfBounds,
                            ArrowFlightEndReason.OutOfBounds,
                            _currentTipPosition,
                            _lastValidDirection,
                            _currentVelocity,
                            Vector3.zero,
                            onFlightEnded);
                        return;
                    }

                    break;
                }

                float dtToHit = remainingDt * segmentHit.Fraction;
                Vector3 velocityAtHit;
                if (dtToHit > TimeComparisonEpsilon)
                {
                    ArrowBallisticsIntegrator.StepMidpoint(
                        _currentTipPosition,
                        _currentVelocity,
                        dtToHit,
                        _launchParams.MassKg,
                        _dragCoefficient,
                        _launchParams.WindVelocity,
                        out _,
                        out velocityAtHit);
                }
                else
                {
                    velocityAtHit = _currentVelocity;
                }

                float timeAtHit = _simulatedTime + dtToHit;
                Vector3 incomingDirection = velocityAtHit.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                    ? velocityAtHit.normalized
                    : _lastValidDirection;
                ArrowImpactResolver.ComputeIncidentAngle(incomingDirection, segmentHit.HitNormal, out _, out float cosTheta);

                Vector3 exitPoint = segmentHit.MaterialSpec.CanPenetrate
                    ? _segmentCaster.FindPenetrationExitPoint(
                        segmentHit.Collider,
                        segmentHit.HitPoint,
                        incomingDirection,
                        segmentHit.ThicknessMeters,
                        cosTheta)
                    : segmentHit.HitPoint;

                if (_isHalted || !IsFlying)
                {
                    return;
                }

                ArrowSurfaceMaterialSpec hitMaterialSpec = segmentHit.MaterialSpec;
                ArrowImpactResolution resolution = ArrowImpactResolver.Resolve(
                    in hitMaterialSpec,
                    segmentHit.ThicknessMeters,
                    segmentHit.HitPoint,
                    segmentHit.HitNormal,
                    velocityAtHit,
                    _launchParams.MassKg,
                    _ricochetCount,
                    _minRicochetEnergy,
                    _dropOutwardSpeed,
                    exitPoint);

                bool hadRicochetedBefore = _hasRicocheted;
                bool hadPenetratedBefore = _hasPenetrated;

                ArrowImpactInfo impactInfo = new ArrowImpactInfo(
                    impactIndex: _impactCount,
                    outcome: resolution.Outcome,
                    surfaceKind: resolution.SurfaceKind,
                    surfaceMaterial: segmentHit.MaterialAsset,
                    surfaceCollider: segmentHit.SurfaceCollider,
                    hitCollider: segmentHit.Collider,
                    hitPoint: segmentHit.HitPoint,
                    hitNormal: segmentHit.HitNormal,
                    incomingDirection: resolution.IncomingDirection,
                    incomingSpeed: resolution.IncomingSpeed,
                    incomingEnergyJoules: resolution.IncomingEnergyJoules,
                    incidentAngleDegrees: resolution.IncidentAngleDegrees,
                    remainingSpeed: resolution.RemainingSpeed,
                    remainingEnergyJoules: resolution.RemainingEnergyJoules,
                    embedDepthMeters: resolution.EmbedDepthMeters,
                    embeddedTipPosition: resolution.EmbeddedTipPosition,
                    exitPoint: resolution.ExitPoint,
                    outgoingVelocity: resolution.OutgoingVelocity,
                    launchTipPosition: _launchParams.TipWorldPosition,
                    flightTimeAtImpact: timeAtHit,
                    hasRicochetedPreviously: hadRicochetedBefore,
                    ricochetCountAfterImpact: resolution.RicochetCountAfterImpact,
                    hasPenetratedPreviously: hadPenetratedBefore,
                    wasConvertedFromRicochet: resolution.WasConvertedFromRicochet);

                if (!_hasFirstImpact)
                {
                    _hasFirstImpact = true;
                    _firstImpact = impactInfo;
                }

                _hasLastImpact = true;
                _lastImpact = impactInfo;
                _impactCount++;
                _ricochetCount = resolution.RicochetCountAfterImpact;

                if (resolution.Outcome == ArrowImpactOutcome.Ricochet)
                {
                    _hasRicocheted = true;
                }
                else if (resolution.Outcome == ArrowImpactOutcome.Penetrate)
                {
                    _hasPenetrated = true;
                }

                _simulatedTime = timeAtHit;
                remainingDt = Mathf.Max(0f, remainingDt - dtToHit);
                collisionsInThisStep++;

                onImpact?.Invoke(impactInfo);

                // 콜백 내부에서 ResetToIdle, CancelFlight 또는 HaltForShutdown이 호출되었을 수 있다.
                if (_isHalted || !IsFlying)
                {
                    return;
                }

                if (resolution.Outcome == ArrowImpactOutcome.Embed)
                {
                    _currentTipPosition = resolution.EmbeddedTipPosition;
                    _currentVelocity = Vector3.zero;
                    _lastValidDirection = resolution.IncomingDirection;
                    EndFlight(
                        ArrowFlightState.Embedded,
                        ArrowFlightEndReason.Embedded,
                        _currentTipPosition,
                        _lastValidDirection,
                        Vector3.zero,
                        Vector3.zero,
                        onFlightEnded);
                    return;
                }

                if (resolution.Outcome == ArrowImpactOutcome.Drop)
                {
                    _currentTipPosition = resolution.NextTipPosition;
                    _currentVelocity = resolution.OutgoingVelocity;
                    _lastValidDirection = resolution.IncomingDirection;
                    EndFlight(
                        ArrowFlightState.Dropped,
                        ArrowFlightEndReason.Dropped,
                        _currentTipPosition,
                        _lastValidDirection,
                        _currentVelocity,
                        resolution.OutgoingVelocity,
                        onFlightEnded);
                    return;
                }

                // Ricochet 또는 Penetrate: 후속 비행으로 상태 갱신
                _prevTipPosition = resolution.NextTipPosition;
                _prevVelocity = resolution.OutgoingVelocity;
                _currentTipPosition = resolution.NextTipPosition;
                _currentVelocity = resolution.OutgoingVelocity;
                UpdateLastValidDirection(_currentVelocity);

                PruneClearedPenetrationIgnores(_currentTipPosition);

                if (resolution.Outcome == ArrowImpactOutcome.Penetrate && segmentHit.Collider != null)
                {
                    AddPenetrationIgnore(segmentHit.Collider, resolution.ExitPoint);
                }

                if (_useRangeBounds && !ArrowBallisticsIntegrator.IsWithinBounds(_currentTipPosition, _rangeBoundsMin, _rangeBoundsMax))
                {
                    EndFlight(
                        ArrowFlightState.EndedOutOfBounds,
                        ArrowFlightEndReason.OutOfBounds,
                        _currentTipPosition,
                        _lastValidDirection,
                        _currentVelocity,
                        Vector3.zero,
                        onFlightEnded);
                    return;
                }

                // 한 5ms 간격에서 최대 4회까지만 충돌 처리하고, 남은 시간은 다음 간격으로 넘긴다 (§4.2.2)
                if (collisionsInThisStep >= ArrowBallisticsConstants.MaxCollisionsPerStep)
                {
                    _accumulator += remainingDt;
                    break;
                }
            }

            if (_isHalted)
            {
                return;
            }

            _stepCount++;
#if UNITY_INCLUDE_TESTS
            D5OnFixedStep?.Invoke(
                _stepCount,
                stepSeconds,
                _prevTipPosition,
                _currentTipPosition,
                _currentVelocity,
                _simulatedTime,
                _accumulator);
#endif

            if (!_isHalted && IsFlying && _simulatedTime + TimeComparisonEpsilon >= _maxFlightTime)
            {
                EndFlight(
                    ArrowFlightState.EndedTimeout,
                    ArrowFlightEndReason.MaxFlightTimeExceeded,
                    _currentTipPosition,
                    _lastValidDirection,
                    _currentVelocity,
                    Vector3.zero,
                    onFlightEnded);
            }
        }

        private void EndFlight(
            ArrowFlightState endState,
            ArrowFlightEndReason endReason,
            Vector3 finalTipPosition,
            Vector3 finalDirection,
            Vector3 finalVelocity,
            Vector3 dropInitialVelocity,
            Action<ArrowFlightEndInfo> onFlightEnded)
        {
            if (_isHalted)
            {
                return;
            }

            _state = endState;
            _accumulator = 0f;
            _prevTipPosition = finalTipPosition;
            _currentTipPosition = finalTipPosition;
            _prevVelocity = finalVelocity;
            _currentVelocity = finalVelocity;

            _lastEndInfo = new ArrowFlightEndInfo(
                endReason: endReason,
                finalTipPosition: finalTipPosition,
                finalDirection: finalDirection,
                finalVelocity: finalVelocity,
                dropInitialVelocity: dropInitialVelocity,
                totalFlightTime: _simulatedTime,
                totalImpactCount: _impactCount,
                hasFirstImpact: _hasFirstImpact,
                firstImpact: _firstImpact,
                hasLastImpact: _hasLastImpact,
                lastImpact: _lastImpact);

            onFlightEnded?.Invoke(_lastEndInfo);
        }

        private void UpdateLastValidDirection(Vector3 velocity)
        {
            if (velocity.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude)
            {
                _lastValidDirection = velocity.normalized;
            }
        }

        private void AddPenetrationIgnore(Collider collider, Vector3 exitPoint)
        {
            for (int i = 0; i < _penetrationIgnoreCount; i++)
            {
                if (_penetrationIgnores[i].Collider == collider)
                {
                    _penetrationIgnores[i].ExitPoint = exitPoint;
                    return;
                }
            }

            if (_penetrationIgnoreCount < MaxPenetrationIgnoreCapacity)
            {
                _penetrationIgnores[_penetrationIgnoreCount] = new ArrowPenetrationIgnoreEntry(collider, exitPoint);
                _penetrationIgnoreCount++;
            }
            else
            {
                // 버퍼가 가득 찬 극단적 상황에서는 가장 오래된 항목을 교체한다.
                _penetrationIgnores[0] = new ArrowPenetrationIgnoreEntry(collider, exitPoint);
            }
        }

        private void PruneClearedPenetrationIgnores(Vector3 currentTipPosition)
        {
            float sqrClearDistance =
                ArrowBallisticsConstants.PenetrationIgnoreDistanceMeters *
                ArrowBallisticsConstants.PenetrationIgnoreDistanceMeters;

            for (int i = _penetrationIgnoreCount - 1; i >= 0; i--)
            {
                Collider collider = _penetrationIgnores[i].Collider;
                if (collider == null ||
                    (currentTipPosition - _penetrationIgnores[i].ExitPoint).sqrMagnitude >= sqrClearDistance)
                {
                    int lastIndex = _penetrationIgnoreCount - 1;
                    _penetrationIgnores[i] = _penetrationIgnores[lastIndex];
                    _penetrationIgnores[lastIndex] = default;
                    _penetrationIgnoreCount--;
                }
            }
        }

        private void ClearPenetrationIgnores()
        {
            for (int i = 0; i < _penetrationIgnoreCount; i++)
            {
                _penetrationIgnores[i] = default;
            }

            _penetrationIgnoreCount = 0;
        }
    }
}

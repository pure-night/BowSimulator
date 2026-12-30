using UnityEngine;

namespace BowSimulator.Weapons
{
    public sealed class HandTrackingMonitor
    {
        private TrackingState _state = TrackingState.Normal;
        private bool _hasConfirmedOnce;
        private Vector3 _lastConfirmedPosition;
        private Quaternion _lastConfirmedRotation = Quaternion.identity;
        private Vector3 _lastConfirmedLocalToHead;

        private bool _isInCheekZone;
        private float _occlusionElapsedSeconds;
        private float _continuousVisibleSeconds;

        private bool _isUsingEstimatedPosition;
        private Vector3 _previousEstimatedPosition;
        private bool _hasPreviousEstimatedPosition;

        private Vector3 _resolvedPosition;
        private Quaternion _resolvedRotation = Quaternion.identity;

        private bool _isBlendingPosition;
        private float _blendElapsedSeconds;
        private float _blendDurationSeconds;
        private Vector3 _blendStartPosition;

        private bool _wasActiveLoadedHand;
        private Vector3 _occludedLocalToHead;

        public TrackingState State => _state;
        public Vector3 ResolvedPosition => _resolvedPosition;
        public Quaternion ResolvedRotation => _resolvedRotation;
        public bool IsOccludedOrRecovering => _state != TrackingState.Normal || _isBlendingPosition;
        public bool IsHardLost { get; private set; }
        public bool IsInCheekZone => _isInCheekZone;
        public float OcclusionElapsedSeconds => _occlusionElapsedSeconds;
        public float ContinuousVisibleSeconds => _continuousVisibleSeconds;
        public Vector3 LastConfirmedPosition => _lastConfirmedPosition;
        public bool HasConfirmedOnce => _hasConfirmedOnce;

        // A tracking-space jump is not travel through the scene. Keep lock timers intact.
        internal void RebasePosition(Vector3 position, Vector3 head, Quaternion rotation)
        {
            _resolvedPosition = position;
            _occludedLocalToHead = Quaternion.Inverse(rotation) * (position - head);
            _isBlendingPosition = false;
            _hasPreviousEstimatedPosition = false;
        }

        internal void MoveWithRig(in RigDelta delta)
        {
            _resolvedPosition = delta.Point(_resolvedPosition);
            _resolvedRotation = delta.Rotation * _resolvedRotation;
            if (_hasConfirmedOnce)
            {
                _lastConfirmedPosition = delta.Point(_lastConfirmedPosition);
                _lastConfirmedRotation = delta.Rotation * _lastConfirmedRotation;
            }
            if (_hasPreviousEstimatedPosition)
                _previousEstimatedPosition = delta.Point(_previousEstimatedPosition);
            if (_isBlendingPosition) _blendStartPosition = delta.Point(_blendStartPosition);
        }

        public void Update(
            in HandFrameInput handInput,
            Vector3 headCenterPosition,
            Quaternion headRotation,
            bool isActiveLoadedHand,
            float deltaTime,
            BowInteractionConfig config)
        {
            float dt = Mathf.Max(0f, deltaTime);
            IsHardLost = !handInput.IsConnected || !handInput.HasValidRotation || !handInput.HasValidButtons;

            if (IsHardLost)
            {
                _state = TrackingState.FullLoss;
                _continuousVisibleSeconds = 0f;
                _hasPreviousEstimatedPosition = false;
                _wasActiveLoadedHand = isActiveLoadedHand;
                return;
            }

            _resolvedRotation = handInput.Rotation;

            if (handInput.HasValidPosition)
            {
                _hasPreviousEstimatedPosition = false;

                if (_state == TrackingState.Normal)
                {
                    RecordConfirmedPose(handInput.Position, handInput.Rotation, headCenterPosition, headRotation);
                    _occlusionElapsedSeconds = 0f;
                    _continuousVisibleSeconds = config.TrackingRecoveryConfirmSeconds;
                    AdvanceResolvedPosition(handInput.Position, dt);
                }
                else
                {
                    _continuousVisibleSeconds += dt;
                    if (_state == TrackingState.BriefOcclusion && isActiveLoadedHand)
                    {
                        if (!_wasActiveLoadedHand)
                        {
                            _occlusionElapsedSeconds = 0f;
                        }

                        _occlusionElapsedSeconds += dt;
                        float allowed = _isInCheekZone
                            ? config.CheekOcclusionLimitSeconds
                            : config.OuterOcclusionLimitSeconds;
                        if (_occlusionElapsedSeconds > allowed)
                        {
                            _state = TrackingState.FullLoss;
                        }
                    }

                    if (_continuousVisibleSeconds >= config.TrackingRecoveryConfirmSeconds - 1e-6f)
                    {
                        float remainder = Mathf.Max(0f, _continuousVisibleSeconds - config.TrackingRecoveryConfirmSeconds);
                        _state = TrackingState.Normal;
                        _occlusionElapsedSeconds = 0f;
                        RecordConfirmedPose(handInput.Position, handInput.Rotation, headCenterPosition, headRotation);
                        StartBlend(config.TrackingRecoveryBlendSeconds);
                        AdvanceResolvedPosition(handInput.Position, remainder);
                    }
                    else if (_state == TrackingState.BriefOcclusion)
                    {
                        // Do not snap to a tentative pose during a short tracking flicker.
                        _resolvedPosition = headCenterPosition + headRotation * _occludedLocalToHead;
                    }
                }
            }
            else
            {
                _continuousVisibleSeconds = 0f;

                if (_state == TrackingState.Normal)
                {
                    _state = TrackingState.BriefOcclusion;
                    _occlusionElapsedSeconds = 0f;
                    if (!_hasConfirmedOnce)
                    {
                        RecordConfirmedPose(handInput.Position, handInput.Rotation, headCenterPosition, headRotation);
                    }

                    _isInCheekZone = Vector3.Distance(_lastConfirmedPosition, headCenterPosition) <= config.CheekZoneRadiusMeters;
                    _isUsingEstimatedPosition = false;
                }
                else if (_state == TrackingState.BriefOcclusion && isActiveLoadedHand && !_wasActiveLoadedHand)
                {
                    // §6.3: If nocked while already occluded, start occlusion timer from nock moment.
                    _occlusionElapsedSeconds = 0f;
                }

                if (_state == TrackingState.BriefOcclusion)
                {
                    if (isActiveLoadedHand)
                    {
                        _occlusionElapsedSeconds += dt;
                        float allowed = _isInCheekZone
                            ? config.CheekOcclusionLimitSeconds
                            : config.OuterOcclusionLimitSeconds;
                        if (_occlusionElapsedSeconds > allowed)
                        {
                            _state = TrackingState.FullLoss;
                        }
                    }
                    else
                    {
                        _occlusionElapsedSeconds = 0f;
                    }
                }

                if (_state == TrackingState.BriefOcclusion)
                {
                    Vector3 targetPos = ResolveOccludedPosition(
                        in handInput,
                        headCenterPosition,
                        headRotation,
                        isActiveLoadedHand,
                        dt,
                        config);
                    AdvanceResolvedPosition(targetPos, dt);
                    _occludedLocalToHead = Quaternion.Inverse(headRotation) * (_resolvedPosition - headCenterPosition);
                }
            }

            _wasActiveLoadedHand = isActiveLoadedHand;
        }

        private void RecordConfirmedPose(
            Vector3 handPos,
            Quaternion handRot,
            Vector3 headCenterPos,
            Quaternion headRot)
        {
            _lastConfirmedPosition = handPos;
            _lastConfirmedRotation = handRot;
            _lastConfirmedLocalToHead = Quaternion.Inverse(headRot) * (handPos - headCenterPos);
            if (!_hasConfirmedOnce)
            {
                _resolvedPosition = handPos;
                _resolvedRotation = handRot;
                _hasConfirmedOnce = true;
            }
        }

        private Vector3 ComputeHeadRelativeFallback(Vector3 headCenterPos, Quaternion headRot)
        {
            if (!_hasConfirmedOnce)
            {
                return _resolvedPosition;
            }

            return headCenterPos + (headRot * _lastConfirmedLocalToHead);
        }

        private Vector3 ResolveOccludedPosition(
            in HandFrameInput handInput,
            Vector3 headCenterPos,
            Quaternion headRot,
            bool isActiveLoadedHand,
            float dt,
            BowInteractionConfig config)
        {
            Vector3 fallbackPos = ComputeHeadRelativeFallback(headCenterPos, headRot);
            bool canUseEstimated = false;

            if (handInput.HasEstimatedPosition)
            {
                canUseEstimated = true;

                if (isActiveLoadedHand)
                {
                    float deviation = Vector3.Distance(handInput.Position, fallbackPos);
                    if (deviation > config.OccludedMaxDeviationMeters)
                    {
                        canUseEstimated = false;
                    }
                }

                if (canUseEstimated && _hasPreviousEstimatedPosition && dt > 1e-6f)
                {
                    float speed = Vector3.Distance(handInput.Position, _previousEstimatedPosition) / dt;
                    if (speed > config.OccludedMaxSpeedMetersPerSecond)
                    {
                        canUseEstimated = false;
                    }
                }

                _previousEstimatedPosition = handInput.Position;
                _hasPreviousEstimatedPosition = true;
            }
            else
            {
                _hasPreviousEstimatedPosition = false;
            }

            if (canUseEstimated != _isUsingEstimatedPosition)
            {
                _isUsingEstimatedPosition = canUseEstimated;
                StartBlend(config.TrackingRecoveryBlendSeconds);
            }

            return canUseEstimated ? handInput.Position : fallbackPos;
        }

        private void StartBlend(float durationSeconds)
        {
            float remaining = _isBlendingPosition
                ? Mathf.Max(0f, _blendDurationSeconds - _blendElapsedSeconds)
                : 0f;
            _blendDurationSeconds = Mathf.Max(remaining, durationSeconds);
            _blendElapsedSeconds = 0f;
            _blendStartPosition = _resolvedPosition;
            _isBlendingPosition = _blendDurationSeconds > 1e-6f;
        }

        private void AdvanceResolvedPosition(Vector3 targetPosition, float dt)
        {
            if (!_isBlendingPosition)
            {
                _resolvedPosition = targetPosition;
                return;
            }

            _blendElapsedSeconds += dt;
            if (_blendElapsedSeconds >= _blendDurationSeconds)
            {
                _isBlendingPosition = false;
                _resolvedPosition = targetPosition;
                return;
            }

            float u = Mathf.Clamp01(_blendElapsedSeconds / _blendDurationSeconds);
            float t = u * u * (3f - 2f * u);
            _resolvedPosition = Vector3.Lerp(_blendStartPosition, targetPosition, t);
        }
    }
}

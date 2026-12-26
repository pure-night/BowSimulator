using UnityEngine;

namespace BowSimulator.Weapons
{
    public sealed class BowAlignmentSolver
    {
        private Vector3 _lastValidSwingAxis = Vector3.up;

        private bool _isBlendingRotation;
        private float _rotBlendElapsed;
        private float _rotBlendDuration;
        private Quaternion _rotBlendStart = Quaternion.identity;
        private float _drawBlendStart;

        private bool _isBlendingPosition;
        private float _posBlendElapsed;
        private float _posBlendDuration;
        private Vector3 _posBlendStart;

        private Vector3 _currentVisibleGripPos;
        private Quaternion _currentVisibleBowRot = Quaternion.identity;
        private float _currentVisibleDrawDist;
        private bool _hasVisibleState;

        public bool IsBlendingRotation => _isBlendingRotation;
        public bool IsBlendingPosition => _isBlendingPosition;
        public bool IsAnyBlendActive => _isBlendingRotation || _isBlendingPosition;

        internal void MoveWithRig(in RigDelta delta)
        {
            _lastValidSwingAxis = delta.Rotation * _lastValidSwingAxis;
            if (_hasVisibleState)
            {
                _currentVisibleGripPos = delta.Point(_currentVisibleGripPos);
                _currentVisibleBowRot = delta.Rotation * _currentVisibleBowRot;
            }
            if (_isBlendingRotation) _rotBlendStart = delta.Rotation * _rotBlendStart;
            if (_isBlendingPosition) _posBlendStart = delta.Point(_posBlendStart);
        }

        public void Reset()
        {
            _lastValidSwingAxis = Vector3.up;
            _isBlendingRotation = false;
            _rotBlendElapsed = 0f;
            _rotBlendDuration = 0f;
            _isBlendingPosition = false;
            _posBlendElapsed = 0f;
            _posBlendDuration = 0f;
            _currentVisibleDrawDist = 0f;
            _hasVisibleState = false;
        }

        public void SetCurrentVisiblePose(Vector3 gripPosition, Quaternion bowRotation, float drawDistanceMeters)
        {
            _currentVisibleGripPos = gripPosition;
            _currentVisibleBowRot = NormalizeQuaternion(bowRotation);
            _currentVisibleDrawDist = Mathf.Max(0f, drawDistanceMeters);
            _hasVisibleState = true;
        }

        public void StartAlignmentBlend(float durationSeconds)
        {
            if (!_hasVisibleState || durationSeconds <= 1e-6f)
            {
                return;
            }

            float remaining = _isBlendingRotation
                ? Mathf.Max(0f, _rotBlendDuration - _rotBlendElapsed)
                : 0f;
            _rotBlendDuration = Mathf.Max(remaining, durationSeconds);
            _rotBlendElapsed = 0f;
            _rotBlendStart = _currentVisibleBowRot;
            _drawBlendStart = _currentVisibleDrawDist;
            _isBlendingRotation = true;
        }

        public void BeginReturnToWrist(float durationSeconds, float reachableDraw)
        {
            StartAlignmentBlend(durationSeconds);
            // A forward sweep cannot retain tension from the previous frame beyond
            // the wrist angle limit. Blend from the last reachable point instead.
            _drawBlendStart = Mathf.Min(_drawBlendStart, reachableDraw);
        }

        public void StartFullPoseRecoveryBlend(float durationSeconds)
        {
            if (!_hasVisibleState || durationSeconds <= 1e-6f)
            {
                return;
            }

            StartAlignmentBlend(durationSeconds);

            float remainingPos = _isBlendingPosition
                ? Mathf.Max(0f, _posBlendDuration - _posBlendElapsed)
                : 0f;
            _posBlendDuration = Mathf.Max(remainingPos, durationSeconds);
            _posBlendElapsed = 0f;
            _posBlendStart = _currentVisibleGripPos;
            _isBlendingPosition = true;
        }

        public static float ComputeTwoHandDrawDistance(
            Vector3 gripPosition,
            Vector3 stringHandPosition,
            WeaponProfile profile)
        {
            float distance = Vector3.Distance(gripPosition, stringHandPosition);
            float h = profile.RestHeightMeters;
            float b = profile.BraceHeightMeters;
            if (distance <= h)
            {
                return 0f;
            }

            float horizontal = Mathf.Sqrt(distance * distance - h * h);
            return Mathf.Max(0f, horizontal - b);
        }

        public static float ComputeWristPoseDrawDistance(
            Vector3 gripPosition,
            Quaternion wristRotation,
            Vector3 stringHandPosition,
            WeaponProfile profile)
        {
            Vector3 restingNock = gripPosition + wristRotation * profile.GetLocalRestingNockPosition();
            Vector3 bowBack = -(wristRotation * Vector3.forward);
            return Mathf.Max(0f, Vector3.Dot(stringHandPosition - restingNock, bowBack));
        }

        public static float ComputeNockedTargetDrawDistance(
            Vector3 gripPosition,
            Quaternion wristRotation,
            Vector3 stringHandPosition,
            float maxDrawMeters,
            WeaponProfile profile)
        {
            float wristDraw = ComputeWristPoseDrawDistance(gripPosition, wristRotation, stringHandPosition, profile);
            float twoHandDraw = ComputeTwoHandDrawDistance(gripPosition, stringHandPosition, profile);
            return Mathf.Clamp(Mathf.Min(wristDraw, twoHandDraw), 0f, maxDrawMeters);
        }

        public void ComputeAlignedTargetPose(
            Vector3 gripPosition,
            Quaternion wristRotation,
            Vector3 stringHandPosition,
            float maxDrawMeters,
            WeaponProfile profile,
            BowInteractionConfig config,
            out Quaternion alignedRotation,
            out float alignedDrawDistanceMeters)
        {
            Vector3 toString = stringHandPosition - gripPosition;
            float distance = toString.magnitude;
            float twoHandDraw = ComputeTwoHandDrawDistance(gripPosition, stringHandPosition, profile);
            float clampedTwoHandDraw = Mathf.Clamp(twoHandDraw, 0f, maxDrawMeters);

            Vector3 nockLocal = profile.GetLocalDrawnNockPosition(clampedTwoHandDraw);
            Vector3 uLocal = nockLocal.normalized;
            Vector3 uWristWorld = (wristRotation * uLocal).normalized;

            if (distance <= 1e-5f)
            {
                alignedRotation = NormalizeQuaternion(wristRotation);
                alignedDrawDistanceMeters = 0f;
                return;
            }

            Vector3 uTargetWorld = toString / distance;
            float dot = Mathf.Clamp(Vector3.Dot(uWristWorld, uTargetWorld), -1f, 1f);
            float swingAngleDeg = Mathf.Acos(dot) * Mathf.Rad2Deg;

            Vector3 cross = Vector3.Cross(uWristWorld, uTargetWorld);
            if (cross.sqrMagnitude > 1e-6f)
            {
                _lastValidSwingAxis = cross.normalized;
            }

            if (swingAngleDeg <= config.MaxAlignmentAngleDegrees + 1e-3f)
            {
                Quaternion delta = Quaternion.FromToRotation(uWristWorld, uTargetWorld);
                alignedRotation = NormalizeQuaternion(delta * wristRotation);
                alignedDrawDistanceMeters = clampedTwoHandDraw;
                return;
            }

            Vector3 axis = cross.sqrMagnitude > 1e-6f
                ? cross.normalized
                : (_lastValidSwingAxis.sqrMagnitude > 1e-6f
                    ? _lastValidSwingAxis
                    : (wristRotation * Vector3.up).normalized);

            Quaternion clampedDelta = Quaternion.AngleAxis(config.MaxAlignmentAngleDegrees, axis);
            alignedRotation = NormalizeQuaternion(clampedDelta * wristRotation);

            Vector3 stringInStoppedBow = Quaternion.Inverse(alignedRotation) * toString;
            float behindStopped = -stringInStoppedBow.z - profile.BraceHeightMeters;
            alignedDrawDistanceMeters = Mathf.Clamp(behindStopped, 0f, maxDrawMeters);
        }

        public BowAlignmentSnapshot EvaluateFrame(
            Vector3 targetGripPosition,
            Quaternion targetBowRotation,
            float targetDrawDistanceMeters,
            float maxDrawMeters,
            NockSide nockSide,
            bool usesRestArrowAxis,
            float deltaTime,
            WeaponProfile profile)
        {
            float dt = Mathf.Max(0f, deltaTime);
            Quaternion normalizedTargetRot = NormalizeQuaternion(targetBowRotation);
            float clampedTargetDraw = Mathf.Clamp(targetDrawDistanceMeters, 0f, maxDrawMeters);

            Vector3 visibleGripPos = targetGripPosition;
            if (_isBlendingPosition && _hasVisibleState)
            {
                _posBlendElapsed += dt;
                if (_posBlendElapsed >= _posBlendDuration)
                {
                    _isBlendingPosition = false;
                }
                else
                {
                    float u = Mathf.Clamp01(_posBlendElapsed / _posBlendDuration);
                    float t = u * u * (3f - 2f * u);
                    visibleGripPos = Vector3.Lerp(_posBlendStart, targetGripPosition, t);
                }
            }

            Quaternion visibleBowRot = normalizedTargetRot;
            float visibleDrawDist = clampedTargetDraw;
            if (_isBlendingRotation && _hasVisibleState)
            {
                _rotBlendElapsed += dt;
                if (_rotBlendElapsed >= _rotBlendDuration)
                {
                    _isBlendingRotation = false;
                }
                else
                {
                    ApplyCurrentAlignment(ref visibleBowRot, ref visibleDrawDist);
                }
            }

            _currentVisibleGripPos = visibleGripPos;
            _currentVisibleBowRot = visibleBowRot;
            _currentVisibleDrawDist = visibleDrawDist;
            _hasVisibleState = true;

            return BuildSnapshot(
                visibleGripPos,
                visibleBowRot,
                visibleDrawDist,
                clampedTargetDraw,
                maxDrawMeters,
                nockSide,
                usesRestArrowAxis,
                profile,
                _isBlendingRotation,
                _isBlendingPosition);
        }

        // Both samples refer to the same instant. Only EvaluateFrame advances time.
        public void ApplyCurrentAlignment(ref Quaternion rotation, ref float draw)
        {
            if (!_isBlendingRotation || !_hasVisibleState || _rotBlendDuration <= 0f) return;
            float u = Mathf.Clamp01(_rotBlendElapsed / _rotBlendDuration);
            float t = u * u * (3f - 2f * u);
            rotation = NormalizeQuaternion(Quaternion.Slerp(_rotBlendStart, rotation, t));
            draw = Mathf.Lerp(_drawBlendStart, draw, t);
        }

        public static BowAlignmentSnapshot BuildSnapshot(
            Vector3 gripPosition,
            Quaternion bowRotation,
            float visibleDrawDistanceMeters,
            float targetDrawDistanceMeters,
            float maxDrawMeters,
            NockSide nockSide,
            bool usesRestArrowAxis,
            WeaponProfile profile,
            bool isBlendingRotation,
            bool isBlendingPosition)
        {
            Quaternion rot = NormalizeQuaternion(bowRotation);
            float safeMaxDraw = Mathf.Max(1e-5f, maxDrawMeters);
            float drawRatio = Mathf.Clamp01(visibleDrawDistanceMeters / safeMaxDraw);
            float targetDrawRatio = Mathf.Clamp01(targetDrawDistanceMeters / safeMaxDraw);

            Vector3 restPos = gripPosition + rot * profile.GetLocalArrowRestPosition(nockSide);
            Vector3 restingNockPos = gripPosition + rot * profile.GetLocalRestingNockPosition();
            Vector3 nockPos = gripPosition + rot * profile.GetLocalDrawnNockPosition(visibleDrawDistanceMeters);

            Vector3 arrowDir;
            if (usesRestArrowAxis && nockSide != NockSide.None)
            {
                Vector3 nockToRest = restPos - nockPos;
                arrowDir = nockToRest.sqrMagnitude > 1e-8f
                    ? nockToRest.normalized
                    : (rot * Vector3.forward).normalized;
            }
            else
            {
                arrowDir = (rot * Vector3.forward).normalized;
            }

            Vector3 tipPos = nockPos + arrowDir * profile.ArrowLengthMeters;

            return new BowAlignmentSnapshot
            {
                GripPosition = gripPosition,
                BowRotation = rot,
                RestPosition = restPos,
                RestingNockPosition = restingNockPos,
                NockPosition = nockPos,
                ArrowTipPosition = tipPos,
                ArrowDirection = arrowDir,
                DrawDistanceMeters = visibleDrawDistanceMeters,
                DrawRatio = drawRatio,
                TargetDrawDistanceMeters = targetDrawDistanceMeters,
                TargetDrawRatio = targetDrawRatio,
                IsAligning = isBlendingRotation,
                IsBlendingRotation = isBlendingRotation,
                IsBlendingPosition = isBlendingPosition
            };
        }

        public static bool CanNockArrow(
            Vector3 gripPosition,
            Quaternion wristRotation,
            Vector3 arrowNockPosition,
            Vector3 arrowForward,
            float maxDrawMeters,
            WeaponProfile profile,
            BowInteractionConfig config)
        {
            Vector3 restingNock = gripPosition + wristRotation * profile.GetLocalRestingNockPosition();
            float distanceToRest = Vector3.Distance(arrowNockPosition, restingNock);
            if (distanceToRest > config.NockSnapRadiusMeters)
            {
                return false;
            }

            Vector3 bowForward = (wristRotation * Vector3.forward).normalized;
            float behindDistance = Vector3.Dot(arrowNockPosition - restingNock, -bowForward);
            float maxBehind = Mathf.Min(
                config.NockMaxBehindMeters,
                maxDrawMeters * BowInteractionConfig.FixedNockMaxBehindDrawRatio);
            if (behindDistance > maxBehind + 1e-6f)
            {
                return false;
            }

            if (arrowForward.sqrMagnitude <= 1e-8f)
            {
                return false;
            }

            float angleDeg = Vector3.Angle(arrowForward.normalized, bowForward);
            return angleDeg <= config.NockMaxAngleDegrees;
        }

        public static NockSide DetermineNockSide(
            Vector3 gripPosition,
            Quaternion wristRotation,
            HandSide bowHand,
            Vector3 arrowNockPosition,
            Vector3 arrowForward,
            WeaponProfile profile,
            BowInteractionConfig config)
        {
            Vector3 dir = arrowForward.sqrMagnitude > 1e-8f
                ? arrowForward.normalized
                : (wristRotation * Vector3.forward).normalized;
            Vector3 midpoint = arrowNockPosition + dir * (profile.ArrowLengthMeters * 0.5f);
            Vector3 bowRight = (wristRotation * Vector3.right).normalized;
            float signedSide = Vector3.Dot(midpoint - gripPosition, bowRight);

            const float DeadzoneFloatEpsilon = 1e-5f;
            if (Mathf.Abs(signedSide) <= config.NockCenterPlaneDeadzoneMeters + DeadzoneFloatEpsilon)
            {
                return bowHand == HandSide.Left ? NockSide.Left : NockSide.Right;
            }

            return signedSide < 0f ? NockSide.Left : NockSide.Right;
        }

        public static void MeasureRetrieveOffsets(
            Vector3 unobstructedGripPosition,
            Quaternion wristRotation,
            Vector3 actualStringHandPosition,
            WeaponProfile profile,
            out float forwardMeters,
            out float sideMeters,
            out float upDownMeters)
        {
            Vector3 restingNock = unobstructedGripPosition + wristRotation * profile.GetLocalRestingNockPosition();
            Vector3 delta = actualStringHandPosition - restingNock;
            forwardMeters = Vector3.Dot(delta, wristRotation * Vector3.forward);
            sideMeters = Mathf.Abs(Vector3.Dot(delta, wristRotation * Vector3.right));
            upDownMeters = Mathf.Abs(Vector3.Dot(delta, wristRotation * Vector3.up));
        }

        public static bool IsWithinRetrieveRearm(
            float forwardMeters,
            float sideMeters,
            float upDownMeters,
            BowInteractionConfig config)
        {
            return forwardMeters <= config.RetrieveRearmMeters
                && sideMeters <= config.RetrieveRearmMeters
                && upDownMeters <= config.RetrieveRearmMeters;
        }

        public static bool ShouldTriggerRetrieve(
            float forwardMeters,
            float sideMeters,
            float upDownMeters,
            BowInteractionConfig config)
        {
            return forwardMeters >= config.RetrieveForwardMeters
                || sideMeters >= config.RetrieveLateralMeters
                || upDownMeters >= config.RetrieveLateralMeters;
        }

        public static Quaternion NormalizeQuaternion(Quaternion q)
        {
            float magSq = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            if (magSq <= 1e-12f)
            {
                return Quaternion.identity;
            }

            float invMag = 1f / Mathf.Sqrt(magSq);
            return new Quaternion(q.x * invMag, q.y * invMag, q.z * invMag, q.w * invMag);
        }
    }
}

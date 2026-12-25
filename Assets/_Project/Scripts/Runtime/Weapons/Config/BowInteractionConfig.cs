using UnityEngine;

namespace BowSimulator.Weapons
{
    [CreateAssetMenu(
        fileName = "BowInteractionConfig",
        menuName = "BowSimulator/Weapons/Bow Interaction Config")]
    public sealed class BowInteractionConfig : ScriptableObject
    {
        public const int MinPersonalMaxDrawCm = 45;
        public const int MaxPersonalMaxDrawCm = 70;
        public const int DefaultPersonalMaxDrawCm = 55;
        public const float MinPersonalMaxDrawMeters = 0.45f;
        public const float MaxPersonalMaxDrawMeters = 0.70f;
        public const float DefaultPersonalMaxDrawMeters = 0.55f;
        public const float FixedNockMaxBehindDrawRatio = 0.042f;
        public const float FixedMinDrawRatio = 0.05f;

        [Header("2.1 Grip Input Thresholds")]
        [SerializeField] private float _gripPressThreshold = 0.60f;
        [SerializeField] private float _gripReleaseThreshold = 0.40f;

        [Header("2.4 Grab Ranges (meters)")]
        [SerializeField] private float _bowHandoffRangeMeters = 0.08f;
        [SerializeField] private float _stringGrabRangeMeters = 0.06f;
        [SerializeField] private float _arrowGrabRangeMeters = 0.08f;
        [SerializeField] private float _groundBowGrabRangeMeters = 0.12f;
        [SerializeField] private float _groundQuiverGrabRangeMeters = 0.08f;
        [SerializeField] private float _simultaneousGrabTieToleranceMeters = 0.001f;

        [Header("2.5 Virtual Hand, Ghost Controller & Wall Block")]
        [SerializeField] private float _handColliderRadiusMeters = 0.04f;
        [SerializeField] private float _ghostShowOffsetMeters = 0.05f;
        [SerializeField] private float _ghostHideOffsetMeters = 0.03f;
        [SerializeField] private float _ghostFadeDurationSeconds = 0.10f;
        [SerializeField] private float _obstacleBlockStartOffsetMeters = 0.05f;
        [SerializeField] private float _obstacleBlockEndOffsetMeters = 0.03f;
        [SerializeField] private float _arrowTipBlockStartExtraMeters = 0.01f;
        [SerializeField] private float _arrowTipBlockEndExtraMeters = 0.02f;

        [Header("3.2 & 3.3 Nocking and Retrieving")]
        [SerializeField] private float _nockSnapRadiusMeters = 0.04f;
        [SerializeField] private float _nockMaxBehindMeters = 0.019f;
        [SerializeField] private float _nockMaxAngleDegrees = 35.0f;
        [SerializeField] private float _nockCenterPlaneDeadzoneMeters = 0.005f;
        [SerializeField] private float _nockSnapBlendSeconds = 0.10f;
        [SerializeField] private float _retrieveForwardMeters = 0.08f;
        [SerializeField] private float _retrieveLateralMeters = 0.08f;
        [SerializeField] private float _retrieveRearmMeters = 0.06f;
        [SerializeField] private float _retrieveRenockCooldownSeconds = 0.30f;

        [Header("3.4 & 3.7 Two-Hand Alignment (N9) & String Return")]
        [SerializeField] private float _alignmentBlendSeconds = 0.20f;
        [SerializeField] private float _maxAlignmentAngleDegrees = 60.0f;
        [SerializeField] private float _stringReturnFireSeconds = 0.08f;
        [SerializeField] private float _stringReturnCancelSeconds = 0.40f;
        [SerializeField] private float _maxDrawHapticResetRatio = 0.95f;

        [Header("6.3 Tracking & Occlusion")]
        [SerializeField] private float _cheekZoneRadiusMeters = 0.35f;
        [SerializeField] private float _cheekOcclusionLimitSeconds = 5.0f;
        [SerializeField] private float _outerOcclusionLimitSeconds = 0.5f;
        [SerializeField] private float _trackingRecoveryConfirmSeconds = 0.10f;
        [SerializeField] private float _trackingRecoveryBlendSeconds = 0.10f;
        [SerializeField] private float _occludedMaxDeviationMeters = 0.30f;
        [SerializeField] private float _occludedMaxSpeedMetersPerSecond = 3.0f;

        [Header("6.6 Safety Lock Release")]
        [SerializeField] private float _lockReleaseRadiusMeters = 0.10f;
        [SerializeField] private float _lockReleaseHoldSeconds = 0.20f;
        [SerializeField] private float _lockReleaseBlendSeconds = 0.10f;

        [Header("2.3 & 4.6 Drop & Embedded Arrow")]
        [SerializeField] private float _maxDropSpeedMetersPerSecond = 3.0f;
        [SerializeField] private float _embeddedArrowMaxLateralDeviationMeters = 0.30f;

        public float GripPressThreshold => _gripPressThreshold;
        public float GripReleaseThreshold => _gripReleaseThreshold;
        public float BowHandoffRangeMeters => _bowHandoffRangeMeters;
        public float StringGrabRangeMeters => _stringGrabRangeMeters;
        public float ArrowGrabRangeMeters => _arrowGrabRangeMeters;
        public float GroundBowGrabRangeMeters => _groundBowGrabRangeMeters;
        public float GroundQuiverGrabRangeMeters => _groundQuiverGrabRangeMeters;
        public float SimultaneousGrabTieToleranceMeters => _simultaneousGrabTieToleranceMeters;
        public float HandColliderRadiusMeters => _handColliderRadiusMeters;
        public float GhostShowOffsetMeters => _ghostShowOffsetMeters;
        public float GhostHideOffsetMeters => _ghostHideOffsetMeters;
        public float GhostFadeDurationSeconds => _ghostFadeDurationSeconds;
        public float ObstacleBlockStartOffsetMeters => _obstacleBlockStartOffsetMeters;
        public float ObstacleBlockEndOffsetMeters => _obstacleBlockEndOffsetMeters;
        public float ArrowTipBlockStartExtraMeters => _arrowTipBlockStartExtraMeters;
        public float ArrowTipBlockEndExtraMeters => _arrowTipBlockEndExtraMeters;
        public float NockSnapRadiusMeters => _nockSnapRadiusMeters;
        public float NockMaxBehindMeters => _nockMaxBehindMeters;
        public float NockMaxAngleDegrees => _nockMaxAngleDegrees;
        public float NockCenterPlaneDeadzoneMeters => _nockCenterPlaneDeadzoneMeters;
        public float NockSnapBlendSeconds => _nockSnapBlendSeconds;
        public float RetrieveForwardMeters => _retrieveForwardMeters;
        public float RetrieveLateralMeters => _retrieveLateralMeters;
        public float RetrieveRearmMeters => _retrieveRearmMeters;
        public float RetrieveRenockCooldownSeconds => _retrieveRenockCooldownSeconds;
        public float AlignmentBlendSeconds => _alignmentBlendSeconds;
        public float MaxAlignmentAngleDegrees => _maxAlignmentAngleDegrees;
        public float StringReturnFireSeconds => _stringReturnFireSeconds;
        public float StringReturnCancelSeconds => _stringReturnCancelSeconds;
        public float MaxDrawHapticResetRatio => _maxDrawHapticResetRatio;
        public float CheekZoneRadiusMeters => _cheekZoneRadiusMeters;
        public float CheekOcclusionLimitSeconds => _cheekOcclusionLimitSeconds;
        public float OuterOcclusionLimitSeconds => _outerOcclusionLimitSeconds;
        public float TrackingRecoveryConfirmSeconds => _trackingRecoveryConfirmSeconds;
        public float TrackingRecoveryBlendSeconds => _trackingRecoveryBlendSeconds;
        public float OccludedMaxDeviationMeters => _occludedMaxDeviationMeters;
        public float OccludedMaxSpeedMetersPerSecond => _occludedMaxSpeedMetersPerSecond;
        public float LockReleaseRadiusMeters => _lockReleaseRadiusMeters;
        public float LockReleaseHoldSeconds => _lockReleaseHoldSeconds;
        public float LockReleaseBlendSeconds => _lockReleaseBlendSeconds;
        public float MaxDropSpeedMetersPerSecond => _maxDropSpeedMetersPerSecond;
        public float EmbeddedArrowMaxLateralDeviationMeters => _embeddedArrowMaxLateralDeviationMeters;

        public static BowInteractionConfig CreateDefault()
        {
            return CreateInstance<BowInteractionConfig>();
        }

        public void SetGripThresholds(float pressThreshold, float releaseThreshold)
        {
            _gripPressThreshold = Mathf.Clamp(pressThreshold, 0.5f, 0.8f);
            float maxRelease = Mathf.Min(0.5f, _gripPressThreshold - 0.1f);
            _gripReleaseThreshold = Mathf.Clamp(releaseThreshold, 0.2f, maxRelease);
        }
    }
}

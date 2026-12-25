using UnityEngine;

namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 박힌 화살 뽑기 진행 갱신 결과 (§4.6, §2.3 H12, H23).
    /// </summary>
    public readonly struct FieldArrowPullUpdateResult
    {
        public FieldArrowPullStatus Status { get; }
        public int ArrowId { get; }
        public float CurrentPullDistanceMeters { get; }
        public float RequiredPullDistanceMeters { get; }
        public float NormalizedProgress { get; }
        public float OffAxisDeviationMeters { get; }
        public float AlignDurationSeconds { get; }
        public Transform VisualRoot { get; }
        public ArrowFlightController FlightController { get; }

        public FieldArrowPullUpdateResult(
            FieldArrowPullStatus status,
            int arrowId,
            float currentPullDistanceMeters,
            float requiredPullDistanceMeters,
            float normalizedProgress,
            float offAxisDeviationMeters,
            float alignDurationSeconds,
            Transform visualRoot,
            ArrowFlightController flightController)
        {
            Status = status;
            ArrowId = arrowId;
            CurrentPullDistanceMeters = currentPullDistanceMeters;
            RequiredPullDistanceMeters = requiredPullDistanceMeters;
            NormalizedProgress = normalizedProgress;
            OffAxisDeviationMeters = offAxisDeviationMeters;
            AlignDurationSeconds = alignDurationSeconds;
            VisualRoot = visualRoot;
            FlightController = flightController;
        }
    }
}

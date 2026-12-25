using UnityEngine;

namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 현장 화살 쥐기 시도 결과.
    /// 박힌 화살은 뽑기 시작(<see cref="FieldArrowGrabOutcome.StartedPullOut"/>),
    /// 떨어진 화살은 즉시 회수(<see cref="FieldArrowGrabOutcome.RecoveredImmediately"/>)를 반환한다.
    /// </summary>
    public readonly struct FieldArrowGrabResult
    {
        public FieldArrowGrabOutcome Outcome { get; }
        public int ArrowId { get; }
        public FieldArrowState CurrentState { get; }
        public float RequiredPullDistanceMeters { get; }
        public float AlignDurationSeconds { get; }
        public Transform VisualRoot { get; }
        public ArrowFlightController FlightController { get; }

        public bool IsAccepted => Outcome != FieldArrowGrabOutcome.Rejected;

        public FieldArrowGrabResult(
            FieldArrowGrabOutcome outcome,
            int arrowId,
            FieldArrowState currentState,
            float requiredPullDistanceMeters,
            float alignDurationSeconds,
            Transform visualRoot,
            ArrowFlightController flightController)
        {
            Outcome = outcome;
            ArrowId = arrowId;
            CurrentState = currentState;
            RequiredPullDistanceMeters = requiredPullDistanceMeters;
            AlignDurationSeconds = alignDurationSeconds;
            VisualRoot = visualRoot;
            FlightController = flightController;
        }
    }
}

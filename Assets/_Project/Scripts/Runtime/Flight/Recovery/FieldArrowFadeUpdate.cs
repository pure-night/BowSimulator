using UnityEngine;

namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 60발 초과 화살의 0.3초 페이드 진행 통지 데이터 (§4.6, B7).
    /// </summary>
    public readonly struct FieldArrowFadeUpdate
    {
        public int ArrowId { get; }
        public Transform VisualRoot { get; }
        public ArrowFlightController FlightController { get; }
        public float NormalizedAlpha { get; }
        public float ElapsedSeconds { get; }
        public float DurationSeconds { get; }

        public FieldArrowFadeUpdate(
            int arrowId,
            Transform visualRoot,
            ArrowFlightController flightController,
            float normalizedAlpha,
            float elapsedSeconds,
            float durationSeconds)
        {
            ArrowId = arrowId;
            VisualRoot = visualRoot;
            FlightController = flightController;
            NormalizedAlpha = normalizedAlpha;
            ElapsedSeconds = elapsedSeconds;
            DurationSeconds = durationSeconds;
        }
    }
}

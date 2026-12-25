using UnityEngine;

namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 특정 화살 ID의 현재 관리 상태를 외부에서 읽기 전용으로 조회할 때 반환하는 스냅샷.
    /// </summary>
    public readonly struct FieldArrowSnapshot
    {
        public int ArrowId { get; }
        public FieldArrowState State { get; }
        public float PlacedTimeSeconds { get; }
        public long ReleaseSequence { get; }
        public float EmbedDepthMeters { get; }
        public float FadeAlpha { get; }
        public Transform VisualRoot { get; }
        public ArrowFlightController FlightController { get; }

        public bool IsCountedTowardLimit =>
            State == FieldArrowState.Embedded || State == FieldArrowState.Dropped;

        public bool IsGrabbable =>
            State == FieldArrowState.Embedded || State == FieldArrowState.Dropped;

        public FieldArrowSnapshot(
            int arrowId,
            FieldArrowState state,
            float placedTimeSeconds,
            long releaseSequence,
            float embedDepthMeters,
            float fadeAlpha,
            Transform visualRoot,
            ArrowFlightController flightController)
        {
            ArrowId = arrowId;
            State = state;
            PlacedTimeSeconds = placedTimeSeconds;
            ReleaseSequence = releaseSequence;
            EmbedDepthMeters = embedDepthMeters;
            FadeAlpha = fadeAlpha;
            VisualRoot = visualRoot;
            FlightController = flightController;
        }
    }
}

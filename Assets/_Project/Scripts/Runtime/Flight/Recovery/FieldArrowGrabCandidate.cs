using UnityEngine;

namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 빈손 위치 기준 회수 가능한 현장 화살 후보 조회 결과 (§2.4, §4.6).
    /// </summary>
    public readonly struct FieldArrowGrabCandidate
    {
        public int ArrowId { get; }
        public FieldArrowState State { get; }
        public Vector3 ClosestShaftPoint { get; }
        public float DistanceMeters { get; }
        public Vector3 ShaftNockPosition { get; }
        public Vector3 ShaftTipPosition { get; }
        public Transform VisualRoot { get; }
        public ArrowFlightController FlightController { get; }

        public FieldArrowGrabCandidate(
            int arrowId,
            FieldArrowState state,
            Vector3 closestShaftPoint,
            float distanceMeters,
            Vector3 shaftNockPosition,
            Vector3 shaftTipPosition,
            Transform visualRoot,
            ArrowFlightController flightController)
        {
            ArrowId = arrowId;
            State = state;
            ClosestShaftPoint = closestShaftPoint;
            DistanceMeters = distanceMeters;
            ShaftNockPosition = shaftNockPosition;
            ShaftTipPosition = shaftTipPosition;
            VisualRoot = visualRoot;
            FlightController = flightController;
        }
    }
}

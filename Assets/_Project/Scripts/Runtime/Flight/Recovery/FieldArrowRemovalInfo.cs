using UnityEngine;

namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 화살이 현장 관리 대상에서 최종 제거될 때 외부(오브젝트 풀, 아트 등)에 전달하는 통지 데이터.
    /// </summary>
    public readonly struct FieldArrowRemovalInfo
    {
        public int ArrowId { get; }
        public FieldArrowRemovalReason Reason { get; }
        public Transform VisualRoot { get; }
        public ArrowFlightController FlightController { get; }
        public bool WasCountedBeforeRemoval { get; }

        public FieldArrowRemovalInfo(
            int arrowId,
            FieldArrowRemovalReason reason,
            Transform visualRoot,
            ArrowFlightController flightController,
            bool wasCountedBeforeRemoval)
        {
            ArrowId = arrowId;
            Reason = reason;
            VisualRoot = visualRoot;
            FlightController = flightController;
            WasCountedBeforeRemoval = wasCountedBeforeRemoval;
        }
    }
}

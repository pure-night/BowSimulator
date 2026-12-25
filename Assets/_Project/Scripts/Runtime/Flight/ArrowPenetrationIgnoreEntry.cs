using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 관통 직후 반대쪽 면에서 1cm 떨어질 때까지 해당 Collider를 임시 무시하기 위한 항목 (§4.4).
    /// </summary>
    public struct ArrowPenetrationIgnoreEntry
    {
        public Collider Collider;
        public Vector3 ExitPoint;

        public ArrowPenetrationIgnoreEntry(Collider collider, Vector3 exitPoint)
        {
            Collider = collider;
            ExitPoint = exitPoint;
        }
    }
}

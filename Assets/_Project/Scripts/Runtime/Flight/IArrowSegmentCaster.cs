using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 화살 비행과 조준 보조 예측이 동일한 선분 충돌 검사를 공유하기 위한 인터페이스 (§4.2, §4.3).
    /// 런타임 기본 구현은 실제 Unity Physics를 사용하는 <see cref="UnityPhysicsSegmentCaster"/>이다.
    /// </summary>
    public interface IArrowSegmentCaster
    {
        /// <summary>
        /// 시작점에서 끝점까지의 선분에서 무시 대상을 제외한 가장 가까운 충돌을 찾는다.
        /// </summary>
        bool TryCastSegment(
            Vector3 startPoint,
            Vector3 endPoint,
            int layerMask,
            in ArrowSurfaceMaterialSpec defaultMaterialSpec,
            Collider[] selfIgnoredColliders,
            ArrowPenetrationIgnoreEntry[] penetrationIgnores,
            int penetrationIgnoreCount,
            out ArrowSegmentHit hit);

        /// <summary>
        /// 관통 시 해당 Collider의 반대쪽 면(출구 지점)을 계산한다.
        /// </summary>
        Vector3 FindPenetrationExitPoint(
            Collider collider,
            Vector3 entryPoint,
            Vector3 incomingDirection,
            float thicknessMeters,
            float cosTheta);
    }
}

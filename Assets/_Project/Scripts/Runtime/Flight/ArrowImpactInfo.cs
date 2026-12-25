using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 최초 및 후속 충돌 발생 시 외부 시스템(점수판, 파편 VFX, 회수 등)에 전달하는 불변 충돌 통지 데이터.
    /// </summary>
    public readonly struct ArrowImpactInfo
    {
        /// <summary>0부터 시작하는 충돌 순번 (0 = 최초 충돌, 1 이상 = 후속 충돌).</summary>
        public int ImpactIndex { get; }

        /// <summary>최초 충돌 여부.</summary>
        public bool IsFirstImpact => ImpactIndex == 0;

        /// <summary>충돌 판정 결과 (박힘, 튕김, 관통, 떨어짐).</summary>
        public ArrowImpactOutcome Outcome { get; }

        /// <summary>충돌한 표면 재질 분류.</summary>
        public ArrowSurfaceKind SurfaceKind { get; }

        /// <summary>충돌한 표면의 ScriptableObject 에셋 (미지정 Collider면 null).</summary>
        public ArrowSurfaceMaterialData SurfaceMaterial { get; }

        /// <summary>충돌한 표면 표지 컴포넌트 (미지정 Collider면 null).</summary>
        public ArrowSurfaceCollider SurfaceCollider { get; }

        /// <summary>충돌한 Unity Collider (순수 EditMode 해석 검사에서는 null일 수 있음).</summary>
        public Collider HitCollider { get; }

        /// <summary>촉이 표면에 닿은 월드 좌표.</summary>
        public Vector3 HitPoint { get; }

        /// <summary>충돌 지점의 표면 법선.</summary>
        public Vector3 HitNormal { get; }

        /// <summary>충돌 직전의 정규화된 화살 진행 방향.</summary>
        public Vector3 IncomingDirection { get; }

        /// <summary>충돌 직전 속력 (m/s).</summary>
        public float IncomingSpeed { get; }

        /// <summary>충돌 직전 운동 에너지 (J).</summary>
        public float IncomingEnergyJoules { get; }

        /// <summary>입사각 θ (도 단위, 0도=정면, 90도=표면과 나란함).</summary>
        public float IncidentAngleDegrees { get; }

        /// <summary>충돌 직후 잔여 속력 (m/s).</summary>
        public float RemainingSpeed { get; }

        /// <summary>충돌 직후 잔여 에너지 (J).</summary>
        public float RemainingEnergyJoules { get; }

        /// <summary>박힘 시 화살 방향을 따라 들어간 깊이 (m). 박힘이 아니면 0.</summary>
        public float EmbedDepthMeters { get; }

        /// <summary>박힘 시 최종 촉 월드 위치 (HitPoint + IncomingDirection * EmbedDepthMeters).</summary>
        public Vector3 EmbeddedTipPosition { get; }

        /// <summary>관통 시 판 반대쪽 출구 월드 위치.</summary>
        public Vector3 ExitPoint { get; }

        /// <summary>충돌 후 속도 벡터 (튕김·관통은 후속 비행 속도, 떨어짐은 이탈 속도, 박힘은 0).</summary>
        public Vector3 OutgoingVelocity { get; }

        /// <summary>발사 순간의 촉 월드 위치.</summary>
        public Vector3 LaunchTipPosition { get; }

        /// <summary>발사 순간 촉에서 맞은 지점까지의 3차원 직선거리 (m, §5.3 점수판 거리용).</summary>
        public float DirectDistanceFromLaunchMeters { get; }

        /// <summary>발사 후 충돌 시각 (초).</summary>
        public float FlightTimeAtImpact { get; }

        /// <summary>이 충돌 이전에 이미 한 번 이상 튕긴 적이 있는지 여부 (§5.3 N6 판정용).</summary>
        public bool HasRicochetedPreviously { get; }

        /// <summary>이 충돌 이후 누적 튕김 횟수.</summary>
        public int RicochetCountAfterImpact { get; }

        /// <summary>이 충돌 이전에 이미 한 번 이상 관통한 적이 있는지 여부.</summary>
        public bool HasPenetratedPreviously { get; }

        /// <summary>튕김 잔여 에너지 부족(<0.5J) 또는 4회차 튕김으로 인해 떨어짐으로 전환되었는지 여부.</summary>
        public bool WasConvertedFromRicochet { get; }

        public ArrowImpactInfo(
            int impactIndex,
            ArrowImpactOutcome outcome,
            ArrowSurfaceKind surfaceKind,
            ArrowSurfaceMaterialData surfaceMaterial,
            ArrowSurfaceCollider surfaceCollider,
            Collider hitCollider,
            Vector3 hitPoint,
            Vector3 hitNormal,
            Vector3 incomingDirection,
            float incomingSpeed,
            float incomingEnergyJoules,
            float incidentAngleDegrees,
            float remainingSpeed,
            float remainingEnergyJoules,
            float embedDepthMeters,
            Vector3 embeddedTipPosition,
            Vector3 exitPoint,
            Vector3 outgoingVelocity,
            Vector3 launchTipPosition,
            float flightTimeAtImpact,
            bool hasRicochetedPreviously,
            int ricochetCountAfterImpact,
            bool hasPenetratedPreviously,
            bool wasConvertedFromRicochet)
        {
            ImpactIndex = impactIndex;
            Outcome = outcome;
            SurfaceKind = surfaceKind;
            SurfaceMaterial = surfaceMaterial;
            SurfaceCollider = surfaceCollider;
            HitCollider = hitCollider;
            HitPoint = hitPoint;
            HitNormal = hitNormal;
            IncomingDirection = incomingDirection;
            IncomingSpeed = incomingSpeed;
            IncomingEnergyJoules = incomingEnergyJoules;
            IncidentAngleDegrees = incidentAngleDegrees;
            RemainingSpeed = remainingSpeed;
            RemainingEnergyJoules = remainingEnergyJoules;
            EmbedDepthMeters = embedDepthMeters;
            EmbeddedTipPosition = embeddedTipPosition;
            ExitPoint = exitPoint;
            OutgoingVelocity = outgoingVelocity;
            LaunchTipPosition = launchTipPosition;
            DirectDistanceFromLaunchMeters = Vector3.Distance(launchTipPosition, hitPoint);
            FlightTimeAtImpact = flightTimeAtImpact;
            HasRicochetedPreviously = hasRicochetedPreviously;
            RicochetCountAfterImpact = ricochetCountAfterImpact;
            HasPenetratedPreviously = hasPenetratedPreviously;
            WasConvertedFromRicochet = wasConvertedFromRicochet;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>상세 명세 5.1·5.2의 배치 좌표입니다. 사선 중앙 바닥이 원점, +Z가 표적 쪽입니다.</summary>
    public static class RangeLayout
    {
        public const float TargetCenterHeight = 1.3f;
        public const float TargetThickness = 0.25f;
        public const float ThinBoardThickness = 0.01f;
        public const float ThinBoardSize = 0.6f;
        public const float WoodBoxSize = 0.6f;
        public const float RockSize = 0.8f;
        public const float ScoreboardWidth = 2.4f;
        public const float ScoreboardHeight = 1.6f;
        public const float RackWidth = 1.2f;
        public const float RackHeight = 1.25f;
        public const float FenceHeight = 0.9f;

        /// <summary>과녁 그림 한 장이 덮는 폭 ÷ 과녁 지름입니다. 가장 큰 몸체 비율(5m)과 같습니다.</summary>
        public const float FaceTextureSpan = 1.25f;

        public static readonly Vector3 StartPosition = new Vector3(-2f, 0f, -4.2f);
        public static readonly Vector3 RackPosition = new Vector3(-2f, 0f, -3f);
        public static readonly Vector3 PerformancePosition = new Vector3(0f, 0f, -6f);
        public static readonly Vector3 ScoreboardCenter = new Vector3(5f, 1.6f, 1.5f);
        public static readonly Vector3 ScoreboardLookPoint = new Vector3(0f, 1.6f, -1f);
        public static readonly Vector3 RockCenter = new Vector3(-12f, RockSize * 0.5f, 8f);
        public static readonly Vector3 ThinBoardCenter = new Vector3(-10f, 1.2f, 8f);
        public static readonly Vector3 WoodBoxCenter = new Vector3(-8f, 0.9f, 8f);

        /// <summary>사격장 구역입니다. 벗어난 화살은 사라지고 장비는 복귀합니다.</summary>
        public static readonly Vector3 RangeMin = new Vector3(-18f, -2f, -10f);
        public static readonly Vector3 RangeMax = new Vector3(16f, 80f, 62f);

        /// <summary>걷는 구역입니다. 울타리가 이 경계에 있습니다. Y는 쓰지 않습니다.</summary>
        public static readonly Vector3 WalkMin = new Vector3(-17.5f, 0f, -9.5f);
        public static readonly Vector3 WalkMax = new Vector3(15.5f, 0f, 52f);

        private static readonly TargetSpec[] TargetSpecs =
        {
            new TargetSpec(5, -4f, 0.40f, 0.50f),
            new TargetSpec(10, -2f, 0.40f, 0.50f),
            new TargetSpec(20, 0f, 0.60f, 0.70f),
            new TargetSpec(30, 3f, 0.80f, 0.90f),
            new TargetSpec(50, 8f, 1.22f, 1.32f)
        };

        public static IReadOnlyList<TargetSpec> Targets => TargetSpecs;
    }
}

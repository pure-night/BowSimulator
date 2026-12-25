using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>
    /// 장궁의 기준 치수와 휨 계산입니다. 그립 중심이 원점, +Y가 위, +Z가 전방입니다.
    /// 시위 길이를 일정하게 두고 활대가 얼마나 휘어야 하는지를 구합니다.
    /// </summary>
    public static class LongbowShape
    {
        public const float OverallLength = 1.70f;
        public const float BraceHeight = 0.16f;
        public const float NockHeight = 0.04f;
        public const float RestSideOffset = 0.015f;
        public const float LimbStartHeight = 0.11f;
        public const float StringTipHeight = 0.83f;
        public const float MaxVisualDraw = 0.72f;
        public const int LimbBoneCount = 6;

        private const int SolveIterations = 22;
        private const float MaxExtraBend = 2.4f;

        // 활대 뿌리보다 가운데와 끝이 조금 더 휘는 장궁의 휨입니다. 합은 1입니다.
        private static readonly float[] BendWeights = { 0.10f, 0.16f, 0.19f, 0.20f, 0.19f, 0.16f };

        /// <summary>시위를 걸어 둔 상태에서 활대 뿌리부터 끝까지 꺾이는 각도(rad)입니다.</summary>
        public static readonly float BracedBend =
            2f * Mathf.Atan2(BraceHeight, StringTipHeight - LimbStartHeight);

        /// <summary>활대 뿌리에서 시위 홈까지의 곡선 길이입니다.</summary>
        public static readonly float LimbLength =
            BracedBend * new Vector2(StringTipHeight - LimbStartHeight, BraceHeight).magnitude
            / (2f * Mathf.Sin(BracedBend * 0.5f));

        /// <summary>시위의 전체 길이입니다. 당겨도 바뀌지 않습니다.</summary>
        public const float StringLength = StringTipHeight * 2f;

        public static float GetBendWeight(int boneIndex)
        {
            return BendWeights[boneIndex];
        }

        /// <summary>쉬는 상태 위쪽 활대의 중심선 위치입니다. 아래쪽은 Y만 반대입니다.</summary>
        public static Vector3 GetBracedPoint(float arcLength)
        {
            float curvature = BracedBend / LimbLength;
            float angle = curvature * arcLength;
            return new Vector3(
                0f,
                LimbStartHeight + Mathf.Sin(angle) / curvature,
                -(1f - Mathf.Cos(angle)) / curvature);
        }

        /// <summary>쉬는 상태 위쪽 활대가 수직에서 뒤로 기운 각도(rad)입니다.</summary>
        public static float GetBracedAngle(float arcLength)
        {
            return BracedBend * arcLength / LimbLength;
        }

        public static Vector3 GetNockPoint(float drawMeters)
        {
            return new Vector3(0f, NockHeight, -BraceHeight - drawMeters);
        }

        public static Vector3 GetRestPoint(ArrowSide side)
        {
            return new Vector3(side == ArrowSide.Left ? -RestSideOffset : RestSideOffset, NockHeight, 0f);
        }

        /// <summary>추가로 extraBend(rad)만큼 휜 위쪽 시위 홈의 위치입니다.</summary>
        public static Vector3 GetStringTip(float extraBend)
        {
            Vector3 position = GetBracedPoint(0f);
            float accumulated = 0f;
            float step = LimbLength / LimbBoneCount;
            for (int i = 0; i < LimbBoneCount; i++)
            {
                accumulated += extraBend * BendWeights[i];
                Vector3 segment = GetBracedPoint(step * (i + 1)) - GetBracedPoint(step * i);
                float sin = Mathf.Sin(accumulated);
                float cos = Mathf.Cos(accumulated);
                position += new Vector3(
                    0f,
                    segment.y * cos + segment.z * sin,
                    segment.z * cos - segment.y * sin);
            }

            return position;
        }

        /// <summary>당김 거리(m)에서 시위 길이가 유지되는 활대의 추가 휨(rad)을 구합니다.</summary>
        public static float SolveExtraBend(float drawMeters)
        {
            float draw = Mathf.Clamp(drawMeters, 0f, MaxVisualDraw);
            if (draw <= 0f)
            {
                return 0f;
            }

            Vector3 nock = GetNockPoint(draw);
            float low = 0f;
            float high = MaxExtraBend;
            for (int i = 0; i < SolveIterations; i++)
            {
                float middle = (low + high) * 0.5f;
                if (GetStringPathLength(middle, nock) > StringLength)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return (low + high) * 0.5f;
        }

        public static float GetStringPathLength(float extraBend, Vector3 nock)
        {
            Vector3 upper = GetStringTip(extraBend);
            Vector3 lower = new Vector3(upper.x, -upper.y, upper.z);
            return Vector3.Distance(upper, nock) + Vector3.Distance(lower, nock);
        }

        /// <summary>X축 둘레 회전입니다. 양수면 위(+Y)가 앞(+Z)으로 기웁니다.</summary>
        public static Quaternion RotateAroundX(float radians)
        {
            return new Quaternion(Mathf.Sin(radians * 0.5f), 0f, 0f, Mathf.Cos(radians * 0.5f));
        }
    }
}

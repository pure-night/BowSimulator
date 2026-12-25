using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>왼손 기준 손가락 각도(도)와 엄지 관절 위치입니다. 손가락은 검지, 중지, 약지, 새끼 순서입니다.</summary>
    public sealed class GloveFingerPose
    {
        private GloveFingerPose(float[,] curl, float[] spread, Vector3[] thumbPoints)
        {
            Curl = curl;
            Spread = spread;
            ThumbPoints = thumbPoints;
        }

        /// <summary>마디마다 손바닥 쪽으로 굽힌 각도입니다.</summary>
        public float[,] Curl { get; }

        /// <summary>위아래로 벌린 각도입니다. 양수가 엄지 쪽입니다.</summary>
        public float[] Spread { get; }

        /// <summary>엄지의 첫 관절, 둘째 관절, 끝입니다.</summary>
        public Vector3[] ThumbPoints { get; }

        public static GloveFingerPose Get(HandPose pose)
        {
            switch (pose)
            {
                case HandPose.Fist:
                    return new GloveFingerPose(
                        new[,] { { 74f, 92f, 62f }, { 76f, 94f, 62f }, { 78f, 94f, 62f }, { 80f, 92f, 60f } },
                        new[] { 0f, 0f, 0f, 0f },
                        Thumb(0.006f, 0.024f, -0.014f, 0.027f, 0.018f, 0.012f, 0.031f, 0.008f, 0.033f));
                case HandPose.Point:
                    return new GloveFingerPose(
                        new[,] { { 4f, 4f, 3f }, { 78f, 94f, 60f }, { 80f, 94f, 60f }, { 82f, 92f, 58f } },
                        new[] { 2f, 0f, 0f, 0f },
                        Thumb(0.004f, 0.025f, -0.014f, 0.022f, 0.016f, 0.012f, 0.026f, 0.004f, 0.032f));
                case HandPose.BowGrip:
                    return new GloveFingerPose(
                        new[,] { { 58f, 86f, 40f }, { 58f, 86f, 40f }, { 60f, 86f, 40f }, { 60f, 84f, 40f } },
                        new[] { 0f, 0f, 0f, 0f },
                        Thumb(0.010f, 0.0225f, -0.0270f, 0.0265f, 0.0215f, -0.0050f, 0.0300f, 0.0205f, 0.0180f));
                case HandPose.ArrowPinch:
                    return new GloveFingerPose(
                        new[,] { { 34f, 46f, 26f }, { 60f, 70f, 40f }, { 70f, 80f, 50f }, { 76f, 82f, 52f } },
                        new[] { 4f, 0f, 0f, 0f },
                        Thumb(0.004f, 0.028f, -0.014f, 0.016f, 0.029f, 0.014f, 0.023f, 0.026f, 0.036f));
                case HandPose.StringDraw:
                    return new GloveFingerPose(
                        new[,] { { 12f, 86f, 62f }, { 8f, 88f, 62f }, { 12f, 88f, 60f }, { 62f, 80f, 50f } },
                        new[] { 7f, -4f, -4f, 0f },
                        Thumb(0.002f, 0.022f, -0.016f, 0.012f, 0.014f, 0.008f, 0.014f, 0.002f, 0.026f));
                default:
                    return new GloveFingerPose(
                        new[,] { { 8f, 8f, 6f }, { 6f, 8f, 6f }, { 8f, 9f, 7f }, { 10f, 10f, 8f } },
                        new[] { 7f, 2f, -4f, -10f },
                        Thumb(0.000f, 0.036f, -0.022f, 0.006f, 0.050f, -0.002f, 0.010f, 0.060f, 0.018f));
            }
        }

        private static Vector3[] Thumb(
            float ax, float ay, float az, float bx, float by, float bz, float cx, float cy, float cz)
        {
            return new[] { new Vector3(ax, ay, az), new Vector3(bx, by, bz), new Vector3(cx, cy, cz) };
        }
    }
}

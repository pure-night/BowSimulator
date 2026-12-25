using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>
    /// 생성기용 순수 계산입니다. 유니티 엔진의 네이티브 호출을 쓰지 않아
    /// 편집기 밖에서도 모양을 검사할 수 있습니다.
    /// </summary>
    public static class ArtMath
    {
        public const float Tau = Mathf.PI * 2f;

        /// <summary>길이를 1로 맞춥니다. Vector3.normalized와 달리 1mm보다 작은 면의 법선도 0이 되지 않습니다.</summary>
        public static Vector3 Direction(Vector3 vector)
        {
            float length = vector.magnitude;
            return length > 1e-15f ? vector / length : Vector3.zero;
        }

        public static Quaternion Rotate(Vector3 axis, float degrees)
        {
            float half = degrees * Mathf.Deg2Rad * 0.5f;
            Vector3 vector = axis.normalized * Mathf.Sin(half);
            return new Quaternion(vector.x, vector.y, vector.z, Mathf.Cos(half));
        }

        /// <summary>+Y를 direction으로 돌리는 가장 짧은 회전입니다.</summary>
        public static Quaternion AlignUp(Vector3 direction)
        {
            Vector3 target = direction.normalized;
            float dot = target.y;
            if (dot > 0.99999f)
            {
                return Quaternion.identity;
            }

            if (dot < -0.99999f)
            {
                return new Quaternion(1f, 0f, 0f, 0f);
            }

            Vector3 axis = Vector3.Cross(Vector3.up, target);
            float w = 1f + dot;
            float scale = 1f / Mathf.Sqrt(axis.sqrMagnitude + w * w);
            return new Quaternion(axis.x * scale, axis.y * scale, axis.z * scale, w * scale);
        }

        /// <summary>초타원 위의 점입니다. exponent 2는 타원, 클수록 네모에 가깝습니다.</summary>
        public static Vector2 Superellipse(float radians, float halfWidth, float halfHeight, float exponent)
        {
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            float power = 2f / exponent;
            return new Vector2(
                Mathf.Sign(cos) * Mathf.Pow(Mathf.Abs(cos), power) * halfWidth,
                Mathf.Sign(sin) * Mathf.Pow(Mathf.Abs(sin), power) * halfHeight);
        }

        /// <summary>오름차순 keys와 값에서 부드럽게 이은 값을 구합니다.</summary>
        public static float Sample(float[] keys, float[] values, float at)
        {
            if (at <= keys[0])
            {
                return values[0];
            }

            for (int i = 1; i < keys.Length; i++)
            {
                if (at <= keys[i])
                {
                    float t = (at - keys[i - 1]) / (keys[i] - keys[i - 1]);
                    return Mathf.Lerp(values[i - 1], values[i], t * t * (3f - 2f * t));
                }
            }

            return values[values.Length - 1];
        }

        /// <summary>제어점을 지나는 부드러운 곡선을 잘게 나눕니다.</summary>
        public static Vector3[] Smooth(Vector3[] points, int stepsPerSegment, bool isClosed)
        {
            int count = points.Length;
            int segments = isClosed ? count : count - 1;
            Vector3[] result = new Vector3[segments * stepsPerSegment + (isClosed ? 0 : 1)];
            for (int i = 0; i < segments; i++)
            {
                Vector3 a = points[isClosed ? (i - 1 + count) % count : Mathf.Max(0, i - 1)];
                Vector3 b = points[i];
                Vector3 c = points[(i + 1) % count];
                Vector3 d = points[isClosed ? (i + 2) % count : Mathf.Min(count - 1, i + 2)];
                for (int step = 0; step < stepsPerSegment; step++)
                {
                    float t = step / (float)stepsPerSegment;
                    result[i * stepsPerSegment + step] = 0.5f * (
                        2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t)
                        + (3f * b - a - 3f * c + d) * (t * t * t));
                }
            }

            if (!isClosed)
            {
                result[result.Length - 1] = points[count - 1];
            }

            return result;
        }
    }
}

using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>실행할 때마다 결과가 같은 난수와 반복 무늬입니다.</summary>
    public static class ArtNoise
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        public static float Range(int index, int seed, float min, float max)
        {
            return min + (max - min) * Hash(index, seed * 31 + 7, seed);
        }

        /// <summary>periodX × periodY 칸마다 이어지는 부드러운 무늬(0~1)입니다.</summary>
        public static float Value(float x, float y, int periodX, int periodY, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = Wrap(x0, periodX);
            int xb = Wrap(x0 + 1, periodX);
            int ya = Wrap(y0, periodY);
            int yb = Wrap(y0 + 1, periodY);
            float bottom = Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), fx);
            float top = Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), fx);
            return Mathf.Lerp(bottom, top, fy);
        }

        /// <summary>u, v(0~1)가 한 장 안에서 이어지는 겹친 무늬(0~1)입니다.</summary>
        public static float Fractal(float u, float v, int cellsX, int cellsY, int octaves, int seed)
        {
            float sum = 0f;
            float weight = 0.5f;
            float total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value(u * cellsX, v * cellsY, cellsX, cellsY, seed + i * 17) * weight;
                total += weight;
                weight *= 0.5f;
                cellsX *= 2;
                cellsY *= 2;
            }

            return sum / total;
        }

        /// <summary>가까운 돌기까지의 거리(0~약 1)입니다. 돌과 가죽 결에 씁니다.</summary>
        public static float Cell(float u, float v, int cells, int seed)
        {
            float x = u * cells;
            float y = v * cells;
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float best = 4f;
            for (int j = -1; j <= 1; j++)
            {
                for (int i = -1; i <= 1; i++)
                {
                    int cx = Wrap(x0 + i, cells);
                    int cy = Wrap(y0 + j, cells);
                    float dx = x0 + i + Hash(cx, cy, seed) - x;
                    float dy = y0 + j + Hash(cx, cy, seed + 91) - y;
                    best = Mathf.Min(best, dx * dx + dy * dy);
                }
            }

            return Mathf.Sqrt(best);
        }

        private static int Wrap(int value, int period)
        {
            int result = value % period;
            return result < 0 ? result + period : result;
        }
    }
}

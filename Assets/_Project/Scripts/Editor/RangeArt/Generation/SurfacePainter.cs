using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>나무, 가죽, 금속, 돌, 짚, 잎의 무늬를 계산으로 그립니다. 외부 그림을 쓰지 않습니다.</summary>
    public static class SurfacePainter
    {
        /// <summary>노멀맵의 요철 세기입니다.</summary>
        public static float GetRelief(ArtTile tile)
        {
            switch (tile)
            {
                case ArtTile.Bark:
                case ArtTile.Straw:
                case ArtTile.Cord:
                    return 7f;
                case ArtTile.Stone:
                case ArtTile.LeafDark:
                case ArtTile.LeafLight:
                    return 5f;
                case ArtTile.Metal:
                case ArtTile.Feather:
                case ArtTile.FeatherAccent:
                    return 1.5f;
                default:
                    return 3f;
            }
        }

        /// <summary>칸 안의 u(폭), v(결 방향)에서 표면을 구합니다.</summary>
        public static ArtTexel Paint(ArtTile tile, float u, float v)
        {
            switch (tile)
            {
                case ArtTile.WoodLight:
                    return Wood(u, v, Rgb(0xC79A5E), Rgb(0x9C6E3A), 0.42f, 101);
                case ArtTile.WoodDark:
                    return Wood(u, v, Rgb(0x7A4526), Rgb(0x4A2615), 0.46f, 202);
                case ArtTile.WoodWeathered:
                    return Wood(u, v, Rgb(0x8F7C64), Rgb(0x5C4C3B), 0.14f, 303);
                case ArtTile.WoodEnd:
                    return WoodEnd(u, v);
                case ArtTile.LeatherBrown:
                    return Leather(u, v, Rgb(0x7B4A2A), 0.34f, 401);
                case ArtTile.LeatherDark:
                    return Leather(u, v, Rgb(0x35241B), 0.40f, 402);
                case ArtTile.LeatherAccent:
                    return Leather(u, v, Rgb(0xB98045), 0.32f, 403);
                case ArtTile.Metal:
                    return Metal(u, v);
                case ArtTile.Stone:
                    return Stone(u, v);
                case ArtTile.Straw:
                    return Straw(u, v);
                case ArtTile.Cord:
                    return u < 0.5f ? Cord(u * 2f, v) : Panel(u * 2f - 1f, v);
                case ArtTile.Feather:
                    return Feather(u, v, Rgb(0xE9E2D2));
                case ArtTile.FeatherAccent:
                    return Feather(u, v, Rgb(0xC63B2C));
                case ArtTile.LeafDark:
                    return Leaves(u, v, Rgb(0x2C4A2C), Rgb(0x15291B), 901);
                case ArtTile.LeafLight:
                    return Leaves(u, v, Rgb(0x5C7A38), Rgb(0x2E4722), 902);
                case ArtTile.Bark:
                    return Bark(u, v);
                default:
                    return Panel(u, v);
            }
        }

        /// <summary>반복되는 잔디 지면입니다.</summary>
        public static ArtTexel Grass(float u, float v)
        {
            float patch = ArtNoise.Fractal(u, v, 4, 4, 4, 11);
            float blades = ArtNoise.Fractal(u, v, 96, 40, 3, 12);
            float clover = ArtNoise.Fractal(u, v, 28, 28, 3, 13);
            Color color = Color.Lerp(Rgb(0x4B5F2C), Rgb(0x71803F), patch);
            color = Color.Lerp(color, Rgb(0x8A8450), Mathf.Clamp01((clover - 0.58f) * 2.2f));
            color *= 0.62f + blades * 0.62f;
            return new ArtTexel(color, blades * 0.7f + clover * 0.3f, 0.08f);
        }

        /// <summary>반복되는 흙 언덕입니다. 작은 돌과 덩어리가 섞여 있습니다.</summary>
        public static ArtTexel Soil(float u, float v)
        {
            float broad = ArtNoise.Fractal(u, v, 5, 5, 5, 21);
            float clods = 1f - Mathf.Clamp01(ArtNoise.Cell(u, v, 26, 22) * 1.25f);
            float fine = ArtNoise.Fractal(u, v, 90, 90, 2, 23);
            Color color = Color.Lerp(Rgb(0x5A422D), Rgb(0x8B6A48), broad * 0.75f + fine * 0.25f);
            color *= 0.72f + clods * 0.32f + fine * 0.14f;
            float pebble = Mathf.Clamp01((0.15f - ArtNoise.Cell(u, v, 13, 24)) * 16f)
                * (ArtNoise.Fractal(u, v, 7, 7, 2, 25) > 0.57f ? 1f : 0f);
            color = Color.Lerp(color, Rgb(0x9A9184), pebble * 0.8f);
            return new ArtTexel(color, clods * 0.6f + fine * 0.25f + pebble * 0.4f, 0.07f + pebble * 0.1f);
        }

        /// <summary>
        /// 과녁 앞면입니다. u, v는 과녁 지름의 1.25배 폭을 덮습니다.
        /// 고리 선의 바깥 가장자리가 점수 경계와 정확히 같습니다.
        /// </summary>
        public static ArtTexel Face(float u, float v)
        {
            float x = (u - 0.5f) * RangeLayout.FaceTextureSpan;
            float y = (v - 0.5f) * RangeLayout.FaceTextureSpan;
            float radius = Mathf.Sqrt(x * x + y * y) * 2f;
            float fiber = ArtNoise.Fractal(u, v, 170, 170, 2, 31);
            if (radius > 1f)
            {
                ArtTexel straw = Straw(u * 2f % 1f, v * 2f % 1f);
                return new ArtTexel(straw.Color, straw.Height, straw.Smoothness);
            }

            int ring = Mathf.Min(9, (int)(radius * 10f));
            Color color = GetRingColor(ring);
            const float line = 0.010f;
            float toOuterEdge = (ring + 1) * 0.1f - radius;
            if (toOuterEdge < line)
            {
                color = ring == 7 || ring == 6 ? Rgb(0xE8E4D8) : Rgb(0x1C1C1C);
            }

            bool isCross = radius < 0.03f && (Mathf.Abs(x) < 0.0016f || Mathf.Abs(y) < 0.0016f);
            color = isCross ? Rgb(0x1C1C1C) : color;
            return new ArtTexel(color * (0.93f + fiber * 0.12f), 0.5f + fiber * 0.12f, 0.12f);
        }

        // 안쪽(10점)이 0번입니다. 노랑, 빨강, 파랑, 검정, 흰색을 두 고리씩 씁니다.
        private static Color GetRingColor(int ring)
        {
            switch (ring / 2)
            {
                case 0:
                    return Rgb(0xF2C834);
                case 1:
                    return Rgb(0xC9362B);
                case 2:
                    return Rgb(0x2F78B4);
                case 3:
                    return Rgb(0x2B2B2D);
                default:
                    return Rgb(0xECE8DC);
            }
        }

        private static ArtTexel Wood(float u, float v, Color light, Color dark, float smoothness, int seed)
        {
            float bend = ArtNoise.Fractal(u, v, 3, 2, 3, seed) * 0.35f;
            float rings = Mathf.Sin((u + bend) * ArtMath.Tau * 6f) * 0.5f + 0.5f;
            float grain = ArtNoise.Fractal(u, v, 90, 3, 3, seed + 1);
            float pores = ArtNoise.Value(u * 200f, v * 14f, 200, 14, seed + 2);
            float shade = Mathf.Clamp01(rings * 0.4f + grain * 0.75f - 0.08f);
            Color color = Color.Lerp(dark, light, shade);
            color *= pores > 0.86f ? 0.78f : 1f;
            return new ArtTexel(color, grain * 0.7f - (pores > 0.86f ? 0.25f : 0f), smoothness * (0.75f + grain * 0.4f));
        }

        private static ArtTexel WoodEnd(float u, float v)
        {
            float dx = u - 0.42f;
            float dy = v - 0.46f;
            float wobble = ArtNoise.Fractal(u, v, 5, 5, 3, 311);
            float radius = Mathf.Sqrt(dx * dx + dy * dy) + wobble * 0.05f;
            float rings = Mathf.Sin(radius * ArtMath.Tau * 17f) * 0.5f + 0.5f;
            float fine = ArtNoise.Fractal(u, v, 80, 80, 2, 312);
            Color color = Color.Lerp(Rgb(0x7A6149), Rgb(0xB39470), rings * 0.65f + fine * 0.35f);
            return new ArtTexel(color, rings * 0.4f + fine * 0.3f, 0.1f);
        }

        private static ArtTexel Leather(float u, float v, Color tone, float smoothness, int seed)
        {
            float cells = ArtNoise.Cell(u, v, 46, seed);
            float wear = ArtNoise.Fractal(u, v, 5, 5, 4, seed + 1);
            float creases = Mathf.Clamp01(cells * 1.5f);
            Color color = tone * (0.72f + wear * 0.45f + (1f - creases) * 0.12f);
            return new ArtTexel(color, (1f - cells) * 0.6f + wear * 0.3f, smoothness * (0.7f + wear * 0.6f));
        }

        private static ArtTexel Metal(float u, float v)
        {
            float brushed = ArtNoise.Fractal(u, v, 160, 4, 2, 701);
            float wear = ArtNoise.Fractal(u, v, 6, 6, 4, 702);
            Color color = Color.Lerp(Rgb(0x8E8A80), Rgb(0xC9C3B4), brushed * 0.5f + wear * 0.5f);
            return new ArtTexel(color, brushed, 0.52f + wear * 0.2f, 0.9f);
        }

        private static ArtTexel Stone(float u, float v)
        {
            float broad = ArtNoise.Fractal(u, v, 5, 5, 5, 801);
            float cracks = Mathf.Clamp01(ArtNoise.Cell(u, v, 7, 802) * 1.3f);
            float grit = ArtNoise.Fractal(u, v, 110, 110, 2, 803);
            Color color = Color.Lerp(Rgb(0x5F605C), Rgb(0xA3A196), broad * 0.7f + grit * 0.3f);
            float moss = Mathf.Clamp01((ArtNoise.Fractal(u, v, 4, 4, 4, 804) - 0.58f) * 5f);
            color = Color.Lerp(color, Rgb(0x66723F), moss * 0.55f);
            return new ArtTexel(color, broad * 0.6f + grit * 0.3f - (cracks > 0.95f ? 0.2f : 0f), 0.16f);
        }

        private static ArtTexel Straw(float u, float v)
        {
            float across = ArtNoise.Fractal(u, v, 120, 12, 3, 351);
            float strands = ArtNoise.Fractal(u, v, 28, 70, 3, 352);
            float shade = across * 0.65f + strands * 0.35f;
            Color color = Color.Lerp(Rgb(0x8A6A34), Rgb(0xD9BC79), Mathf.Clamp01(shade * 1.3f - 0.15f));
            return new ArtTexel(color, shade, 0.12f);
        }

        private static ArtTexel Cord(float u, float v)
        {
            float twist = Mathf.Abs(Mathf.Sin((v * 48f + u * 3f) * Mathf.PI));
            float fiber = ArtNoise.Fractal(u, v, 24, 120, 2, 361);
            Color color = Color.Lerp(Rgb(0x6E5A3E), Rgb(0xD8C7A0), twist * 0.75f + fiber * 0.25f);
            return new ArtTexel(color, twist, 0.2f);
        }

        private static ArtTexel Panel(float u, float v)
        {
            float slate = ArtNoise.Fractal(u, v, 6, 9, 4, 371);
            return new ArtTexel(Color.Lerp(Rgb(0x1E2724), Rgb(0x2C3733), slate), slate * 0.3f, 0.12f);
        }

        private static ArtTexel Feather(float u, float v, Color tone)
        {
            float barbs = Mathf.Abs(Mathf.Sin((v * 40f + u * 14f) * Mathf.PI));
            float soft = ArtNoise.Fractal(u, v, 8, 30, 3, 381);
            return new ArtTexel(tone * (0.84f + barbs * 0.08f + soft * 0.14f), barbs, 0.2f);
        }

        private static ArtTexel Leaves(float u, float v, Color light, Color dark, int seed)
        {
            float clump = 1f - Mathf.Clamp01(ArtNoise.Cell(u, v, 9, seed) * 1.2f);
            float leaf = 1f - Mathf.Clamp01(ArtNoise.Cell(u, v, 34, seed + 1) * 1.2f);
            float shade = Mathf.Clamp01(clump * 0.45f + leaf * 0.65f);
            Color color = Color.Lerp(dark, light, shade);
            color *= 0.85f + ArtNoise.Fractal(u, v, 4, 4, 3, seed + 2) * 0.35f;
            return new ArtTexel(color, shade, 0.1f);
        }

        private static ArtTexel Bark(float u, float v)
        {
            float warp = ArtNoise.Fractal(u, v, 6, 6, 3, 391) * 0.08f;
            float ridges = Mathf.Abs(Mathf.Sin((u + warp) * Mathf.PI * 14f));
            float plates = ArtNoise.Fractal(u, v, 24, 9, 4, 392);
            float shade = ridges * 0.5f + plates * 0.5f;
            Color color = Color.Lerp(Rgb(0x32271F), Rgb(0x7A6650), shade);
            return new ArtTexel(color, shade, 0.06f);
        }

        private static Color Rgb(int hex)
        {
            return new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f);
        }
    }
}

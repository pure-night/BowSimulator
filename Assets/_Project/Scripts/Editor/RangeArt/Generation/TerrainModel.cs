using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>평평한 잔디 지면, 바깥 언덕, 흙 언덕, 사선, 울타리입니다. 원점은 사선 중앙의 바닥입니다.</summary>
    public static class TerrainModel
    {
        private const float GrassTileMeters = 3f;
        private const float SoilTileMeters = 2.5f;

        // 구역 밖 이 거리부터 땅이 솟습니다. 격자 한 칸보다 넓어 구역 안은 항상 평평합니다.
        private const float FlatMargin = 8f;
        private const float GridMeters = 6f;
        private const float CrestDepth = 0.5f;
        private const float MainBermWidth = 34f;

        /// <summary>언덕 하나의 바닥 중심 X, 앞면이 시작되는 Z, 폭, 높이입니다.</summary>
        private static readonly Vector4[] Berms =
        {
            new Vector4(-4f, 6.5f, 2.4f, 2.2f), new Vector4(-2f, 11.5f, 2.0f, 2.2f), new Vector4(0f, 21.5f, 2.4f, 2.2f),
            new Vector4(3f, 31.5f, 2.4f, 2.2f), new Vector4(-1f, 52f, MainBermWidth, 5f), new Vector4(-10f, 10f, 7f, 2.2f)
        };

        public static int BermCount => Berms.Length;

        public static Vector4 GetBerm(int index)
        {
            return Berms[index];
        }

        public static ArtNode BuildGround()
        {
            ArtNode ground = new ArtNode("Ground") { IsStatic = true, Material = ArtMaterialKind.Grass, CastsShadows = false };
            ground.Mesh = BuildGroundMesh();
            ground.Surface = RangeSurfaceKind.Soil;

            // 땅이 솟기 전까지의 평평한 범위입니다. 사격장 구역보다 8m씩 넓습니다.
            ground.Colliders.Add(ArtCollider.Box(new Vector3(-1f, -0.5f, 26f), new Vector3(50f, 1f, 88f)));
            ground.AddMesh("ShootingPad", BuildShootingPad(), ArtMaterialKind.Soil, false);
            ground.AddMesh("FiringLine", BuildFiringLine(), ArtMaterialKind.Shared, false);
            return ground;
        }

        /// <summary>앞면은 45도 흙, 위와 뒤는 잔디인 언덕입니다. 충돌체는 보이는 모양과 같은 볼록 메시입니다.</summary>
        public static ArtNode BuildBerm(int index)
        {
            Vector4 spec = Berms[index];
            Vector3[] corners = GetBermCorners(spec);
            ArtNode berm = new ArtNode("Berm" + index)
            {
                IsStatic = true,
                Position = new Vector3(spec.x, 0f, spec.y),
                Surface = RangeSurfaceKind.Soil
            };
            ArtMesh front = new ArtMesh();
            AddBermFace(front, corners, 0, 1, 2, 3, new Vector3(0f, 1f, -1f), SoilTileMeters, spec);
            berm.AddMesh("Front", front, ArtMaterialKind.Soil);
            ArtMesh rest = new ArtMesh();
            AddRest(rest, corners, spec);
            berm.AddMesh("Grass", rest, ArtMaterialKind.Grass);

            ArtMesh hull = new ArtMesh();
            AddBermFace(hull, corners, 0, 1, 2, 3, new Vector3(0f, 1f, -1f), 1f, spec);
            AddRest(hull, corners, spec);
            AddBermFace(hull, corners, 0, 1, 7, 6, Vector3.down, 1f, spec);
            berm.Colliders.Add(ArtCollider.Convex(hull));
            return berm;
        }

        /// <summary>걷는 구역 경계의 낮은 울타리입니다. 충돌체가 없어 화살이 통과합니다.</summary>
        public static ArtNode BuildFence()
        {
            ArtNode fence = new ArtNode("Fence") { IsStatic = true, Mesh = new ArtMesh() };
            Vector3 min = RangeLayout.WalkMin;
            Vector3 max = RangeLayout.WalkMax;
            Vector3[] corners =
            {
                new Vector3(min.x, 0f, min.z), new Vector3(max.x, 0f, min.z),
                new Vector3(max.x, 0f, max.z), new Vector3(min.x, 0f, max.z)
            };
            for (int side = 0; side < 4; side++)
            {
                AddFenceSide(fence.Mesh, corners[side], corners[(side + 1) % 4], side * 100);
            }

            return fence;
        }

        /// <summary>언덕 밑동과 울타리 곁의 짧은 풀입니다. 떨어진 화살을 숨기지 않게 12cm보다 낮습니다.</summary>
        public static ArtNode BuildTufts()
        {
            ArtNode tufts = new ArtNode("Tufts")
            {
                IsStatic = true, Mesh = new ArtMesh(), Material = ArtMaterialKind.Distant, CastsShadows = false
            };
            int seed = 0;
            for (int i = 0; i < Berms.Length; i++)
            {
                Vector4 berm = Berms[i];
                int count = i == 4 ? 60 : Mathf.RoundToInt(berm.z * 7f);
                for (int t = 0; t < count; t++)
                {
                    float x = berm.x + ArtNoise.Range(seed, 111, -0.5f, 0.5f) * berm.z;
                    AddTuft(tufts.Mesh, new Vector3(x, 0f, berm.y - ArtNoise.Range(seed, 112, 0.00f, 0.10f)), seed);
                    seed++;
                }
            }

            Vector3 min = RangeLayout.WalkMin;
            Vector3 max = RangeLayout.WalkMax;
            for (int t = 0; t < 190; t++)
            {
                float along = ArtNoise.Range(seed, 113, 0f, 1f);
                float offset = ArtNoise.Range(seed, 114, -0.15f, 0.25f);
                Vector3 point = (t % 3) switch
                {
                    0 => new Vector3(min.x - offset, 0f, Mathf.Lerp(min.z, max.z, along)),
                    1 => new Vector3(max.x + offset, 0f, Mathf.Lerp(min.z, max.z, along)),
                    _ => new Vector3(Mathf.Lerp(min.x, max.x, along), 0f, min.z - offset)
                };
                AddTuft(tufts.Mesh, point, seed);
                seed++;
            }

            return tufts;
        }

        /// <summary>구역 밖 땅의 높이입니다. 구역 안은 항상 0입니다.</summary>
        public static float GetGroundHeight(float x, float z)
        {
            float dx = Mathf.Max(RangeLayout.RangeMin.x - x, x - RangeLayout.RangeMax.x);
            float dz = Mathf.Max(RangeLayout.RangeMin.z - z, z - RangeLayout.RangeMax.z);
            float outside = Mathf.Sqrt(Mathf.Pow(Mathf.Max(dx, 0f), 2f) + Mathf.Pow(Mathf.Max(dz, 0f), 2f));
            float t = Mathf.Clamp01((outside - FlatMargin) / 45f);
            float rolling = ArtNoise.Value(x * 0.045f + 40f, z * 0.045f + 40f, 256, 256, 121);
            return t * t * (3f - 2f * t) * (5f + rolling * 9f);
        }

        private static ArtMesh BuildGroundMesh()
        {
            ArtMesh mesh = new ArtMesh();
            const float left = -97f;
            const float near = -88f;
            const int columns = 32;
            const int rows = 38;
            for (int r = 0; r <= rows; r++)
            {
                for (int c = 0; c <= columns; c++)
                {
                    float x = left + c * GridMeters;
                    float z = near + r * GridMeters;
                    float slopeX = GetGroundHeight(x + 1f, z) - GetGroundHeight(x - 1f, z);
                    float slopeZ = GetGroundHeight(x, z + 1f) - GetGroundHeight(x, z - 1f);
                    mesh.AddVertex(
                        new Vector3(x, GetGroundHeight(x, z), z), new Vector3(-slopeX, 2f, -slopeZ).normalized,
                        new Vector2(x, z) / GrassTileMeters);
                }
            }

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int a = r * (columns + 1) + c;
                    int b = a + columns + 1;
                    mesh.AddTriangle(a, b, b + 1);
                    mesh.AddTriangle(a, b + 1, a + 1);
                }
            }

            return mesh;
        }

        // 사람이 자주 서서 풀이 닳은 자리입니다. 바닥보다 5mm 높아 잔디와 겹쳐 깜박이지 않습니다.
        private static ArtMesh BuildShootingPad()
        {
            ArtMesh mesh = new ArtMesh();
            const int sides = 48;
            Vector3[] outline = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                Vector2 point = ArtMath.Superellipse(ArtMath.Tau * i / sides, 8.6f, 2.5f, 5f);
                float wobble = 0.94f + ArtNoise.Hash(i, 3, 131) * 0.10f;
                outline[i] = new Vector3(2f + point.x * wobble, 0.005f, -2.7f + point.y * wobble);
            }

            mesh.AddMappedFace(outline, Vector3.up, (point, _) => new Vector2(point.x, point.z) / SoilTileMeters);
            return mesh;
        }

        private static ArtMesh BuildFiringLine()
        {
            ArtMesh mesh = new ArtMesh();
            for (int i = 0; i < 8; i++)
            {
                mesh.AddBox(
                    new Vector3(-5f + i * 2f, 0.002f, 0f), new Vector3(1.94f, 0.014f, 0.070f), Quaternion.identity,
                    ArtTile.Feather, 0.003f, 141 + i);
            }

            return mesh;
        }

        // 0~3 앞면(바닥 왼쪽, 바닥 오른쪽, 마루 오른쪽, 마루 왼쪽), 4~5 마루 뒤, 6~7 바닥 뒤입니다.
        private static Vector3[] GetBermCorners(Vector4 spec)
        {
            float half = spec.z * 0.5f;
            float height = spec.w;

            // 양옆을 조금 눕혀 흙더미로 보이게 합니다. 바닥의 폭은 명세 그대로입니다.
            float crestHalf = half - Mathf.Min(0.35f, spec.z * 0.15f);
            float crestBack = height + CrestDepth;
            float backFoot = crestBack + height * 0.8f;
            return new[]
            {
                new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f),
                new Vector3(crestHalf, height, height), new Vector3(-crestHalf, height, height),
                new Vector3(-crestHalf, height, crestBack), new Vector3(crestHalf, height, crestBack),
                new Vector3(-half, 0f, backFoot), new Vector3(half, 0f, backFoot)
            };
        }

        private static void AddRest(ArtMesh mesh, Vector3[] corners, Vector4 spec)
        {
            AddBermFace(mesh, corners, 3, 2, 5, 4, Vector3.up, GrassTileMeters, spec);
            AddBermFace(mesh, corners, 4, 5, 7, 6, new Vector3(0f, 1f, 1f), GrassTileMeters, spec);
            AddBermSide(mesh, corners, 0, 3, 4, 6, Vector3.left, spec);
            AddBermSide(mesh, corners, 1, 2, 5, 7, Vector3.right, spec);
        }

        private static void AddBermFace(
            ArtMesh mesh, Vector3[] corners, int a, int b, int c, int d, Vector3 outward, float tileMeters, Vector4 spec)
        {
            mesh.AddMappedFace(
                new[] { corners[a], corners[b], corners[c], corners[d] }, outward,
                (point, _) => new Vector2(
                    point.x + spec.x, point.z + spec.y + (outward.z == 0f ? 0f : point.y * 0.42f * Mathf.Sign(-outward.z))) / tileMeters);
        }

        private static void AddBermSide(ArtMesh mesh, Vector3[] corners, int a, int b, int c, int d, Vector3 outward, Vector4 spec)
        {
            mesh.AddMappedFace(
                new[] { corners[a], corners[b], corners[c], corners[d] }, outward,
                (point, _) => new Vector2(point.z + spec.y, point.y) / GrassTileMeters);
        }

        private static void AddFenceSide(ArtMesh mesh, Vector3 from, Vector3 to, int seed)
        {
            Vector3 along = to - from;
            float length = along.magnitude;
            int spans = Mathf.RoundToInt(length / 2.4f);
            Quaternion facing = ArtMath.Rotate(Vector3.up, Mathf.Atan2(-along.z, along.x) * Mathf.Rad2Deg);
            for (int i = 0; i < spans; i++)
            {
                Vector3 post = from + along * (i / (float)spans);
                Vector3 middle = from + along * ((i + 0.5f) / spans);
                AddFenceTimber(
                    mesh, post + Vector3.up * (RangeLayout.FenceHeight * 0.5f), new Vector3(0.09f, RangeLayout.FenceHeight, 0.09f),
                    facing * ArtMath.Rotate(Vector3.up, ArtNoise.Range(i, seed, -6f, 6f)), i + seed);
                for (int rail = 0; rail < 2; rail++)
                {
                    float sag = ArtNoise.Range(i * 2 + rail, seed + 1, -0.012f, 0.012f);
                    AddFenceTimber(
                        mesh, middle + Vector3.up * (0.42f + rail * 0.34f + sag), new Vector3(length / spans + 0.05f, 0.075f, 0.040f),
                        facing * ArtMath.Rotate(Vector3.forward, sag * 40f), i * 2 + rail + seed + 50);
                }
            }
        }

        // 울타리는 길어서 모서리를 깎지 않은 상자로 삼각형 수를 줄입니다.
        private static void AddFenceTimber(ArtMesh mesh, Vector3 center, Vector3 size, Quaternion rotation, int seed)
        {
            int marker = mesh.Vertices.Count;
            bool isRail = size.x > size.y;
            Vector2[] profile =
            {
                new Vector2(-size.z, -size.y) * 0.5f, new Vector2(size.z, -size.y) * 0.5f,
                new Vector2(size.z, size.y) * 0.5f, new Vector2(-size.z, size.y) * 0.5f
            };
            float shift = ArtNoise.Hash(seed, 5, 151) * 0.8f;
            mesh.AddPrism(profile, -size.x * 0.5f, size.x * 0.5f, (point, outward) =>
            {
                float width = isRail ? point.y + point.z : point.x + point.z;
                float length = isRail ? point.x / size.x : point.y / size.y;
                return ArtAtlas.Map(ArtTile.WoodWeathered, shift + 0.1f + width, length + 0.5f);
            });
            mesh.Transform(marker, center, rotation);
        }

        private static void AddTuft(ArtMesh mesh, Vector3 position, int seed)
        {
            for (int blade = 0; blade < 5; blade++)
            {
                int id = seed * 5 + blade;
                float angle = ArtNoise.Range(id, 161, 0f, ArtMath.Tau);
                float height = ArtNoise.Range(id, 162, 0.05f, 0.115f);
                Vector3 lean = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 across = new Vector3(-lean.z, 0f, lean.x) * 0.007f;
                Vector3 root = position + lean * 0.015f;
                Vector3 tip = position + lean * (0.02f + height * 0.5f) + Vector3.up * height;
                for (int side = -1; side <= 1; side += 2)
                {
                    int first = mesh.AddVertex(root - across, Vector3.up, ArtAtlas.Map(ArtTile.LeafLight, 0.40f, 0.2f));
                    mesh.AddVertex(root + across, Vector3.up, ArtAtlas.Map(ArtTile.LeafLight, 0.45f, 0.2f));
                    mesh.AddVertex(tip, Vector3.up, ArtAtlas.Map(ArtTile.LeafLight, 0.42f, 0.5f));
                    mesh.AddTriangle(first, first + (side < 0 ? 1 : 2), first + (side < 0 ? 2 : 1));
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Projectiles
{
    /// <summary>
    /// <see cref="RangeArrows"/>와 <see cref="WeaponControllerBehaviour"/>, <see cref="RangeVisual"/>,
    /// <see cref="ArrowVisual"/>, <see cref="ImpactEffectVisual"/>, <see cref="ScoreSession"/>,
    /// <see cref="RangePreferences"/>를 실제 프레임 흐름으로 구동하는 PlayMode 테스트 픽스처.
    /// </summary>
    internal sealed class RangeArrowsTestRig : IDisposable
    {
        public const float FixedDeltaTime = 1f / 80f;

        private readonly List<UnityEngine.Object> _ownedObjects = new List<UnityEngine.Object>();
        private readonly List<GrabCandidate> _leftCandidates = new List<GrabCandidate>(16);
        private readonly List<GrabCandidate> _rightCandidates = new List<GrabCandidate>(16);
        private readonly string _prefsPrefix;
        private double _simTime;

        public GameObject RootObject { get; }
        public RangeVisual Range { get; }
        public ArrowVisual ArrowPrefab { get; }
        public ImpactEffectVisual ImpactVisual { get; }
        public WeaponControllerBehaviour WeaponController { get; }
        public WeaponProfile WeaponProfile { get; }
        public BowInteractionConfig InteractionConfig { get; }
        public ArrowFlightConfig FlightConfig { get; }
        public ArrowRecoveryConfig RecoveryConfig { get; }
        public ScoreSession Score { get; }
        public RangePreferences Preferences { get; }
        public RangeArrows Arrows { get; }

        public UnityPhysicsSegmentCaster Caster { get; }

        public RangeArrowsTestRig(bool includeProps = true, int initialArrowCount = 72, RangeArrowTemplate template = null)
        {
            _prefsPrefix = "test_proj_" + Guid.NewGuid().ToString("N") + "_";
            RootObject = new GameObject("RangeArrowsTestRig");
            _ownedObjects.Add(RootObject);

            WeaponProfile = WeaponProfile.CreateDefaultLongbow();
            InteractionConfig = BowInteractionConfig.CreateDefault();
            FlightConfig = ArrowFlightConfig.CreateDefault();
            RecoveryConfig = ArrowRecoveryConfig.CreateDefault();
            _ownedObjects.Add(WeaponProfile);
            _ownedObjects.Add(InteractionConfig);
            _ownedObjects.Add(FlightConfig);
            _ownedObjects.Add(RecoveryConfig);

            Score = new ScoreSession();
            Preferences = new RangePreferences(_prefsPrefix);

            Caster = new UnityPhysicsSegmentCaster(RootObject.scene, new ArrowSurfaceRegistry());
            Range = BuildRangeVisual(includeProps);
            ArrowPrefab = BuildArrowVisualPrefab();
            ImpactVisual = BuildImpactEffectVisual();

            GameObject weaponHost = new GameObject("WeaponControllerHost");
            weaponHost.transform.SetParent(RootObject.transform, false);
            WeaponController = weaponHost.AddComponent<WeaponControllerBehaviour>();
            WeaponController.Initialize(WeaponProfile, InteractionConfig);

            Material lineMaterial = CreateFallbackMaterial();
            Arrows = new RangeArrows(
                Range,
                ArrowPrefab,
                ImpactVisual,
                FlightConfig,
                RecoveryConfig,
                lineMaterial,
                Score,
                Preferences,
                Caster,
                useManualStep: true,
                rootParent: RootObject.transform,
                initialArrowCount: initialArrowCount,
                template: template);

            Physics.SyncTransforms();
        }

        public WeaponFrameOutput StepFrame(
            HandFrameInput left,
            HandFrameInput right,
            IEnumerable<GrabCandidate> extraLeftCandidates = null,
            IEnumerable<GrabCandidate> extraRightCandidates = null,
            bool cancelLeftPull = false,
            bool cancelRightPull = false,
            bool isMenuOpen = false,
            float dt = FixedDeltaTime)
        {
            _leftCandidates.Clear();
            if (extraLeftCandidates != null)
            {
                _leftCandidates.AddRange(extraLeftCandidates);
            }

            _rightCandidates.Clear();
            if (extraRightCandidates != null)
            {
                _rightCandidates.AddRange(extraRightCandidates);
            }

            Arrows.Prepare(HandSide.Left, ref left, _leftCandidates, cancelLeftPull);
            Arrows.Prepare(HandSide.Right, ref right, _rightCandidates, cancelRightPull);
            left.GrabCandidates = _leftCandidates;
            right.GrabCandidates = _rightCandidates;

            _simTime += dt;
            WeaponFrameInput frameInput = new WeaponFrameInput
            {
                DeltaTime = dt,
                CurrentTime = _simTime,
                HeadCenterPosition = new Vector3(0f, 1.6f, 0f),
                HeadRotation = Quaternion.identity,
                IsHeadsetWorn = true,
                IsHeadsetTrackingValid = true,
                IsSystemOverlayActive = false,
                IsSettingsMenuOpen = isMenuOpen,
                LeftHand = left,
                RightHand = right
            };

            WeaponFrameOutput output = WeaponController.StepFrame(in frameInput);
            Arrows.Apply(in output);
            return output;
        }

        public void StepArrowsUntilIdle(int maxSteps = 400, float stepSeconds = ArrowBallisticsConstants.StepSeconds)
        {
            for (int i = 0; i < maxSteps; i++)
            {
                Arrows.StepSimulation(stepSeconds);
                if (Arrows.FieldManager.FlyingArrowCount == 0)
                {
                    break;
                }
            }
        }

        public void Dispose()
        {
            // Destroy는 프레임 말에 처리되므로 같은 프레임의 다음 시험에서 이전 지형을 제외한다.
            if (RootObject) RootObject.SetActive(false);
            Arrows?.Dispose();

            PlayerPrefs.DeleteKey(_prefsPrefix + RangePreferences.GuideKey);
            for (int i = 0; i < RangePreferences.Count; i++)
            {
                PlayerPrefs.DeleteKey(_prefsPrefix + RangePreferences.Key((RangeOption)i));
            }

            for (int i = _ownedObjects.Count - 1; i >= 0; i--)
            {
                if (_ownedObjects[i] != null)
                {
                    UnityEngine.Object.Destroy(_ownedObjects[i]);
                }
            }

            _ownedObjects.Clear();
        }

        private RangeVisual BuildRangeVisual(bool includeProps)
        {
            GameObject rangeGo = new GameObject("RangeVisual_Test");
            rangeGo.transform.SetParent(RootObject.transform, false);

            Transform startPoint = CreateChildTransform("StartPoint", rangeGo.transform, RangeLayout.StartPosition, Quaternion.identity);
            Transform perfPoint = CreateChildTransform("PerformancePoint", rangeGo.transform, RangeLayout.PerformancePosition, Quaternion.identity);
            Transform boardAnchor = CreateChildTransform("ScoreboardAnchor", rangeGo.transform, RangeLayout.ScoreboardCenter, Quaternion.identity);

            IReadOnlyList<TargetSpec> specs = RangeLayout.Targets;
            Transform[] targetFaces = new Transform[specs.Count];

            for (int i = 0; i < specs.Count; i++)
            {
                TargetSpec spec = specs[i];
                GameObject targetObj = new GameObject($"Target_{spec.DistanceMeters}m");
                targetObj.transform.SetParent(rangeGo.transform, false);
                // 앞면이 정확히 spec.FaceCenter(Z = distanceMeters)에 놓이도록 두께 0.25m 중심을 +0.125m 뒤에 배치
                targetObj.transform.position = spec.FaceCenter + new Vector3(0f, 0f, RangeLayout.TargetThickness * 0.5f);

                BoxCollider col = targetObj.AddComponent<BoxCollider>();
                col.size = new Vector3(spec.BodyDiameter, spec.BodyDiameter, RangeLayout.TargetThickness);

                RangeSurface surface = targetObj.AddComponent<RangeSurface>();
                surface.Configure(RangeSurfaceKind.Target, i, 0f);

                // +Z가 사선 쪽(-Z 월드)을 향하는 과녁 앞면 중심 Transform
                Transform face = CreateChildTransform(
                    $"TargetFace_{spec.DistanceMeters}m",
                    rangeGo.transform,
                    spec.FaceCenter,
                    Quaternion.Euler(0f, 180f, 0f));
                targetFaces[i] = face;
            }

            if (includeProps)
            {
                // 얇은 나무판 1cm (표적 앞쪽 관통 시험용으로 5m 표적 경로와 별도 소품 위치 둘 다 지원)
                CreateSurfaceBox(
                    "ThinWoodBoard",
                    rangeGo.transform,
                    RangeLayout.ThinBoardCenter,
                    new Vector3(RangeLayout.ThinBoardSize, RangeLayout.ThinBoardSize, RangeLayout.ThinBoardThickness),
                    RangeSurfaceKind.ThinWood,
                    RangeLayout.ThinBoardThickness);

                // 두꺼운 나무 상자
                CreateSurfaceBox(
                    "ThickWoodBox",
                    rangeGo.transform,
                    RangeLayout.WoodBoxCenter,
                    Vector3.one * RangeLayout.WoodBoxSize,
                    RangeSurfaceKind.ThickWood,
                    0f);

                // 바위(돌·금속)
                CreateSurfaceBox(
                    "StoneRock",
                    rangeGo.transform,
                    RangeLayout.RockCenter,
                    Vector3.one * RangeLayout.RockSize,
                    RangeSurfaceKind.StoneMetal,
                    0f);

                // 지면(흙·잔디)
                CreateSurfaceBox(
                    "SoilGround",
                    rangeGo.transform,
                    new Vector3(-1f, -0.5f, 26f),
                    new Vector3(34f, 1.0f, 72f),
                    RangeSurfaceKind.Soil,
                    0f);

                // 5m 표적 뒤 흙 언덕 (§5.1: 앞면 Z=6.5, 폭 2.4m, 높이 2.2m)
                CreateSurfaceBox(
                    "Target5mBerm",
                    rangeGo.transform,
                    new Vector3(RangeLayout.Targets[0].FaceCenter.x, 1.1f, 7.5f),
                    new Vector3(2.4f, 2.2f, 2.0f),
                    RangeSurfaceKind.Soil,
                    0f);

                // 50m 표적 뒤 사격장 전체 폭 흙 언덕 (§5.1: 앞면 Z=52, 전체 폭 34m, 높이 5.0m)
                CreateSurfaceBox(
                    "BackstopBerm50m",
                    rangeGo.transform,
                    new Vector3(-1f, 2.5f, 53.0f),
                    new Vector3(34.0f, 5.0f, 2.0f),
                    RangeSurfaceKind.Soil,
                    0f);
            }

            RangeVisual rangeVisual = rangeGo.AddComponent<RangeVisual>();
            rangeVisual.Configure(startPoint, perfPoint, boardAnchor, targetFaces, null);
            return rangeVisual;
        }

        public GameObject AddExtraRangeSurfaceBox(
            string name,
            Vector3 position,
            Vector3 size,
            RangeSurfaceKind kind,
            float thicknessMeters = 0f,
            Quaternion? rotation = null)
        {
            GameObject box = CreateSurfaceBox(name, Range.transform, position, size, kind, thicknessMeters);
            if (rotation.HasValue)
            {
                box.transform.rotation = rotation.Value;
            }

            ArrowSurfaceMaterialData mat = ArrowSurfaceMaterialData.CreatePreset(
                kind == RangeSurfaceKind.ThinWood
                    ? ArrowSurfaceKind.ThinWoodBoard
                    : kind == RangeSurfaceKind.ThickWood
                        ? ArrowSurfaceKind.ThickWoodBox
                        : kind == RangeSurfaceKind.Soil
                            ? ArrowSurfaceKind.SoilGrass
                            : kind == RangeSurfaceKind.Target
                                ? ArrowSurfaceKind.Target
                                : ArrowSurfaceKind.StoneMetal);
            _ownedObjects.Add(mat);

            BoxCollider col = box.GetComponent<BoxCollider>();
            ArrowSurfaceCollider asc = box.AddComponent<ArrowSurfaceCollider>();
            asc.Initialize(Caster.Registry, mat, kind == RangeSurfaceKind.ThinWood && thicknessMeters > 0f, thicknessMeters, col);
            Physics.SyncTransforms();
            return box;
        }

        private ArrowVisual BuildArrowVisualPrefab()
        {
            GameObject prefabGo = new GameObject("ArrowVisual_Prefab");
            prefabGo.SetActive(false);
            prefabGo.transform.SetParent(RootObject.transform, false);

            Transform nock = CreateChildTransform("Nock", prefabGo.transform, Vector3.zero, Quaternion.identity);
            Transform center = CreateChildTransform("ShaftCenter", prefabGo.transform, new Vector3(0f, 0f, 0.45f), Quaternion.identity);
            Transform tip = CreateChildTransform("Tip", prefabGo.transform, new Vector3(0f, 0f, ArrowVisual.LengthMeters), Quaternion.identity);
            Transform tremorPivot = CreateChildTransform("TremorPivot", prefabGo.transform, Vector3.zero, Quaternion.identity);

            Material opaqueMat = CreateFallbackMaterial();
            Material fadeMat = CreateFallbackMaterial();

            MeshRenderer modelRenderer = CreateDummyRenderer("Model", tremorPivot, opaqueMat);
            MeshRenderer stripesRenderer = CreateDummyRenderer("BlockedStripes", tremorPivot, opaqueMat);

            GameObject markerGo = new GameObject("BlockedMarker");
            markerGo.SetActive(false);
            markerGo.transform.SetParent(tip, false);
            MeshRenderer markerShape = CreateDummyRenderer("Shape", markerGo.transform, opaqueMat);
            MarkerVisual marker = markerGo.AddComponent<MarkerVisual>();
            marker.Configure(markerShape, null, null, Color.yellow, Color.red, false);
            markerGo.SetActive(true);

            GameObject flashGo = new GameObject("NockFlash");
            flashGo.SetActive(false);
            flashGo.transform.SetParent(nock, false);
            MeshRenderer flashRenderer = CreateDummyRenderer("Flash", flashGo.transform, opaqueMat);
            FlashVisual flash = flashGo.AddComponent<FlashVisual>();
            flash.Configure(flashRenderer, Color.white, 0.15f);
            flashGo.SetActive(true);

            ArrowVisual arrowVisual = prefabGo.AddComponent<ArrowVisual>();
            arrowVisual.Configure(
                nock,
                center,
                tip,
                tremorPivot,
                modelRenderer,
                stripesRenderer,
                marker,
                flash,
                opaqueMat,
                fadeMat);
            return arrowVisual;
        }

        private ImpactEffectVisual BuildImpactEffectVisual()
        {
            GameObject go = new GameObject("ImpactEffectVisual_Test");
            go.transform.SetParent(RootObject.transform, false);
            ImpactEffectVisual visual = go.AddComponent<ImpactEffectVisual>();
            visual.Configure(
                CreateParticle("Fiber", go.transform),
                CreateParticle("WoodChip", go.transform),
                CreateParticle("SoilClod", go.transform),
                CreateParticle("StoneGrit", go.transform),
                CreateParticle("Spark", go.transform));
            return visual;
        }

        private Material CreateFallbackMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            Material mat = new Material(shader);
            _ownedObjects.Add(mat);
            return mat;
        }

        private static GameObject CreateSurfaceBox(
            string name,
            Transform parent,
            Vector3 position,
            Vector3 size,
            RangeSurfaceKind kind,
            float thicknessMeters)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.size = size;
            RangeSurface surface = go.AddComponent<RangeSurface>();
            surface.Configure(kind, -1, thicknessMeters);
            return go;
        }

        private static Transform CreateChildTransform(string name, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, localRot);
            return go.transform;
        }

        private static MeshRenderer CreateDummyRenderer(string name, Transform parent, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            return renderer;
        }

        private static ParticleSystem CreateParticle(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            return ps;
        }
    }
}

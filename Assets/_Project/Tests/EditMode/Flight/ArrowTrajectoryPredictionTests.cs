using System.Collections.Generic;
using BowSimulator.Flight;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Flight
{
    [TestFixture]
    public sealed class ArrowTrajectoryPredictionTests
    {
        private ArrowFlightConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ArrowFlightConfig.CreateDefault();
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null)
            {
                UnityEngine.Object.DestroyImmediate(_config);
            }
        }

        [TestCase(5.0f, 0.61f)]
        [TestCase(10.0f, 1.24f)]
        [TestCase(20.0f, 2.51f)]
        [TestCase(30.0f, 3.82f)]
        [TestCase(50.0f, 6.59f)]
        public void B3_PredictedImpactMatchesActualFlightWithin1Cm(float distanceMeters, float elevationDegrees)
        {
            float rad = elevationDegrees * Mathf.Deg2Rad;
            Vector3 direction = new Vector3(0f, Mathf.Sin(rad), Mathf.Cos(rad));
            ArrowLaunchParams launch = new ArrowLaunchParams(
                tipWorldPosition: new Vector3(0f, 1.3f, 0f),
                direction: direction,
                speedMetersPerSecond: 48.0f,
                massKg: ArrowBallisticsConstants.DefaultArrowMassKg);

            SinglePlaneCaster caster = new SinglePlaneCaster(distanceMeters, ArrowSurfaceKind.Target);
            List<Vector3> buffer = new List<Vector3>(256);

            ArrowPredictionResult prediction = ArrowTrajectoryPredictor.PredictTrajectory(
                launch,
                _config,
                buffer,
                caster);

            Assert.IsTrue(prediction.HasImpact, $"{distanceMeters}m 예측이 표적에 도달하지 못했습니다.");
            Assert.AreEqual(ArrowPredictionStopReason.FirstHit, prediction.StopReason);
            Assert.Greater(buffer.Count, 2);

            ArrowFlightSimulation simulation = new ArrowFlightSimulation();
            simulation.Launch(launch, _config, caster);
            while (simulation.IsFlying)
            {
                simulation.Advance(ArrowBallisticsConstants.StepSeconds);
            }

            Assert.IsTrue(simulation.HasFirstImpact, $"{distanceMeters}m 실제 비행이 표적에 도달하지 못했습니다.");

            float errorMeters = Vector3.Distance(prediction.ImpactPoint, simulation.FirstImpact.HitPoint);
            Assert.LessOrEqual(errorMeters, 0.01f, $"{distanceMeters}m 예측-실제 착탄 오차({errorMeters * 100f:F4}cm)가 1cm를 초과했습니다.");
            Assert.LessOrEqual(errorMeters, 0.0001f, "동일 적분·선분 검사이므로 오차가 사실상 0이어야 합니다.");
        }

        [Test]
        public void B4_All8AimAssistCombinations_DoNotAlterFlightTrajectoryWithin1Mm()
        {
            SinglePlaneCaster caster = new SinglePlaneCaster(50.0f, ArrowSurfaceKind.Target);
            float rad = 6.59f * Mathf.Deg2Rad;
            Vector3 direction = new Vector3(0f, Mathf.Sin(rad), Mathf.Cos(rad));
            ArrowLaunchParams launch = new ArrowLaunchParams(
                tipWorldPosition: new Vector3(0f, 1.3f, 0f),
                direction: direction,
                speedMetersPerSecond: 48.0f,
                massKg: ArrowBallisticsConstants.DefaultArrowMassKg);

            List<Vector3> sharedBuffer = new List<Vector3>(256);
            Vector3 baselineImpact = Vector3.zero;
            bool hasBaseline = false;

            for (int mask = 0; mask < 8; mask++)
            {
                ArrowAimAssistOptions options = new ArrowAimAssistOptions(
                    isReticleEnabled: (mask & 1) != 0,
                    isTrajectoryEnabled: (mask & 2) != 0,
                    isImpactMarkerEnabled: (mask & 4) != 0);

                if (options.IsReticleEnabled)
                {
                    ArrowTrajectoryPredictor.TryPredictReticleHit(
                        launch.TipWorldPosition,
                        launch.Direction,
                        60.0f,
                        _config,
                        out _,
                        caster);
                }

                if (options.IsTrajectoryEnabled || options.IsImpactMarkerEnabled)
                {
                    ArrowTrajectoryPredictor.PredictTrajectory(launch, _config, sharedBuffer, caster);
                }

                ArrowFlightSimulation simulation = new ArrowFlightSimulation();
                simulation.Launch(launch, _config, caster);
                while (simulation.IsFlying)
                {
                    simulation.Advance(ArrowBallisticsConstants.StepSeconds);
                }

                Assert.IsTrue(simulation.HasFirstImpact);

                if (!hasBaseline)
                {
                    baselineImpact = simulation.FirstImpact.HitPoint;
                    hasBaseline = true;
                }
                else
                {
                    float diff = Vector3.Distance(baselineImpact, simulation.FirstImpact.HitPoint);
                    Assert.LessOrEqual(diff, 0.001f, $"조준 보조 조합 {mask}의 착탄 차이({diff * 1000f:F4}mm)가 1mm를 초과했습니다.");
                }
            }
        }

        [Test]
        public void Prediction_StopsAtFirstImpactWithoutContinuingAfterPenetration()
        {
            TwoPlanesCaster twoPlanes = new TwoPlanesCaster(
                firstZ: 8.0f,
                firstKind: ArrowSurfaceKind.ThinWoodBoard,
                secondZ: 15.0f,
                secondKind: ArrowSurfaceKind.Target);

            ArrowLaunchParams launch = new ArrowLaunchParams(
                new Vector3(0f, 1.2f, 0f),
                Vector3.forward,
                48.0f,
                ArrowBallisticsConstants.DefaultArrowMassKg);

            List<Vector3> points = new List<Vector3>(128);
            ArrowPredictionResult prediction = ArrowTrajectoryPredictor.PredictTrajectory(launch, _config, points, twoPlanes);

            Assert.IsTrue(prediction.HasImpact);
            Assert.AreEqual(ArrowPredictionStopReason.FirstHit, prediction.StopReason);
            Assert.AreEqual(ArrowSurfaceKind.ThinWoodBoard, prediction.SurfaceKind);
            Assert.That(prediction.ImpactPoint.z, Is.EqualTo(8.0f).Within(0.001f));
        }

        [Test]
        public void Prediction_StopsAt3SecondsOrBoundsAndReticleIgnoresGravity()
        {
            // 1) 구역 경계 없이 발사 시 3초에 정확히 종료 (§4.3)
            _config.Configure(useRangeBounds: false, maxPredictionTimeSeconds: 3.0f);
            EmptyCaster emptyCaster = new EmptyCaster();
            ArrowLaunchParams upwardLaunch = new ArrowLaunchParams(
                new Vector3(0f, 1.3f, 0f),
                new Vector3(0f, 0.8f, 0.6f),
                48.0f);

            ArrowPredictionResult timeLimited = ArrowTrajectoryPredictor.PredictTrajectory(upwardLaunch, _config, null, emptyCaster);
            Assert.IsFalse(timeLimited.HasImpact);
            Assert.AreEqual(ArrowPredictionStopReason.MaxTimeReached, timeLimited.StopReason);
            Assert.That(timeLimited.PredictedFlightTime, Is.EqualTo(3.0f).Within(0.006f));

            // 2) 조준점은 낙차를 반영하지 않는 직선 Raycast (§4.3)
            SinglePlaneCaster planeAt20m = new SinglePlaneCaster(20.0f, ArrowSurfaceKind.Target);
            bool reticleHit = ArrowTrajectoryPredictor.TryPredictReticleHit(
                new Vector3(0f, 1.5f, 0f),
                Vector3.forward,
                50.0f,
                _config,
                out ArrowSegmentHit hit,
                planeAt20m);

            Assert.IsTrue(reticleHit);
            Assert.That(hit.HitPoint.y, Is.EqualTo(1.5f).Within(1e-5f));
            Assert.That(hit.HitPoint.z, Is.EqualTo(20.0f).Within(1e-5f));
        }

        private sealed class SinglePlaneCaster : IArrowSegmentCaster
        {
            private readonly float _planeZ;
            private readonly ArrowSurfaceMaterialSpec _spec;

            public SinglePlaneCaster(float planeZ, ArrowSurfaceKind kind)
            {
                _planeZ = planeZ;
                _spec = ArrowSurfaceMaterialSpec.CreatePreset(kind);
            }

            public bool TryCastSegment(
                Vector3 startPoint,
                Vector3 endPoint,
                int layerMask,
                in ArrowSurfaceMaterialSpec defaultMaterialSpec,
                Collider[] selfIgnoredColliders,
                ArrowPenetrationIgnoreEntry[] penetrationIgnores,
                int penetrationIgnoreCount,
                out ArrowSegmentHit hit)
            {
                if (startPoint.z <= _planeZ && endPoint.z >= _planeZ && endPoint.z > startPoint.z)
                {
                    float fraction = (_planeZ - startPoint.z) / (endPoint.z - startPoint.z);
                    Vector3 point = Vector3.Lerp(startPoint, endPoint, fraction);
                    hit = new ArrowSegmentHit(
                        point,
                        Vector3.back,
                        Vector3.Distance(startPoint, point),
                        fraction,
                        null,
                        null,
                        null,
                        _spec,
                        _spec.DefaultThicknessMeters);
                    return true;
                }

                hit = default;
                return false;
            }

            public Vector3 FindPenetrationExitPoint(
                Collider collider,
                Vector3 entryPoint,
                Vector3 incomingDirection,
                float thicknessMeters,
                float cosTheta)
            {
                return entryPoint + (incomingDirection.normalized * (thicknessMeters / Mathf.Max(cosTheta, 0.05f)));
            }
        }

        private sealed class TwoPlanesCaster : IArrowSegmentCaster
        {
            private readonly float _firstZ;
            private readonly ArrowSurfaceMaterialSpec _firstSpec;
            private readonly float _secondZ;
            private readonly ArrowSurfaceMaterialSpec _secondSpec;

            public TwoPlanesCaster(float firstZ, ArrowSurfaceKind firstKind, float secondZ, ArrowSurfaceKind secondKind)
            {
                _firstZ = firstZ;
                _firstSpec = ArrowSurfaceMaterialSpec.CreatePreset(firstKind);
                _secondZ = secondZ;
                _secondSpec = ArrowSurfaceMaterialSpec.CreatePreset(secondKind);
            }

            public bool TryCastSegment(
                Vector3 startPoint,
                Vector3 endPoint,
                int layerMask,
                in ArrowSurfaceMaterialSpec defaultMaterialSpec,
                Collider[] selfIgnoredColliders,
                ArrowPenetrationIgnoreEntry[] penetrationIgnores,
                int penetrationIgnoreCount,
                out ArrowSegmentHit hit)
            {
                if (startPoint.z <= _firstZ && endPoint.z >= _firstZ && endPoint.z > startPoint.z)
                {
                    float fraction = (_firstZ - startPoint.z) / (endPoint.z - startPoint.z);
                    Vector3 point = Vector3.Lerp(startPoint, endPoint, fraction);
                    hit = new ArrowSegmentHit(point, Vector3.back, Vector3.Distance(startPoint, point), fraction, null, null, null, _firstSpec, _firstSpec.DefaultThicknessMeters);
                    return true;
                }

                if (startPoint.z <= _secondZ && endPoint.z >= _secondZ && endPoint.z > startPoint.z)
                {
                    float fraction = (_secondZ - startPoint.z) / (endPoint.z - startPoint.z);
                    Vector3 point = Vector3.Lerp(startPoint, endPoint, fraction);
                    hit = new ArrowSegmentHit(point, Vector3.back, Vector3.Distance(startPoint, point), fraction, null, null, null, _secondSpec, _secondSpec.DefaultThicknessMeters);
                    return true;
                }

                hit = default;
                return false;
            }

            public Vector3 FindPenetrationExitPoint(
                Collider collider,
                Vector3 entryPoint,
                Vector3 incomingDirection,
                float thicknessMeters,
                float cosTheta)
            {
                return entryPoint + (incomingDirection.normalized * (thicknessMeters / Mathf.Max(cosTheta, 0.05f)));
            }
        }

        private sealed class EmptyCaster : IArrowSegmentCaster
        {
            public bool TryCastSegment(
                Vector3 startPoint,
                Vector3 endPoint,
                int layerMask,
                in ArrowSurfaceMaterialSpec defaultMaterialSpec,
                Collider[] selfIgnoredColliders,
                ArrowPenetrationIgnoreEntry[] penetrationIgnores,
                int penetrationIgnoreCount,
                out ArrowSegmentHit hit)
            {
                hit = default;
                return false;
            }

            public Vector3 FindPenetrationExitPoint(
                Collider collider,
                Vector3 entryPoint,
                Vector3 incomingDirection,
                float thicknessMeters,
                float cosTheta)
            {
                return entryPoint;
            }
        }
    }
}

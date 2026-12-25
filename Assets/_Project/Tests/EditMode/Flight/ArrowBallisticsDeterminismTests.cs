using System;
using BowSimulator.Flight;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Flight
{
    [TestFixture]
    public sealed class ArrowBallisticsDeterminismTests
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

        [Test]
        public void B1_SameLaunch100ShotsAt50m_ImpactSpreadWithin1Mm()
        {
            const int shotCount = 100;
            const float targetZ = 50.0f;
            float pitchRadians = 6.59f * Mathf.Deg2Rad;
            Vector3 direction = new Vector3(0f, Mathf.Sin(pitchRadians), Mathf.Cos(pitchRadians));
            ArrowLaunchParams launch = new ArrowLaunchParams(
                tipWorldPosition: new Vector3(0f, 1.3f, 0f),
                direction: direction,
                speedMetersPerSecond: 48.0f,
                massKg: ArrowBallisticsConstants.DefaultArrowMassKg);

            VerticalTargetPlaneCaster caster = new VerticalTargetPlaneCaster(targetZ, ArrowSurfaceKind.Target);
            ArrowFlightSimulation simulation = new ArrowFlightSimulation();

            Vector3 firstImpactPoint = Vector3.zero;
            float maxSpreadMeters = 0f;

            for (int i = 0; i < shotCount; i++)
            {
                bool didImpact = false;
                Vector3 impactPoint = Vector3.zero;

                simulation.Launch(launch, _config, caster);
                int guardSteps = 0;
                while (simulation.IsFlying && guardSteps < 600)
                {
                    simulation.Advance(
                        ArrowBallisticsConstants.StepSeconds,
                        onImpact: info =>
                        {
                            didImpact = true;
                            impactPoint = info.HitPoint;
                        });
                    guardSteps++;
                }

                Assert.IsTrue(didImpact, $"{i + 1}번째 발사가 50m 표적에 도달하지 못했습니다.");
                Assert.AreEqual(ArrowFlightState.Embedded, simulation.State);

                if (i == 0)
                {
                    firstImpactPoint = impactPoint;
                }
                else
                {
                    float spread = Vector3.Distance(firstImpactPoint, impactPoint);
                    if (spread > maxSpreadMeters)
                    {
                        maxSpreadMeters = spread;
                    }
                }
            }

            Assert.LessOrEqual(maxSpreadMeters, 0.001f, $"50m 100발 탄착 편차({maxSpreadMeters * 1000f:F4}mm)가 1mm 기준을 초과했습니다.");
        }

        [TestCase(5.0f, 0.11f, 0.05f, 47.5f, 33.9f)]
        [TestCase(10.0f, 0.21f, 0.22f, 47.1f, 33.2f)]
        [TestCase(20.0f, 0.43f, 0.87f, 46.3f, 32.1f)]
        [TestCase(30.0f, 0.64f, 2.00f, 45.6f, 31.2f)]
        [TestCase(50.0f, 1.10f, 5.70f, 44.6f, 29.8f)]
        public void HorizontalFullDrawFlight_MatchesSpecReferenceTable(
            float distanceMeters,
            float expectedTimeSeconds,
            float expectedDropMeters,
            float expectedSpeedMps,
            float expectedEnergyJoules)
        {
            Vector3 launchPos = new Vector3(0f, 10.0f, 0f);
            ArrowLaunchParams launch = new ArrowLaunchParams(
                tipWorldPosition: launchPos,
                direction: Vector3.forward,
                speedMetersPerSecond: 48.0f,
                massKg: ArrowBallisticsConstants.DefaultArrowMassKg);

            VerticalTargetPlaneCaster caster = new VerticalTargetPlaneCaster(distanceMeters, ArrowSurfaceKind.Target);
            ArrowFlightSimulation simulation = new ArrowFlightSimulation();
            simulation.Launch(launch, _config, caster);

            ArrowImpactInfo impact = default;
            bool hit = false;
            int guard = 0;
            while (simulation.IsFlying && guard < 1000)
            {
                simulation.Advance(
                    ArrowBallisticsConstants.StepSeconds,
                    onImpact: info =>
                    {
                        hit = true;
                        impact = info;
                    });
                guard++;
            }

            Assert.IsTrue(hit, $"{distanceMeters}m 평면에 도달하지 못했습니다.");

            float actualDrop = launchPos.y - impact.HitPoint.y;
            Assert.That(impact.FlightTimeAtImpact, Is.EqualTo(expectedTimeSeconds).Within(0.02f), "도달 시간 오차");
            Assert.That(actualDrop, Is.EqualTo(expectedDropMeters).Within(0.15f), "수평 낙차 오차");
            Assert.That(impact.IncomingSpeed, Is.EqualTo(expectedSpeedMps).Within(0.45f), "충돌 속도 오차");
            Assert.That(impact.IncomingEnergyJoules, Is.EqualTo(expectedEnergyJoules).Within(0.60f), "충돌 에너지 오차");
        }

        [Test]
        public void WindSlot_DefaultZero_NonZeroWindDeflectsLaterally()
        {
            VerticalTargetPlaneCaster caster = new VerticalTargetPlaneCaster(30.0f, ArrowSurfaceKind.Target);
            ArrowFlightSimulation simNoWind = new ArrowFlightSimulation();
            ArrowFlightSimulation simCrossWind = new ArrowFlightSimulation();

            ArrowLaunchParams noWindLaunch = new ArrowLaunchParams(
                new Vector3(0f, 5.0f, 0f),
                Vector3.forward,
                48.0f,
                ArrowBallisticsConstants.DefaultArrowMassKg,
                Vector3.zero);

            ArrowLaunchParams crossWindLaunch = new ArrowLaunchParams(
                new Vector3(0f, 5.0f, 0f),
                Vector3.forward,
                48.0f,
                ArrowBallisticsConstants.DefaultArrowMassKg,
                new Vector3(5.0f, 0f, 0f));

            simNoWind.Launch(noWindLaunch, _config, caster);
            simCrossWind.Launch(crossWindLaunch, _config, caster);

            while (simNoWind.IsFlying)
            {
                simNoWind.Advance(ArrowBallisticsConstants.StepSeconds);
            }

            while (simCrossWind.IsFlying)
            {
                simCrossWind.Advance(ArrowBallisticsConstants.StepSeconds);
            }

            Assert.That(simNoWind.FirstImpact.HitPoint.x, Is.EqualTo(0f).Within(1e-5f));
            Assert.Greater(simCrossWind.FirstImpact.HitPoint.x, 0.05f, "측풍 입력 시 X축 편향이 반영되어야 합니다.");
        }

        [Test]
        public void OutOfBounds_EndsFlightAndExcludedFromFieldLimit()
        {
            EmptySpaceSegmentCaster emptyCaster = new EmptySpaceSegmentCaster();
            ArrowFlightSimulation simulation = new ArrowFlightSimulation();

            ArrowLaunchParams launch = new ArrowLaunchParams(
                new Vector3(0f, 10.0f, 55.0f),
                Vector3.forward,
                48.0f,
                ArrowBallisticsConstants.DefaultArrowMassKg);

            ArrowFlightEndInfo endInfo = default;
            bool ended = false;
            simulation.Launch(launch, _config, emptyCaster);

            for (int i = 0; i < 400 && simulation.IsFlying; i++)
            {
                simulation.Advance(
                    ArrowBallisticsConstants.StepSeconds,
                    onFlightEnded: info =>
                    {
                        ended = true;
                        endInfo = info;
                    });
            }

            Assert.IsTrue(ended);
            Assert.AreEqual(ArrowFlightState.EndedOutOfBounds, simulation.State);
            Assert.AreEqual(ArrowFlightEndReason.OutOfBounds, endInfo.EndReason);
            Assert.IsFalse(endInfo.ShouldCountTowardFieldLimit);
            Assert.Greater(endInfo.FinalTipPosition.z, _config.RangeBoundsMax.z);
        }

        [Test]
        public void MaxFlightTimeExceeded_EndsAt12SecondsAndExcludedFromFieldLimit()
        {
            _config.Configure(
                useRangeBounds: false,
                maxFlightTimeSeconds: 12.0f);

            EmptySpaceSegmentCaster emptyCaster = new EmptySpaceSegmentCaster();
            ArrowFlightSimulation simulation = new ArrowFlightSimulation();

            ArrowLaunchParams launch = new ArrowLaunchParams(
                new Vector3(0f, 1.5f, 0f),
                Vector3.up,
                48.0f,
                ArrowBallisticsConstants.DefaultArrowMassKg);

            ArrowFlightEndInfo endInfo = default;
            bool ended = false;
            simulation.Launch(launch, _config, emptyCaster);

            for (int i = 0; i < 2500 && simulation.IsFlying; i++)
            {
                simulation.Advance(
                    ArrowBallisticsConstants.StepSeconds,
                    onFlightEnded: info =>
                    {
                        ended = true;
                        endInfo = info;
                    });
            }

            Assert.IsTrue(ended);
            Assert.AreEqual(ArrowFlightState.EndedTimeout, simulation.State);
            Assert.AreEqual(ArrowFlightEndReason.MaxFlightTimeExceeded, endInfo.EndReason);
            Assert.IsFalse(endInfo.ShouldCountTowardFieldLimit);
            Assert.That(endInfo.TotalFlightTime, Is.EqualTo(12.0f).Within(0.006f));
        }

        private sealed class VerticalTargetPlaneCaster : IArrowSegmentCaster
        {
            private readonly float _planeZ;
            private readonly ArrowSurfaceMaterialSpec _materialSpec;

            public VerticalTargetPlaneCaster(float planeZ, ArrowSurfaceKind kind)
            {
                _planeZ = planeZ;
                _materialSpec = ArrowSurfaceMaterialSpec.CreatePreset(kind);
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
                    float distance = Vector3.Distance(startPoint, point);
                    hit = new ArrowSegmentHit(
                        hitPoint: point,
                        hitNormal: Vector3.back,
                        distance: distance,
                        fraction: fraction,
                        collider: null,
                        surfaceCollider: null,
                        materialAsset: null,
                        materialSpec: _materialSpec,
                        thicknessMeters: _materialSpec.DefaultThicknessMeters);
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

        private sealed class EmptySpaceSegmentCaster : IArrowSegmentCaster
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

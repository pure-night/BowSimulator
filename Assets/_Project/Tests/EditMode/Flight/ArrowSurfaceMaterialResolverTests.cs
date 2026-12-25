using BowSimulator.Flight;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Flight
{
    [TestFixture]
    public sealed class ArrowSurfaceMaterialResolverTests
    {
        private const float MassKg = ArrowBallisticsConstants.DefaultArrowMassKg;

        // §4.5 B6 15칸 기본 행렬 (5재질 × 3조건)
        [TestCase(ArrowSurfaceKind.Target, 34.56f, 0f, ArrowImpactOutcome.Embed, 0.190f, 0f)]
        [TestCase(ArrowSurfaceKind.Target, 0.5f, 0f, ArrowImpactOutcome.Drop, 0f, 0f)]
        [TestCase(ArrowSurfaceKind.Target, 34.56f, 60f, ArrowImpactOutcome.Embed, 0.095f, 0f)]
        [TestCase(ArrowSurfaceKind.ThickWoodBox, 34.56f, 0f, ArrowImpactOutcome.Embed, 0.041f, 0f)]
        [TestCase(ArrowSurfaceKind.ThickWoodBox, 2.0f, 0f, ArrowImpactOutcome.Drop, 0f, 0f)]
        [TestCase(ArrowSurfaceKind.ThickWoodBox, 34.56f, 70f, ArrowImpactOutcome.Ricochet, 0f, 11.24f)]
        [TestCase(ArrowSurfaceKind.ThinWoodBoard, 34.56f, 0f, ArrowImpactOutcome.Penetrate, 0f, 24.56f)]
        [TestCase(ArrowSurfaceKind.ThinWoodBoard, 2.0f, 0f, ArrowImpactOutcome.Drop, 0f, 0f)]
        [TestCase(ArrowSurfaceKind.ThinWoodBoard, 34.56f, 70f, ArrowImpactOutcome.Ricochet, 0f, 11.24f)]
        [TestCase(ArrowSurfaceKind.SoilGrass, 34.56f, 0f, ArrowImpactOutcome.Embed, 0.200f, 0f)]
        [TestCase(ArrowSurfaceKind.SoilGrass, 0.5f, 0f, ArrowImpactOutcome.Drop, 0f, 0f)]
        [TestCase(ArrowSurfaceKind.SoilGrass, 34.56f, 80f, ArrowImpactOutcome.Ricochet, 0f, 12.09f)]
        [TestCase(ArrowSurfaceKind.StoneMetal, 34.56f, 0f, ArrowImpactOutcome.Ricochet, 0f, 4.23f)]
        [TestCase(ArrowSurfaceKind.StoneMetal, 2.0f, 0f, ArrowImpactOutcome.Drop, 0f, 0f)]
        [TestCase(ArrowSurfaceKind.StoneMetal, 34.56f, 70f, ArrowImpactOutcome.Ricochet, 0f, 15.46f)]
        public void B6_FifteenCellMatrix_MatchesSpecOutcomesAndMagnitudes(
            ArrowSurfaceKind kind,
            float energyJoules,
            float incidentAngleDegrees,
            ArrowImpactOutcome expectedOutcome,
            float expectedEmbedDepthMeters,
            float expectedRemainingEnergyJoules)
        {
            ArrowSurfaceMaterialData asset = ArrowSurfaceMaterialData.CreatePreset(kind);
            try
            {
                ArrowSurfaceMaterialSpec spec = asset.ToSpec();
                ArrowImpactResolution resolution = ResolveAtEnergyAndAngle(spec, spec.DefaultThicknessMeters, energyJoules, incidentAngleDegrees);

                Assert.AreEqual(expectedOutcome, resolution.Outcome, $"{kind} @ {energyJoules}J, {incidentAngleDegrees}deg");

                if (expectedOutcome == ArrowImpactOutcome.Embed)
                {
                    Assert.That(resolution.EmbedDepthMeters, Is.EqualTo(expectedEmbedDepthMeters).Within(0.002f));
                }
                else if (expectedOutcome == ArrowImpactOutcome.Penetrate || expectedOutcome == ArrowImpactOutcome.Ricochet)
                {
                    Assert.That(resolution.RemainingEnergyJoules, Is.EqualTo(expectedRemainingEnergyJoules).Within(0.15f));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        // §4.5 추가 경계 확인
        [TestCase(ArrowSurfaceKind.Target, 2.0f, 0f, ArrowImpactOutcome.Embed, 0.020f)]
        [TestCase(ArrowSurfaceKind.Target, 34.56f, 80.0f, ArrowImpactOutcome.Embed, 0.033f)]
        [TestCase(ArrowSurfaceKind.Target, 34.56f, 81.0f, ArrowImpactOutcome.Ricochet, 0f)]
        [TestCase(ArrowSurfaceKind.ThinWoodBoard, 8.0f, 0f, ArrowImpactOutcome.Embed, 0.040f)]
        [TestCase(ArrowSurfaceKind.ThinWoodBoard, 11.9f, 0f, ArrowImpactOutcome.Embed, 0.0595f)]
        [TestCase(ArrowSurfaceKind.ThinWoodBoard, 12.1f, 0f, ArrowImpactOutcome.Penetrate, 0f)]
        [TestCase(ArrowSurfaceKind.ThinWoodBoard, 10.0f, 45.0f, ArrowImpactOutcome.Embed, 0.050f)]
        [TestCase(ArrowSurfaceKind.ThinWoodBoard, 34.56f, 45.0f, ArrowImpactOutcome.Penetrate, 0f)]
        public void B6_AdditionalBoundaries_MatchSpecExactly(
            ArrowSurfaceKind kind,
            float energyJoules,
            float incidentAngleDegrees,
            ArrowImpactOutcome expectedOutcome,
            float expectedEmbedDepthMeters)
        {
            ArrowSurfaceMaterialSpec spec = ArrowSurfaceMaterialSpec.CreatePreset(kind);
            ArrowImpactResolution resolution = ResolveAtEnergyAndAngle(spec, spec.DefaultThicknessMeters, energyJoules, incidentAngleDegrees);

            Assert.AreEqual(expectedOutcome, resolution.Outcome);
            if (expectedOutcome == ArrowImpactOutcome.Embed)
            {
                Assert.That(resolution.EmbedDepthMeters, Is.EqualTo(expectedEmbedDepthMeters).Within(0.002f));
            }
        }

        // §4.4 관통 후 잔여 에너지·속도 표 검증 (48m/s & 60m/s, 0도 & 45도)
        [TestCase(48.0f, 0f, 10.00f, 24.56f, 40.46f)]
        [TestCase(48.0f, 45f, 14.14f, 20.42f, 36.89f)]
        [TestCase(60.0f, 0f, 10.00f, 44.00f, 54.16f)]
        [TestCase(60.0f, 45f, 14.14f, 39.86f, 51.55f)]
        public void ThinWoodBoardPenetration_MatchesSpecRemainingEnergyAndSpeed(
            float speedMps,
            float incidentAngleDegrees,
            float expectedCostW,
            float expectedRemainingEnergy,
            float expectedRemainingSpeed)
        {
            ArrowSurfaceMaterialSpec spec = ArrowSurfaceMaterialSpec.CreatePreset(ArrowSurfaceKind.ThinWoodBoard);
            float energy = ArrowBallisticsIntegrator.ComputeKineticEnergy(speedMps, MassKg);

            ArrowImpactResolution resolution = ResolveAtEnergyAndAngle(spec, 0.01f, energy, incidentAngleDegrees);

            Assert.AreEqual(ArrowImpactOutcome.Penetrate, resolution.Outcome);
            Assert.That(resolution.PenetrationCostJoules, Is.EqualTo(expectedCostW).Within(0.05f));
            Assert.That(resolution.RemainingEnergyJoules, Is.EqualTo(expectedRemainingEnergy).Within(0.05f));
            Assert.That(resolution.RemainingSpeed, Is.EqualTo(expectedRemainingSpeed).Within(0.10f));
        }

        [Test]
        public void RicochetTermination_FourthRicochetOrUnderHalfJouleConvertsToDrop()
        {
            ArrowSurfaceMaterialSpec stoneSpec = ArrowSurfaceMaterialSpec.CreatePreset(ArrowSurfaceKind.StoneMetal);

            // 1~3번째 튕김은 계속 비행, 4번째 튕김은 떨어짐으로 전환 (§4.4)
            for (int previousCount = 0; previousCount < 3; previousCount++)
            {
                ArrowImpactResolution bounce = ResolveAtEnergyAndAngle(stoneSpec, 0.8f, 34.56f, 70f, previousCount);
                Assert.AreEqual(ArrowImpactOutcome.Ricochet, bounce.Outcome);
                Assert.AreEqual(previousCount + 1, bounce.RicochetCountAfterImpact);
                Assert.IsFalse(bounce.WasConvertedFromRicochet);
            }

            ArrowImpactResolution fourth = ResolveAtEnergyAndAngle(stoneSpec, 0.8f, 34.56f, 70f, currentRicochetCount: 3);
            Assert.AreEqual(ArrowImpactOutcome.Drop, fourth.Outcome);
            Assert.AreEqual(4, fourth.RicochetCountAfterImpact);
            Assert.IsTrue(fourth.WasConvertedFromRicochet);

            // 튕김 직후 잔여 에너지가 0.5J 미만이면 첫 튕김이어도 떨어짐으로 전환 (§4.4)
            // 돌·금속 정면 수직 배율 0.35 -> 잔여 비율 0.1225 -> 3.5J * 0.1225 = 0.42875J < 0.5J
            ArrowImpactResolution lowEnergyBounce = ResolveAtEnergyAndAngle(stoneSpec, 0.8f, 3.5f, 0f, currentRicochetCount: 0);
            Assert.AreEqual(ArrowImpactOutcome.Drop, lowEnergyBounce.Outcome);
            Assert.IsTrue(lowEnergyBounce.WasConvertedFromRicochet);
            Assert.Less(lowEnergyBounce.RemainingEnergyJoules, 0.5f);
        }

        private static ArrowImpactResolution ResolveAtEnergyAndAngle(
            ArrowSurfaceMaterialSpec spec,
            float thicknessMeters,
            float energyJoules,
            float incidentAngleDegrees,
            int currentRicochetCount = 0)
        {
            float speed = ArrowBallisticsIntegrator.ComputeSpeedFromEnergy(energyJoules, MassKg);
            float rad = incidentAngleDegrees * Mathf.Deg2Rad;
            // 표면 법선이 -Z(0, 0, -1)일 때 진행 방향은 (sin θ, 0, cos θ)
            Vector3 direction = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 velocity = direction * speed;
            Vector3 hitPoint = new Vector3(0f, 1.2f, 8.0f);
            Vector3 normal = Vector3.back;
            float cosTheta = Mathf.Cos(rad);
            Vector3 exitPoint = hitPoint + (direction * (thicknessMeters / Mathf.Max(cosTheta, 0.05f)));

            return ArrowImpactResolver.Resolve(
                in spec,
                thicknessMeters,
                hitPoint,
                normal,
                velocity,
                MassKg,
                currentRicochetCount,
                ArrowBallisticsConstants.DefaultMinRicochetEnergyJoules,
                ArrowBallisticsConstants.DefaultDropOutwardSpeedMetersPerSecond,
                exitPoint);
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using BowSimulator.Flight;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Flight
{
    [TestFixture]
    public sealed class ArrowMaterialReactionPlayModeTests
    {
        private readonly List<Object> _spawnedObjects = new List<Object>();
        private readonly Dictionary<ArrowSurfaceKind, ArrowSurfaceMaterialData> _materials =
            new Dictionary<ArrowSurfaceKind, ArrowSurfaceMaterialData>();
        private ArrowFlightConfig _config;

        private UnityPhysicsSegmentCaster _caster;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _caster = new UnityPhysicsSegmentCaster(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene(), new ArrowSurfaceRegistry());
            _config = ArrowFlightConfig.CreateDefault();
            _spawnedObjects.Add(_config);

            ArrowSurfaceKind[] kinds =
            {
                ArrowSurfaceKind.Target,
                ArrowSurfaceKind.ThickWoodBox,
                ArrowSurfaceKind.ThinWoodBoard,
                ArrowSurfaceKind.SoilGrass,
                ArrowSurfaceKind.StoneMetal
            };

            for (int i = 0; i < kinds.Length; i++)
            {
                ArrowSurfaceMaterialData mat = ArrowSurfaceMaterialData.CreatePreset(kinds[i]);
                _materials[kinds[i]] = mat;
                _spawnedObjects.Add(mat);
            }

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = _spawnedObjects.Count - 1; i >= 0; i--)
            {
                if (_spawnedObjects[i] != null)
                {
                    Object.Destroy(_spawnedObjects[i]);
                }
            }

            _spawnedObjects.Clear();
            _materials.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator B6_RealPhysics_All15MatrixCellsAndAdditionalBoundaries_MatchSpec()
        {
            GameObject surfaceObj = new GameObject("TestSurface");
            surfaceObj.transform.position = new Vector3(0f, 1.5f, 3.0f);
            BoxCollider surfaceCollider = surfaceObj.AddComponent<BoxCollider>();
            ArrowSurfaceCollider marker = surfaceObj.AddComponent<ArrowSurfaceCollider>();
            _spawnedObjects.Add(surfaceObj);

            GameObject arrowObj = new GameObject("Arrow_B6");
            ArrowFlightController controller = arrowObj.AddComponent<ArrowFlightController>();
            controller.BindReferences(_caster, arrowObj.GetComponent<Rigidbody>(), arrowObj.GetComponentsInChildren<Collider>(true));
            controller.Configure(_config, useManualStepping: true);
            _spawnedObjects.Add(arrowObj);

            MatrixCase[] cases =
            {
                // 15칸 기본 행렬 (§4.5)
                new MatrixCase(ArrowSurfaceKind.Target, 34.56f, 0f, ArrowImpactOutcome.Embed, 0.190f),
                new MatrixCase(ArrowSurfaceKind.Target, 0.5f, 0f, ArrowImpactOutcome.Drop, 0f),
                new MatrixCase(ArrowSurfaceKind.Target, 34.56f, 60f, ArrowImpactOutcome.Embed, 0.095f),

                new MatrixCase(ArrowSurfaceKind.ThickWoodBox, 34.56f, 0f, ArrowImpactOutcome.Embed, 0.041f),
                new MatrixCase(ArrowSurfaceKind.ThickWoodBox, 2.0f, 0f, ArrowImpactOutcome.Drop, 0f),
                new MatrixCase(ArrowSurfaceKind.ThickWoodBox, 34.56f, 70f, ArrowImpactOutcome.Ricochet, 0f),

                new MatrixCase(ArrowSurfaceKind.ThinWoodBoard, 34.56f, 0f, ArrowImpactOutcome.Penetrate, 0f),
                new MatrixCase(ArrowSurfaceKind.ThinWoodBoard, 2.0f, 0f, ArrowImpactOutcome.Drop, 0f),
                new MatrixCase(ArrowSurfaceKind.ThinWoodBoard, 34.56f, 70f, ArrowImpactOutcome.Ricochet, 0f),

                new MatrixCase(ArrowSurfaceKind.SoilGrass, 34.56f, 0f, ArrowImpactOutcome.Embed, 0.200f),
                new MatrixCase(ArrowSurfaceKind.SoilGrass, 0.5f, 0f, ArrowImpactOutcome.Drop, 0f),
                new MatrixCase(ArrowSurfaceKind.SoilGrass, 34.56f, 80f, ArrowImpactOutcome.Ricochet, 0f),

                new MatrixCase(ArrowSurfaceKind.StoneMetal, 34.56f, 0f, ArrowImpactOutcome.Ricochet, 0f),
                new MatrixCase(ArrowSurfaceKind.StoneMetal, 2.0f, 0f, ArrowImpactOutcome.Drop, 0f),
                new MatrixCase(ArrowSurfaceKind.StoneMetal, 34.56f, 70f, ArrowImpactOutcome.Ricochet, 0f),

                // §4.5 추가 경계 확인
                new MatrixCase(ArrowSurfaceKind.Target, 2.0f, 0f, ArrowImpactOutcome.Embed, 0.020f),
                new MatrixCase(ArrowSurfaceKind.Target, 34.56f, 80f, ArrowImpactOutcome.Embed, 0.033f),
                new MatrixCase(ArrowSurfaceKind.Target, 34.56f, 81f, ArrowImpactOutcome.Ricochet, 0f),
                new MatrixCase(ArrowSurfaceKind.ThinWoodBoard, 8.0f, 0f, ArrowImpactOutcome.Embed, 0.040f),
                new MatrixCase(ArrowSurfaceKind.ThinWoodBoard, 11.9f, 0f, ArrowImpactOutcome.Embed, 0.0595f),
                new MatrixCase(ArrowSurfaceKind.ThinWoodBoard, 12.1f, 0f, ArrowImpactOutcome.Penetrate, 0f),
                new MatrixCase(ArrowSurfaceKind.ThinWoodBoard, 10.0f, 45f, ArrowImpactOutcome.Embed, 0.050f),
                new MatrixCase(ArrowSurfaceKind.ThinWoodBoard, 34.56f, 45f, ArrowImpactOutcome.Penetrate, 0f)
            };

            for (int i = 0; i < cases.Length; i++)
            {
                MatrixCase testCase = cases[i];
                ArrowSurfaceMaterialData mat = _materials[testCase.Kind];
                float thickness = testCase.Kind == ArrowSurfaceKind.ThinWoodBoard ? 0.01f : 0.25f;

                surfaceCollider.size = new Vector3(4.0f, 4.0f, thickness);
                surfaceObj.transform.rotation = Quaternion.Euler(0f, testCase.AngleDegrees, 0f);
                marker.Initialize(_caster.Registry, mat, overrideThickness: testCase.Kind == ArrowSurfaceKind.ThinWoodBoard, thicknessMeters: thickness, targetCollider: surfaceCollider);
                Physics.SyncTransforms();

                // 표면 앞쪽 0.01m 지점에서 중력 낙차를 미세 보정해 수평(+Z) 도달 에너지·입사각을 정밀하게 일치
                const float approachDistance = 0.01f;
                float halfThicknessAlongZ = (0.5f * thickness) / Mathf.Max(Mathf.Cos(testCase.AngleDegrees * Mathf.Deg2Rad), 0.1f);
                Vector3 launchPos = new Vector3(0f, 1.5f, 3.0f - halfThicknessAlongZ - approachDistance);
                float speed = ArrowBallisticsIntegrator.ComputeSpeedFromEnergy(testCase.EnergyJoules, ArrowBallisticsConstants.DefaultArrowMassKg);
                float gravityCompY = (ArrowBallisticsConstants.GravityMagnitude * approachDistance) / (speed * speed);
                Vector3 launchDir = new Vector3(0f, gravityCompY, 1f).normalized;

                ArrowImpactInfo firstImpact = default;
                bool didImpact = false;
                void HandleFirst(ArrowImpactInfo info)
                {
                    firstImpact = info;
                    didImpact = true;
                }

                controller.OnFirstImpact += HandleFirst;
                controller.ResetToIdle();
                controller.Launch(launchPos, launchDir, speed, ArrowBallisticsConstants.DefaultArrowMassKg);

                int guard = 0;
                while (controller.IsFlying && !didImpact && guard < 40)
                {
                    controller.StepFlight(ArrowBallisticsConstants.StepSeconds);
                    guard++;
                }

                controller.OnFirstImpact -= HandleFirst;

                Assert.IsTrue(didImpact, $"케이스 {i} ({testCase.Kind}, {testCase.EnergyJoules}J, {testCase.AngleDegrees}도) 충돌 미발생");
                Assert.AreEqual(
                    testCase.ExpectedOutcome,
                    firstImpact.Outcome,
                    $"케이스 {i} ({testCase.Kind}, {testCase.EnergyJoules}J, {testCase.AngleDegrees}도) 판정 불일치");

                if (testCase.ExpectedOutcome == ArrowImpactOutcome.Embed)
                {
                    Assert.That(firstImpact.EmbedDepthMeters, Is.EqualTo(testCase.ExpectedEmbedDepthMeters).Within(0.004f));
                }
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator UnmarkedCollider_DefaultsToStoneMetal_AndIgnoreMarkerPassesThrough()
        {
            // 표지 없는 바위(기본값 = 돌·금속)
            GameObject unmarkedRock = new GameObject("UnmarkedRock");
            unmarkedRock.transform.position = new Vector3(0f, 1.5f, 4.0f);
            BoxCollider rockCollider = unmarkedRock.AddComponent<BoxCollider>();
            rockCollider.size = new Vector3(2.0f, 2.0f, 0.5f);
            _spawnedObjects.Add(unmarkedRock);

            // 앞쪽 통과 대상(다른 화살·손·활 대용)
            GameObject ignoredObj = new GameObject("IgnoredPlayerPart");
            ignoredObj.transform.position = new Vector3(0f, 1.5f, 2.0f);
            BoxCollider ignoredCollider = ignoredObj.AddComponent<BoxCollider>();
            ignoredCollider.size = new Vector3(2.0f, 2.0f, 0.2f);
            ignoredObj.AddComponent<ArrowFlightIgnoreMarker>().Initialize(_caster.Registry, new Collider[] { ignoredCollider });
            _spawnedObjects.Add(ignoredObj);

            Physics.SyncTransforms();

            GameObject arrowObj = new GameObject("Arrow_UnmarkedAndIgnore");
            ArrowFlightController controller = arrowObj.AddComponent<ArrowFlightController>();
            controller.BindReferences(_caster, arrowObj.GetComponent<Rigidbody>(), arrowObj.GetComponentsInChildren<Collider>(true));
            controller.Configure(_config, useManualStepping: true);
            _spawnedObjects.Add(arrowObj);

            ArrowImpactInfo firstImpact = default;
            bool didImpact = false;
            controller.OnFirstImpact += info =>
            {
                firstImpact = info;
                didImpact = true;
            };

            controller.Launch(new Vector3(0f, 1.5f, 0f), Vector3.forward, 48.0f);

            int guard = 0;
            while (controller.IsFlying && !didImpact && guard < 100)
            {
                controller.StepFlight(ArrowBallisticsConstants.StepSeconds);
                guard++;
            }

            Assert.IsTrue(didImpact);
            Assert.AreEqual(rockCollider, firstImpact.HitCollider, "ArrowFlightIgnoreMarker가 붙은 Collider는 통과해야 합니다.");
            Assert.AreEqual(ArrowSurfaceKind.StoneMetal, firstImpact.SurfaceKind, "재질 미지정 Collider는 돌·금속 기본값이어야 합니다.");
            Assert.AreEqual(ArrowImpactOutcome.Ricochet, firstImpact.Outcome);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DropOutcome_EnablesRigidbodyWithOutwardSpeed_AndFourthRicochetDrops()
        {
            // 1) 약한 에너지(0.5J)로 표적에 충돌 -> 떨어짐 + Rigidbody 외향 초속 0.3m 확인 (§4.4)
            GameObject targetObj = new GameObject("DropTestTarget");
            targetObj.transform.position = new Vector3(0f, 1.5f, 1.0f);
            BoxCollider targetCollider = targetObj.AddComponent<BoxCollider>();
            targetCollider.size = new Vector3(2.0f, 2.0f, 0.2f);
            ArrowSurfaceCollider targetSurface = targetObj.AddComponent<ArrowSurfaceCollider>();
            targetSurface.Initialize(_caster.Registry, _materials[ArrowSurfaceKind.Target], targetCollider: targetCollider);
            _spawnedObjects.Add(targetObj);
            Physics.SyncTransforms();

            GameObject dropArrowObj = new GameObject("DropArrow");
            Rigidbody rb = dropArrowObj.AddComponent<Rigidbody>();
            ArrowFlightController dropController = dropArrowObj.AddComponent<ArrowFlightController>();
            dropController.BindReferences(_caster, dropArrowObj.GetComponent<Rigidbody>(), dropArrowObj.GetComponentsInChildren<Collider>(true));
            dropController.Configure(_config, useManualStepping: true, enableDynamicRigidbodyOnDrop: true);
            _spawnedObjects.Add(dropArrowObj);

            ArrowFlightEndInfo dropEnd = default;
            dropController.OnFlightEnded += info => dropEnd = info;

            float weakSpeed = ArrowBallisticsIntegrator.ComputeSpeedFromEnergy(0.5f, ArrowBallisticsConstants.DefaultArrowMassKg);
            dropController.Launch(new Vector3(0f, 1.5f, 0.88f), Vector3.forward, weakSpeed);

            int guard = 0;
            while (dropController.IsFlying && guard < 40)
            {
                dropController.StepFlight(ArrowBallisticsConstants.StepSeconds);
                guard++;
            }

            Assert.AreEqual(ArrowFlightState.Dropped, dropController.State);
            Assert.AreEqual(ArrowFlightEndReason.Dropped, dropEnd.EndReason);
            Assert.IsTrue(dropEnd.ShouldCountTowardFieldLimit);
            Assert.IsFalse(rb.isKinematic);
            Assert.That(rb.linearVelocity.magnitude, Is.EqualTo(0.3f).Within(0.01f));
            Assert.Less(rb.linearVelocity.z, 0f, "표면 법선(-Z) 바깥쪽으로 이탈해야 합니다.");

            // 2) 평행한 두 돌 벽 사이를 비스듬히 튕기며 4회차 튕김에서 떨어짐으로 전환되는지 확인 (§4.4)
            Object.Destroy(targetObj);
            yield return null;

            GameObject leftWall = new GameObject("LeftStoneWall");
            leftWall.transform.position = new Vector3(-0.20f, 2.0f, 5.0f);
            BoxCollider leftCol = leftWall.AddComponent<BoxCollider>();
            leftCol.size = new Vector3(0.2f, 6.0f, 20.0f);
            leftWall.AddComponent<ArrowSurfaceCollider>().Initialize(_caster.Registry, _materials[ArrowSurfaceKind.StoneMetal], targetCollider: leftCol);
            _spawnedObjects.Add(leftWall);

            GameObject rightWall = new GameObject("RightStoneWall");
            rightWall.transform.position = new Vector3(0.20f, 2.0f, 5.0f);
            BoxCollider rightCol = rightWall.AddComponent<BoxCollider>();
            rightCol.size = new Vector3(0.2f, 6.0f, 20.0f);
            rightWall.AddComponent<ArrowSurfaceCollider>().Initialize(_caster.Registry, _materials[ArrowSurfaceKind.StoneMetal], targetCollider: rightCol);
            _spawnedObjects.Add(rightWall);
            Physics.SyncTransforms();

            GameObject bounceArrowObj = new GameObject("FourthBounceArrow");
            ArrowFlightController bounceController = bounceArrowObj.AddComponent<ArrowFlightController>();
            bounceController.BindReferences(_caster, bounceArrowObj.GetComponent<Rigidbody>(), bounceArrowObj.GetComponentsInChildren<Collider>(true));
            bounceController.Configure(_config, useManualStepping: true);
            _spawnedObjects.Add(bounceArrowObj);

            List<ArrowImpactInfo> bounceImpacts = new List<ArrowImpactInfo>();
            ArrowFlightEndInfo bounceEnd = default;
            bounceController.OnAnyImpact += info => bounceImpacts.Add(info);
            bounceController.OnFlightEnded += info => bounceEnd = info;

            // 내측 간격 0.20m(X -0.10 ~ +0.10) 통로에 벽 기준 35도 각도로 60m/s 발사 -> 0.2초 내 4회 연속 충돌
            Vector3 launchDir = new Vector3(Mathf.Sin(35f * Mathf.Deg2Rad), 0.02f, Mathf.Cos(35f * Mathf.Deg2Rad)).normalized;
            bounceController.Launch(new Vector3(0f, 2.0f, 0f), launchDir, 60.0f);

            int bounceGuard = 0;
            while (bounceController.IsFlying && bounceGuard < 400)
            {
                bounceController.StepFlight(ArrowBallisticsConstants.StepSeconds);
                bounceGuard++;
            }

            Assert.AreEqual(4, bounceImpacts.Count, "1~3회 튕김 후 4회차 충돌에서 떨어짐으로 종료되어야 합니다.");
            Assert.AreEqual(ArrowImpactOutcome.Ricochet, bounceImpacts[0].Outcome);
            Assert.AreEqual(ArrowImpactOutcome.Ricochet, bounceImpacts[1].Outcome);
            Assert.AreEqual(ArrowImpactOutcome.Ricochet, bounceImpacts[2].Outcome);
            Assert.AreEqual(ArrowImpactOutcome.Drop, bounceImpacts[3].Outcome);
            Assert.IsTrue(bounceImpacts[3].WasConvertedFromRicochet);
            Assert.AreEqual(ArrowFlightEndReason.Dropped, bounceEnd.EndReason);
        }

        private readonly struct MatrixCase
        {
            public ArrowSurfaceKind Kind { get; }
            public float EnergyJoules { get; }
            public float AngleDegrees { get; }
            public ArrowImpactOutcome ExpectedOutcome { get; }
            public float ExpectedEmbedDepthMeters { get; }

            public MatrixCase(
                ArrowSurfaceKind kind,
                float energyJoules,
                float angleDegrees,
                ArrowImpactOutcome expectedOutcome,
                float expectedEmbedDepthMeters)
            {
                Kind = kind;
                EnergyJoules = energyJoules;
                AngleDegrees = angleDegrees;
                ExpectedOutcome = expectedOutcome;
                ExpectedEmbedDepthMeters = expectedEmbedDepthMeters;
            }
        }
    }
}

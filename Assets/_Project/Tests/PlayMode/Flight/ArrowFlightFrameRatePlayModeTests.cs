using System.Collections;
using System.Collections.Generic;
using BowSimulator.Flight;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Flight
{
    [TestFixture]
    public sealed class ArrowFlightFrameRatePlayModeTests
    {
        private readonly List<Object> _spawnedObjects = new List<Object>();
        private ArrowFlightConfig _config;
        private ArrowSurfaceMaterialData _targetMaterial;

        private UnityPhysicsSegmentCaster _caster;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _caster = new UnityPhysicsSegmentCaster(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene(), new ArrowSurfaceRegistry());
            _config = ArrowFlightConfig.CreateDefault();
            _targetMaterial = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.Target);
            _spawnedObjects.Add(_config);
            _spawnedObjects.Add(_targetMaterial);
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
            yield return null;
        }

        [UnityTest]
        public IEnumerator B2_FrameRates72_80_90_120HzAt50m_ImpactDifferenceWithin1Cm()
        {
            // 50m 표적 (앞면이 정확히 Z = 50.0m가 되도록 중심 Z = 50.125m, 두께 0.25m)
            CreateSurfaceWall(
                "Target50m",
                new Vector3(0f, 1.3f, 50.125f),
                new Vector3(4.0f, 4.0f, 0.25f),
                _targetMaterial);
            Physics.SyncTransforms();

            float pitchRad = 6.59f * Mathf.Deg2Rad;
            ArrowLaunchParams launch = new ArrowLaunchParams(
                tipWorldPosition: new Vector3(0f, 1.3f, 0f),
                direction: new Vector3(0f, Mathf.Sin(pitchRad), Mathf.Cos(pitchRad)),
                speedMetersPerSecond: 48.0f,
                massKg: ArrowBallisticsConstants.DefaultArrowMassKg);

            // B3: 실제 Unity Physics 예측 착탄점 먼저 산출
            List<Vector3> predictedPoints = new List<Vector3>(256);
            ArrowPredictionResult prediction = ArrowTrajectoryPredictor.PredictTrajectory(
                launch,
                _config,
                predictedPoints,
                _caster);
            Assert.IsTrue(prediction.HasImpact, "50m 표적에 대한 예측 착탄점이 계산되어야 합니다.");

            float[] frameRates = { 72f, 80f, 90f, 120f };
            Vector3[] impacts = new Vector3[frameRates.Length];

            ArrowFlightController controller = CreateIndependentVisualArrow("Arrow_B2", out Transform tipTransform);

            for (int i = 0; i < frameRates.Length; i++)
            {
                float dt = 1f / frameRates[i];
                ArrowImpactInfo firstImpact = default;
                ArrowFlightEndInfo endInfo = default;
                int firstImpactCount = 0;
                int endCount = 0;

                void HandleFirst(ArrowImpactInfo info)
                {
                    firstImpact = info;
                    firstImpactCount++;
                }

                void HandleEnd(ArrowFlightEndInfo info)
                {
                    endInfo = info;
                    endCount++;
                }

                controller.OnFirstImpact += HandleFirst;
                controller.OnFlightEnded += HandleEnd;

                controller.ResetToIdle();
                controller.Launch(launch);

                int guardFrames = 0;
                while (controller.IsFlying && guardFrames < 500)
                {
                    controller.StepFlight(dt);
                    guardFrames++;
                }

                controller.OnFirstImpact -= HandleFirst;
                controller.OnFlightEnded -= HandleEnd;

                Assert.AreEqual(1, firstImpactCount, $"{frameRates[i]}Hz에서 최초 충돌 통지가 1회 발생해야 합니다.");
                Assert.AreEqual(1, endCount, $"{frameRates[i]}Hz에서 비행 종료 통지가 1회 발생해야 합니다.");
                Assert.AreEqual(ArrowImpactOutcome.Embed, firstImpact.Outcome);
                Assert.AreEqual(ArrowFlightEndReason.Embedded, endInfo.EndReason);
                Assert.IsTrue(endInfo.ShouldCountTowardFieldLimit);

                // 시각 오브젝트의 촉 Transform이 박힌 촉 위치와 일치하는지 확인
                float tipAlignmentError = Vector3.Distance(tipTransform.position, firstImpact.EmbeddedTipPosition);
                Assert.LessOrEqual(tipAlignmentError, 0.001f, "독립 시각 오브젝트의 촉 위치가 박힌 위치와 일치해야 합니다.");

                // B3: 실제 Unity Physics 예측과 실제 착탄 오차 1cm 이하
                float predictionError = Vector3.Distance(prediction.ImpactPoint, firstImpact.HitPoint);
                Assert.LessOrEqual(predictionError, 0.01f, $"{frameRates[i]}Hz 예측-실제 오차({predictionError * 100f:F3}cm)가 1cm를 초과했습니다.");

                impacts[i] = firstImpact.HitPoint;
            }

            float maxDiffMeters = 0f;
            for (int i = 0; i < impacts.Length; i++)
            {
                for (int j = i + 1; j < impacts.Length; j++)
                {
                    float diff = Vector3.Distance(impacts[i], impacts[j]);
                    if (diff > maxDiffMeters)
                    {
                        maxDiffMeters = diff;
                    }
                }
            }

            Assert.LessOrEqual(maxDiffMeters, 0.01f, $"주사율별 50m 착탄 차이({maxDiffMeters * 100f:F4}cm)가 1cm 기준을 초과했습니다.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator AutonomousUpdateLoop_CompletesFlightAndNotifiesEvents()
        {
            CreateSurfaceWall(
                "Target5m",
                new Vector3(0f, 1.3f, 5.125f),
                new Vector3(2.0f, 2.0f, 0.25f),
                _targetMaterial);
            Physics.SyncTransforms();

            ArrowFlightController controller = CreateIndependentVisualArrow("Arrow_AutoUpdate", out _);
            controller.UseManualStepping = false;

            bool gotFirstImpact = false;
            bool gotFlightEnded = false;
            controller.OnFirstImpact += _ => gotFirstImpact = true;
            controller.OnFlightEnded += _ => gotFlightEnded = true;

            controller.Launch(
                tipWorldPosition: new Vector3(0f, 1.3f, 0f),
                direction: Vector3.forward,
                speedMetersPerSecond: 48.0f,
                massKg: ArrowBallisticsConstants.DefaultArrowMassKg);

            float elapsed = 0f;
            while (controller.IsFlying && elapsed < 2.0f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            Assert.IsFalse(controller.IsFlying, "Update 루프에서 5m 표적에 도달해 비행이 종료되어야 합니다.");
            Assert.IsTrue(gotFirstImpact);
            Assert.IsTrue(gotFlightEnded);
            Assert.AreEqual(ArrowFlightState.Embedded, controller.State);
        }

        private ArrowFlightController CreateIndependentVisualArrow(string objectName, out Transform tipTransform)
        {
            GameObject root = new GameObject(objectName);
            _spawnedObjects.Add(root);

            GameObject tipObj = new GameObject("Tip");
            tipObj.transform.SetParent(root.transform, false);
            tipObj.transform.localPosition = new Vector3(0f, 0f, 0.90f);
            tipTransform = tipObj.transform;

            ArrowFlightController controller = root.AddComponent<ArrowFlightController>();
            controller.BindReferences(_caster, root.GetComponent<Rigidbody>(), root.GetComponentsInChildren<Collider>(true));
            controller.Configure(
                config: _config,
                visualRoot: root.transform,
                tipPoint: tipTransform,
                useManualStepping: true);
            return controller;
        }

        private GameObject CreateSurfaceWall(
            string objectName,
            Vector3 position,
            Vector3 size,
            ArrowSurfaceMaterialData materialData)
        {
            GameObject wall = new GameObject(objectName);
            wall.transform.position = position;
            BoxCollider collider = wall.AddComponent<BoxCollider>();
            collider.size = size;

            ArrowSurfaceCollider surface = wall.AddComponent<ArrowSurfaceCollider>();
            surface.Initialize(_caster.Registry, materialData, overrideThickness: false, targetCollider: collider);

            _spawnedObjects.Add(wall);
            return wall;
        }
    }
}

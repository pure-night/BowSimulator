using System.Collections;
using System.Collections.Generic;
using BowSimulator.Flight;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Flight
{
    [TestFixture]
    public sealed class ArrowThinBoardPenetrationPlayModeTests
    {
        private readonly List<Object> _spawnedObjects = new List<Object>();
        private ArrowFlightConfig _config;
        private ArrowSurfaceMaterialData _thinBoardMaterial;
        private ArrowSurfaceMaterialData _targetMaterial;
        private ArrowSurfaceMaterialData _stoneMaterial;

        private UnityPhysicsSegmentCaster _caster;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _caster = new UnityPhysicsSegmentCaster(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene(), new ArrowSurfaceRegistry());
            _config = ArrowFlightConfig.CreateDefault();
            _thinBoardMaterial = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.ThinWoodBoard);
            _targetMaterial = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.Target);
            _stoneMaterial = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.StoneMetal);

            _spawnedObjects.Add(_config);
            _spawnedObjects.Add(_thinBoardMaterial);
            _spawnedObjects.Add(_targetMaterial);
            _spawnedObjects.Add(_stoneMaterial);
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
        public IEnumerator B5_ThinBoard1Cm_All8Combinations100ShotsEach_ZeroMissesAndSingleHitRecord()
        {
            // 1cm 두께 얇은 나무판 (§5.1: 0.6 x 0.6 x 0.01m)
            GameObject boardObj = new GameObject("ThinWoodBoard_1cm");
            boardObj.transform.position = new Vector3(0f, 1.2f, 2.0f);
            BoxCollider boardCollider = boardObj.AddComponent<BoxCollider>();
            boardCollider.size = new Vector3(0.6f, 0.6f, 0.01f);
            ArrowSurfaceCollider boardSurface = boardObj.AddComponent<ArrowSurfaceCollider>();
            boardSurface.Initialize(_caster.Registry, _thinBoardMaterial, overrideThickness: true, thicknessMeters: 0.01f, targetCollider: boardCollider);
            _spawnedObjects.Add(boardObj);

            // 관통 후 화살을 받아낼 뒤쪽 표적
            GameObject catcherObj = new GameObject("CatcherTarget");
            catcherObj.transform.position = new Vector3(0f, 1.2f, 5.0f);
            BoxCollider catcherCollider = catcherObj.AddComponent<BoxCollider>();
            catcherCollider.size = new Vector3(6.0f, 6.0f, 0.25f);
            ArrowSurfaceCollider catcherSurface = catcherObj.AddComponent<ArrowSurfaceCollider>();
            catcherSurface.Initialize(_caster.Registry, _targetMaterial, overrideThickness: false, targetCollider: catcherCollider);
            _spawnedObjects.Add(catcherObj);

            GameObject arrowObj = new GameObject("Arrow_B5");
            ArrowFlightController controller = arrowObj.AddComponent<ArrowFlightController>();
            controller.BindReferences(_caster, arrowObj.GetComponent<Rigidbody>(), arrowObj.GetComponentsInChildren<Collider>(true));
            controller.Configure(_config, useManualStepping: true);
            _spawnedObjects.Add(arrowObj);

            float[] speeds = { 48.0f, 60.0f };
            float[] angles = { 0.0f, 45.0f };
            float[] frameRates = { 72.0f, 120.0f };
            const int shotsPerCombination = 100;

            for (int a = 0; a < angles.Length; a++)
            {
                float angleDeg = angles[a];
                boardObj.transform.rotation = Quaternion.Euler(0f, angleDeg, 0f);
                Physics.SyncTransforms();

                for (int s = 0; s < speeds.Length; s++)
                {
                    float speed = speeds[s];
                    float expectedRemainingEnergy = GetExpectedRemainingEnergy(speed, angleDeg);

                    for (int f = 0; f < frameRates.Length; f++)
                    {
                        float dt = 1f / frameRates[f];
                        int missedBoardCount = 0;

                        for (int shot = 0; shot < shotsPerCombination; shot++)
                        {
                            int boardHitCount = 0;
                            int subsequentImpactCount = 0;
                            ArrowImpactInfo boardImpact = default;
                            ArrowImpactInfo catcherImpact = default;

                            void HandleAny(ArrowImpactInfo info)
                            {
                                if (info.HitCollider == boardCollider)
                                {
                                    boardHitCount++;
                                    boardImpact = info;
                                }
                                else if (info.HitCollider == catcherCollider)
                                {
                                    catcherImpact = info;
                                }
                            }

                            void HandleSubsequent(ArrowImpactInfo info)
                            {
                                subsequentImpactCount++;
                            }

                            controller.OnAnyImpact += HandleAny;
                            controller.OnSubsequentImpact += HandleSubsequent;

                            // 판 바로 앞(0.15m~0.45m 사이 미세 변화)에서 쏘아 5ms 스텝 내 다양한 위상에서 관통하도록 검증
                            float phaseOffset = 0.002f * (shot % 25);
                            Vector3 launchPos = new Vector3(0f, 1.2f, 1.75f - phaseOffset);
                            controller.ResetToIdle();
                            controller.Launch(launchPos, Vector3.forward, speed, ArrowBallisticsConstants.DefaultArrowMassKg);

                            int guard = 0;
                            while (controller.IsFlying && guard < 200)
                            {
                                controller.StepFlight(dt);
                                guard++;
                            }

                            controller.OnAnyImpact -= HandleAny;
                            controller.OnSubsequentImpact -= HandleSubsequent;

                            if (boardHitCount == 0)
                            {
                                missedBoardCount++;
                            }

                            Assert.AreEqual(
                                1,
                                boardHitCount,
                                $"속도 {speed}m/s, 각도 {angleDeg}도, {frameRates[f]}Hz, {shot + 1}번째 발사에서 1cm 판 충돌 기록이 정확히 1건이어야 합니다.");
                            Assert.AreEqual(ArrowImpactOutcome.Penetrate, boardImpact.Outcome);
                            Assert.That(boardImpact.RemainingEnergyJoules, Is.EqualTo(expectedRemainingEnergy).Within(0.35f));

                            Assert.GreaterOrEqual(subsequentImpactCount, 1, "관통 후 뒤쪽 표적과 후속 충돌이 발생해야 합니다.");
                            Assert.AreEqual(ArrowImpactOutcome.Embed, catcherImpact.Outcome);
                            Assert.IsTrue(catcherImpact.HasPenetratedPreviously);
                            Assert.AreEqual(ArrowFlightState.Embedded, controller.State);
                        }

                        Assert.AreEqual(0, missedBoardCount, $"조합({speed}m/s, {angleDeg}도, {frameRates[f]}Hz) 충돌 누락 발생");
                    }
                }
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator PenetrationRehit_AfterClearing1CmAndReboundingFromStone_HitsSameBoardAgain()
        {
            // 1cm 얇은 나무판 (Z = 2.0)
            GameObject boardObj = new GameObject("RehitBoard");
            boardObj.transform.position = new Vector3(0f, 1.2f, 2.0f);
            BoxCollider boardCollider = boardObj.AddComponent<BoxCollider>();
            boardCollider.size = new Vector3(2.0f, 2.0f, 0.01f);
            ArrowSurfaceCollider boardSurface = boardObj.AddComponent<ArrowSurfaceCollider>();
            boardSurface.Initialize(_caster.Registry, _thinBoardMaterial, overrideThickness: true, thicknessMeters: 0.01f, targetCollider: boardCollider);
            _spawnedObjects.Add(boardObj);

            // 판 출구(Z = 2.005)에서 15cm 뒤에 돌 벽(앞면 Z = 2.155)을 두어 관통 후 튕겨 되돌아오게 구성
            GameObject stoneObj = new GameObject("BackStoneWall");
            stoneObj.transform.position = new Vector3(0f, 1.2f, 2.355f);
            BoxCollider stoneCollider = stoneObj.AddComponent<BoxCollider>();
            stoneCollider.size = new Vector3(2.0f, 2.0f, 0.40f);
            ArrowSurfaceCollider stoneSurface = stoneObj.AddComponent<ArrowSurfaceCollider>();
            stoneSurface.Initialize(_caster.Registry, _stoneMaterial, overrideThickness: false, targetCollider: stoneCollider);
            _spawnedObjects.Add(stoneObj);
            Physics.SyncTransforms();

            GameObject arrowObj = new GameObject("Arrow_Rehit");
            ArrowFlightController controller = arrowObj.AddComponent<ArrowFlightController>();
            controller.BindReferences(_caster, arrowObj.GetComponent<Rigidbody>(), arrowObj.GetComponentsInChildren<Collider>(true));
            controller.Configure(_config, useManualStepping: true);
            _spawnedObjects.Add(arrowObj);

            List<ArrowImpactInfo> impacts = new List<ArrowImpactInfo>();
            controller.OnAnyImpact += info => impacts.Add(info);

            // 60m/s 정면 발사 -> 판 관통(44J 남음) -> 돌벽 튕김(약 5.39J 남음) -> 판 뒷면에 재충돌(5.39J -> 박힘)
            controller.Launch(new Vector3(0f, 1.2f, 1.90f), Vector3.forward, 60.0f, ArrowBallisticsConstants.DefaultArrowMassKg);

            int guard = 0;
            while (controller.IsFlying && guard < 200)
            {
                controller.StepFlight(ArrowBallisticsConstants.StepSeconds);
                guard++;
            }

            Assert.GreaterOrEqual(impacts.Count, 3, "관통 -> 돌벽 튕김 -> 같은 판 뒷면 재충돌까지 최소 3건의 충돌이 기록되어야 합니다.");
            Assert.AreEqual(boardCollider, impacts[0].HitCollider);
            Assert.AreEqual(ArrowImpactOutcome.Penetrate, impacts[0].Outcome);
            Assert.AreEqual(stoneCollider, impacts[1].HitCollider);
            Assert.AreEqual(ArrowImpactOutcome.Ricochet, impacts[1].Outcome);
            Assert.AreEqual(boardCollider, impacts[2].HitCollider);
            Assert.AreEqual(ArrowImpactOutcome.Embed, impacts[2].Outcome);
            Assert.IsTrue(impacts[2].HasRicochetedPreviously);
            Assert.IsTrue(impacts[2].HasPenetratedPreviously);
            yield return null;
        }

        private static float GetExpectedRemainingEnergy(float speedMps, float angleDegrees)
        {
            if (Mathf.Approximately(speedMps, 48.0f))
            {
                return Mathf.Approximately(angleDegrees, 0.0f) ? 24.56f : 20.42f;
            }

            return Mathf.Approximately(angleDegrees, 0.0f) ? 44.00f : 39.86f;
        }
    }
}

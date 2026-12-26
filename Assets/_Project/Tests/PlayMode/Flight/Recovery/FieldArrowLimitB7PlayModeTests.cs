using System.Collections;
using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Flight.Recovery
{
    [TestFixture]
    public sealed class FieldArrowLimitB7PlayModeTests
    {
        private readonly List<Object> _spawnedObjects = new List<Object>();
        private ArrowFlightConfig _flightConfig;
        private ArrowRecoveryConfig _recoveryConfig;
        private ArrowSurfaceMaterialData _targetMaterial;
        private FieldArrowManager _manager;

        private UnityPhysicsSegmentCaster _caster;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _caster = new UnityPhysicsSegmentCaster(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene(), new ArrowSurfaceRegistry());
            _flightConfig = ArrowFlightConfig.CreateDefault();
            _recoveryConfig = ArrowRecoveryConfig.CreateDefault();
            _targetMaterial = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.Target);

            _spawnedObjects.Add(_flightConfig);
            _spawnedObjects.Add(_recoveryConfig);
            _spawnedObjects.Add(_targetMaterial);

            GameObject managerObj = new GameObject("FieldArrowManager_B7");
            _manager = managerObj.AddComponent<FieldArrowManager>();
            _manager.Configure(_recoveryConfig, useManualTick: true);
            _spawnedObjects.Add(managerObj);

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
        public IEnumerator B7_SixtyFirstArrowPlaced_EvictsOldestSameFrame_Fades03s_AndProtectsHeldNockedFlying()
        {
            GameObject target = CreateTargetSurface("B7_TargetWall", new Vector3(0f, 1.5f, 6.0f), new Vector3(20f, 6f, 0.3f));
            Physics.SyncTransforms();

            // 보호 대상 3발 (손에 듦, 시위에 걸림, 비행 중) 먼저 등록 -> 60발에 포함되지 않고 제거 보호되어야 함
            ArrowFlightController heldArrow = CreateArrow("Protected_Held", out _);
            int heldId = _manager.RegisterHeldArrow(heldArrow);

            ArrowFlightController nockedArrow = CreateArrow("Protected_Nocked", out _);
            int nockedId = _manager.RegisterNockedArrow(nockedArrow);

            ArrowFlightController flyingArrow = CreateArrow("Protected_Flying", out _);
            int flyingId = _manager.RegisterLaunchedArrow(
                flyingArrow,
                new ArrowLaunchParams(new Vector3(-12f, 2.0f, 0f), Vector3.forward, 48.0f));
            flyingArrow.StepFlight(ArrowBallisticsConstants.StepSeconds);

            Assert.AreEqual(0, _manager.CountedFieldArrowCount);
            Assert.AreEqual(2, _manager.ProtectedArrowCount);
            Assert.AreEqual(1, _manager.FlyingArrowCount);

            // 실제 물리로 표적에 60발을 순차 발사해 박음
            List<int> embeddedIds = new List<int>(61);
            List<TestFadeTarget> fadeTargets = new List<TestFadeTarget>(61);

            for (int i = 0; i < 60; i++)
            {
                _manager.Tick(0.05f);
                ArrowFlightController arrow = CreateArrow($"Arrow_{i + 1}", out TestFadeTarget fadeTarget);
                float x = -6.0f + (i * 0.2f);
                int id = _manager.RegisterLaunchedArrow(
                    arrow,
                    new ArrowLaunchParams(new Vector3(x, 1.5f, 5.4f), Vector3.forward, 48.0f));
                StepControllerUntilNotFlying(arrow);

                embeddedIds.Add(id);
                fadeTargets.Add(fadeTarget);
            }

            Assert.AreEqual(60, _manager.CountedFieldArrowCount);
            Assert.AreEqual(0, _manager.FadingArrowCount);

            // 페이드 시작·진행·제거 이벤트 기록
            List<FieldArrowFadeUpdate> fadeStarts = new List<FieldArrowFadeUpdate>();
            List<FieldArrowRemovalInfo> removals = new List<FieldArrowRemovalInfo>();
            _manager.OnArrowFadeStarted += info => fadeStarts.Add(info);
            _manager.OnArrowRemoved += info => removals.Add(info);

            // 61번째 화살 발사 및 착탄
            _manager.Tick(0.05f);
            ArrowFlightController arrow61 = CreateArrow("Arrow_61", out _);
            int id61 = _manager.RegisterLaunchedArrow(
                arrow61,
                new ArrowLaunchParams(new Vector3(6.5f, 1.5f, 5.4f), Vector3.forward, 48.0f));
            StepControllerUntilNotFlying(arrow61);
            embeddedIds.Add(id61);

            // 같은 프레임에 가장 오래된 1발(1번)만 셈에서 빠지고 0.3초 페이드 진입
            Assert.AreEqual(60, _manager.CountedFieldArrowCount);
            Assert.AreEqual(1, _manager.FadingArrowCount);
            Assert.AreEqual(1, fadeStarts.Count);
            Assert.AreEqual(embeddedIds[0], fadeStarts[0].ArrowId);
            Assert.That(fadeStarts[0].DurationSeconds, Is.EqualTo(0.30f).Within(0.0005f));

            Assert.IsTrue(_manager.TryGetArrowSnapshot(embeddedIds[0], out FieldArrowSnapshot oldestSnap));
            Assert.AreEqual(FieldArrowState.FadingOut, oldestSnap.State);
            Assert.That(fadeTargets[0].LastAlpha, Is.EqualTo(1f).Within(0.001f));

            // 사라지는 중인 화살은 후보 조회 제외 및 쥐기 거부 (§4.6)
            Assert.IsFalse(_manager.TryBeginGrab(embeddedIds[0], oldestSnap.VisualRoot.position, out FieldArrowGrabResult grabFading));
            Assert.AreEqual(FieldArrowGrabOutcome.Rejected, grabFading.Outcome);
            Assert.IsFalse(_manager.TryFindGrabCandidate(oldestSnap.VisualRoot.position, out _));

            // 2~61번 및 보호 대상(Held/Nocked/Flying)은 모두 유지
            for (int i = 1; i < embeddedIds.Count; i++)
            {
                Assert.IsTrue(_manager.TryGetArrowSnapshot(embeddedIds[i], out FieldArrowSnapshot keptSnap));
                Assert.AreEqual(FieldArrowState.Embedded, keptSnap.State);
            }

            Assert.IsTrue(_manager.TryGetArrowSnapshot(heldId, out FieldArrowSnapshot heldSnap));
            Assert.AreEqual(FieldArrowState.Held, heldSnap.State);
            Assert.IsTrue(_manager.TryGetArrowSnapshot(nockedId, out FieldArrowSnapshot nockedSnap));
            Assert.AreEqual(FieldArrowState.Nocked, nockedSnap.State);
            Assert.IsTrue(_manager.TryGetArrowSnapshot(flyingId, out FieldArrowSnapshot flyingSnap));
            Assert.AreEqual(FieldArrowState.Flying, flyingSnap.State);

            // 0.15초 경과 -> 알파 ~0.5, 아직 제거 전
            _manager.Tick(0.15f);
            Assert.AreEqual(1, _manager.FadingArrowCount);
            Assert.AreEqual(0, removals.Count);
            Assert.That(fadeTargets[0].LastAlpha, Is.EqualTo(0.5f).Within(0.01f));

            // 0.15초 추가 경과(총 0.30초) -> 알파 0 및 최종 제거(FieldLimitEvicted)
            _manager.Tick(0.15f);
            Assert.AreEqual(0, _manager.FadingArrowCount);
            Assert.AreEqual(1, removals.Count);
            Assert.AreEqual(embeddedIds[0], removals[0].ArrowId);
            Assert.AreEqual(FieldArrowRemovalReason.FieldLimitEvicted, removals[0].Reason);
            Assert.That(fadeTargets[0].LastAlpha, Is.EqualTo(0f).Within(0.001f));
            Assert.IsFalse(_manager.TryGetArrowSnapshot(embeddedIds[0], out _));

            Assert.IsNotNull(target);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlacementOrder_PrioritizesPlacedTime_AndBreaksSameTimeTieByReleaseSequence()
        {
            GameObject nearTarget = CreateTargetSurface("NearTarget_Tie", new Vector3(-2f, 1.5f, 3.0f), new Vector3(3f, 3f, 0.3f));
            GameObject farTarget = CreateTargetSurface("FarTarget_Tie", new Vector3(2f, 1.5f, 10.0f), new Vector3(3f, 3f, 0.3f));
            Physics.SyncTransforms();

            // 1) 같은 시각(t=1.0)에 놓인 3발: 발사 순서 1(A) -> 발사 순서 2(B) -> 손 놓음 순서 3(C)
            _manager.Tick(1.0f);
            ArrowFlightController arrowA = CreateArrow("Tie_A", out _);
            int idA = _manager.RegisterLaunchedArrow(
                arrowA,
                new ArrowLaunchParams(new Vector3(-2.4f, 1.5f, 2.5f), Vector3.forward, 48.0f));

            ArrowFlightController arrowB = CreateArrow("Tie_B", out _);
            int idB = _manager.RegisterLaunchedArrow(
                arrowB,
                new ArrowLaunchParams(new Vector3(-1.6f, 1.5f, 2.5f), Vector3.forward, 48.0f));

            // 두 발사 화살을 같은 매니저 시각(t=1.0)에 착탄시키고, 같은 시각에 손에서 놓은 C 등록
            StepControllerUntilNotFlying(arrowA);
            StepControllerUntilNotFlying(arrowB);

            ArrowFlightController arrowC = CreateArrow("Tie_C_Dropped", out _);
            arrowC.ApplyExternalRootPose(new Vector3(0f, 1.0f, 2.0f), Quaternion.identity);
            int idC = _manager.RegisterDroppedArrow(arrowC);

            // 2) 먼저 발사했지만 멀어서 늦게 착탄한 D vs 나중에 발사했지만 가까워서 먼저 착탄한 E
            _manager.Tick(0.5f); // t = 1.5
            ArrowFlightController arrowD = CreateArrow("Far_D", out _);
            int idD = _manager.RegisterLaunchedArrow(
                arrowD,
                new ArrowLaunchParams(new Vector3(2.0f, 1.5f, 2.0f), Vector3.forward, 48.0f));

            ArrowFlightController arrowE = CreateArrow("Near_E", out _);
            int idE = _manager.RegisterLaunchedArrow(
                arrowE,
                new ArrowLaunchParams(new Vector3(-2.0f, 1.5f, 2.5f), Vector3.forward, 48.0f));

            // E가 t=1.6에 먼저 착탄, D가 t=2.0에 나중에 착탄
            _manager.Tick(0.1f); // t = 1.6
            StepControllerUntilNotFlying(arrowE);

            _manager.Tick(0.4f); // t = 2.0
            StepControllerUntilNotFlying(arrowD);

            // 나머지 55발을 t=3.0 이후에 추가해 총 60발 도달
            for (int i = 0; i < 55; i++)
            {
                _manager.Tick(0.05f);
                ArrowFlightController filler = CreateArrow($"Filler_{i}", out _);
                filler.ApplyExternalRootPose(new Vector3(-8f + (i * 0.25f), 1.0f, 15f), Quaternion.identity);
                _manager.RegisterPreEmbeddedArrow(filler, 0.10f);
            }

            Assert.AreEqual(60, _manager.CountedFieldArrowCount);

            List<int> evictedOrder = new List<int>();
            _manager.OnArrowFadeStarted += info => evictedOrder.Add(info.ArrowId);

            // 5발을 더 놓으면 정확히 A -> B -> C -> E(일찍 놓임) -> D(늦게 놓임) 순으로 퇴출되어야 함
            for (int i = 0; i < 5; i++)
            {
                _manager.Tick(0.05f);
                ArrowFlightController extra = CreateArrow($"Extra_{i}", out _);
                extra.ApplyExternalRootPose(new Vector3(5f + i, 1.0f, 15f), Quaternion.identity);
                _manager.RegisterPreEmbeddedArrow(extra, 0.10f);
            }

            Assert.AreEqual(5, evictedOrder.Count);
            Assert.AreEqual(idA, evictedOrder[0], "동일 시각 착탄 시 먼저 발사한 A가 1순위 퇴출이어야 합니다.");
            Assert.AreEqual(idB, evictedOrder[1], "동일 시각 착탄 시 두 번째 발사 B가 2순위 퇴출이어야 합니다.");
            Assert.AreEqual(idC, evictedOrder[2], "동일 시각 낙하 C가 3순위 퇴출이어야 합니다.");
            Assert.AreEqual(idE, evictedOrder[3], "나중에 발사했더라도 먼저 놓인 E가 D보다 먼저 퇴출되어야 합니다.");
            Assert.AreEqual(idD, evictedOrder[4], "먼저 발사했더라도 늦게 놓인 D가 E보다 뒤에 퇴출되어야 합니다.");

            Assert.IsNotNull(nearTarget);
            Assert.IsNotNull(farTarget);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EmbeddedGrabbedProtection_AndCancelRestoringOriginalOrder_EvictsOldestWhenOver60()
        {
            List<int> ids = new List<int>(62);
            List<ArrowFlightController> arrows = new List<ArrowFlightController>(62);

            for (int i = 0; i < 60; i++)
            {
                _manager.Tick(0.05f);
                ArrowFlightController arrow = CreateArrow($"Embed_{i + 1}", out _);
                arrow.ApplyExternalRootPose(new Vector3(-6f + (i * 0.2f), 1.3f, 5f), Quaternion.identity);
                ids.Add(_manager.RegisterPreEmbeddedArrow(arrow, 0.12f));
                arrows.Add(arrow);
            }

            // 1) 가장 오래된 1번 화살을 잡고 뽑는 중 -> 보호되어 60발 셈에서 빠짐(59발)
            Assert.IsTrue(_manager.TryBeginGrab(ids[0], arrows[0].VisualRoot.position, out _));
            Assert.AreEqual(59, _manager.CountedFieldArrowCount);
            Assert.AreEqual(1, _manager.ProtectedArrowCount);

            // 61번째 화살이 놓여도 60발(2~61번)이므로 1번은 보호 유지, 퇴출 0건
            _manager.Tick(0.05f);
            ArrowFlightController arrow61 = CreateArrow("Embed_61", out _);
            arrow61.ApplyExternalRootPose(new Vector3(7f, 1.3f, 5f), Quaternion.identity);
            int id61 = _manager.RegisterPreEmbeddedArrow(arrow61, 0.12f);
            Assert.AreEqual(60, _manager.CountedFieldArrowCount);
            Assert.AreEqual(0, _manager.FadingArrowCount);

            // 1번 화살을 뽑지 않고 놓음 -> 원래 순서로 복귀하면서 61발 초과 -> 가장 오래된 1번 자신이 즉시 0.3초 페이드 퇴출
            Assert.IsTrue(_manager.CancelEmbeddedPull(ids[0], FieldArrowPullCancelReason.ReleasedBeforeComplete, out FieldArrowPullCancelResult cancelOldest));
            Assert.IsTrue(cancelOldest.WasEvictedImmediately);
            Assert.AreEqual(60, _manager.CountedFieldArrowCount);
            Assert.AreEqual(1, _manager.FadingArrowCount);
            Assert.IsTrue(_manager.TryGetArrowSnapshot(ids[0], out FieldArrowSnapshot oldestFading));
            Assert.AreEqual(FieldArrowState.FadingOut, oldestFading.State);

            // 페이드 완료 처리
            _manager.Tick(0.35f);
            Assert.AreEqual(0, _manager.FadingArrowCount);

            // 2) 가장 최신(61번) 화살을 잡고 있는 동안 62번째가 놓인 뒤 61번을 취소 -> 61번은 유지되고 가장 오래된 2번이 퇴출됨
            Assert.IsTrue(_manager.TryBeginGrab(id61, arrow61.VisualRoot.position, out _));
            Assert.AreEqual(59, _manager.CountedFieldArrowCount);

            _manager.Tick(0.05f);
            ArrowFlightController arrow62 = CreateArrow("Embed_62", out _);
            arrow62.ApplyExternalRootPose(new Vector3(7.5f, 1.3f, 5f), Quaternion.identity);
            _manager.RegisterPreEmbeddedArrow(arrow62, 0.12f);
            Assert.AreEqual(60, _manager.CountedFieldArrowCount);

            int evictedOnCancel = 0;
            _manager.OnArrowFadeStarted += info => evictedOnCancel = info.ArrowId;

            Assert.IsTrue(_manager.CancelEmbeddedPull(id61, FieldArrowPullCancelReason.ReleasedBeforeComplete, out FieldArrowPullCancelResult cancelNewest));
            Assert.IsFalse(cancelNewest.WasEvictedImmediately);
            Assert.AreEqual(ids[1], evictedOnCancel, "최신 화살 취소로 60발을 넘기면 원래 순서상 가장 오래된 2번 화살이 퇴출되어야 합니다.");
            Assert.IsTrue(_manager.TryGetArrowSnapshot(id61, out FieldArrowSnapshot kept61));
            Assert.AreEqual(FieldArrowState.Embedded, kept61.State);

            yield return null;
        }

        [UnityTest]
        public IEnumerator RecoveredArrowRePlaced_UsesNewPlacementTime_AndPoolReentrancyOnRemovedIsSafe()
        {
            List<int> ids = new List<int>(60);
            List<ArrowFlightController> arrows = new List<ArrowFlightController>(60);

            for (int i = 0; i < 60; i++)
            {
                _manager.Tick(0.05f);
                ArrowFlightController arrow = CreateArrow($"ReuseOrder_{i + 1}", out _);
                arrow.ApplyExternalRootPose(new Vector3(-6f + (i * 0.2f), 1.3f, 5f), Quaternion.identity);
                ids.Add(_manager.RegisterPreEmbeddedArrow(arrow, 0.10f));
                arrows.Add(arrow);
            }

            // 가장 오래된 1번 화살을 뽑아 회수한 뒤 새 시각에 다시 놓음 (§4.6)
            Vector3 grabStart = arrows[0].VisualRoot.position + (arrows[0].VisualRoot.forward * 0.3f);
            Assert.IsTrue(_manager.TryBeginGrab(ids[0], grabStart, out FieldArrowGrabResult grab));
            Assert.IsTrue(_manager.UpdateEmbeddedPull(ids[0], grabStart - (arrows[0].VisualRoot.forward * (grab.RequiredPullDistanceMeters + 0.05f)), out FieldArrowPullUpdateResult pullDone));
            Assert.AreEqual(FieldArrowPullStatus.Completed, pullDone.Status);

            _manager.Tick(1.0f);
            Assert.IsTrue(_manager.DropTrackedArrow(ids[0]));
            Assert.AreEqual(60, _manager.CountedFieldArrowCount);

            // 61번째가 놓이면 재사용된 1번이 아니라 원래 2번 화살이 퇴출되어야 함
            int evictedId = 0;
            _manager.OnArrowFadeStarted += info => evictedId = info.ArrowId;

            _manager.Tick(0.05f);
            ArrowFlightController extra = CreateArrow("ReuseOrder_61", out _);
            extra.ApplyExternalRootPose(new Vector3(8f, 1.3f, 5f), Quaternion.identity);
            _manager.RegisterPreEmbeddedArrow(extra, 0.10f);

            Assert.AreEqual(ids[1], evictedId, "회수 후 다시 놓인 1번은 새 시각으로 계산되므로 2번 화살이 퇴출되어야 합니다.");
            Assert.IsTrue(_manager.TryGetArrowSnapshot(ids[0], out FieldArrowSnapshot reusedStillPresent));
            Assert.AreEqual(FieldArrowState.Dropped, reusedStillPresent.State);

            // OnArrowRemoved 콜백 내부에서 즉시 풀 재등록해도 재진입으로 상태가 깨지지 않음 검증
            int reRegisteredId = 0;
            _manager.OnArrowRemoved += info =>
            {
                if (info.ArrowId == ids[1])
                {
                    reRegisteredId = _manager.RegisterHeldArrow(info.FlightController);
                }
            };

            _manager.Tick(0.35f);
            Assert.Greater(reRegisteredId, 0);
            Assert.IsTrue(_manager.TryGetArrowSnapshot(reRegisteredId, out FieldArrowSnapshot pooledSnap));
            Assert.AreEqual(FieldArrowState.Held, pooledSnap.State);
            Assert.IsTrue(arrows[1] != null);

            yield return null;
        }

        private ArrowFlightController CreateArrow(string name, out TestFadeTarget fadeTarget)
        {
            GameObject go = new GameObject(name);
            fadeTarget = go.AddComponent<TestFadeTarget>();
            ArrowFlightController controller = go.AddComponent<ArrowFlightController>();
            controller.BindReferences(_caster, go.GetComponent<Rigidbody>(), go.GetComponentsInChildren<Collider>(true), fadeTarget);
            controller.Configure(
                _flightConfig,
                visualRoot: go.transform,
                tipLocalOffset: new Vector3(0f, 0f, 0.9f),
                useManualStepping: true,
                enableDynamicRigidbodyOnDrop: false,
                autoDestroyOnOutOfBoundsOrTimeout: false);
            _spawnedObjects.Add(go);
            return controller;
        }

        private GameObject CreateTargetSurface(string name, Vector3 position, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.position = position;
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.size = size;
            ArrowSurfaceCollider surface = go.AddComponent<ArrowSurfaceCollider>();
            surface.Initialize(_caster.Registry, _targetMaterial, false, 0.25f, col);
            _spawnedObjects.Add(go);
            return go;
        }

        private static void StepControllerUntilNotFlying(ArrowFlightController controller, int maxSteps = 400)
        {
            int guard = 0;
            while (controller.IsFlying && guard < maxSteps)
            {
                controller.StepFlight(ArrowBallisticsConstants.StepSeconds);
                guard++;
            }
        }

        private sealed class TestFadeTarget : MonoBehaviour, IArrowFadeTarget
        {
            public float LastAlpha { get; private set; } = 1f;
            public int CallCount { get; private set; }

            public void SetFadeAlpha(float normalizedAlpha)
            {
                LastAlpha = normalizedAlpha;
                CallCount++;
            }
        }
    }
}

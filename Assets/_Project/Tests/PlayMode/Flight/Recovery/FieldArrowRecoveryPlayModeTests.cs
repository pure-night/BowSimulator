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
    public sealed class FieldArrowRecoveryPlayModeTests
    {
        private readonly List<Object> _spawnedObjects = new List<Object>();
        private ArrowFlightConfig _flightConfig;
        private ArrowRecoveryConfig _recoveryConfig;
        private ArrowSurfaceMaterialData _targetMaterial;
        private ArrowSurfaceMaterialData _thinBoardMaterial;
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
            _thinBoardMaterial = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.ThinWoodBoard);

            _spawnedObjects.Add(_flightConfig);
            _spawnedObjects.Add(_recoveryConfig);
            _spawnedObjects.Add(_targetMaterial);
            _spawnedObjects.Add(_thinBoardMaterial);

            GameObject managerObj = new GameObject("FieldArrowManager_Test");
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
        public IEnumerator TryFindGrabCandidate_UsesNockRootPlusZ09mShaft_And8cmGrabRadius()
        {
            ArrowFlightController arrowA = CreateArrow("Arrow_A", withRigidbody: false, tipLocalOffsetZ: 0.9f);
            arrowA.ApplyExternalRootPose(new Vector3(0f, 1.3f, 2.0f), Quaternion.identity);
            int idA = _manager.RegisterPreEmbeddedArrow(arrowA, 0.12f);

            ArrowFlightController arrowB = CreateArrow("Arrow_B", withRigidbody: false, tipLocalOffsetZ: 0.9f);
            arrowB.ApplyExternalRootPose(new Vector3(0.10f, 1.3f, 2.0f), Quaternion.identity);
            int idB = _manager.RegisterPreEmbeddedArrow(arrowB, 0.12f);

            // 화살 A 중간(z=2.45)에서 7.9cm 떨어진 위치 -> 후보 검출 및 화살대 최근접점 일치
            Vector3 nearA = new Vector3(-0.079f, 1.3f, 2.45f);
            Assert.IsTrue(_manager.TryFindGrabCandidate(nearA, out FieldArrowGrabCandidate candidate));
            Assert.AreEqual(idA, candidate.ArrowId);
            Assert.AreEqual(FieldArrowState.Embedded, candidate.State);
            Assert.That(candidate.DistanceMeters, Is.EqualTo(0.079f).Within(0.001f));
            Assert.That(Vector3.Distance(candidate.ClosestShaftPoint, new Vector3(0f, 1.3f, 2.45f)), Is.LessThan(0.001f));
            Assert.That(Vector3.Distance(candidate.ShaftNockPosition, new Vector3(0f, 1.3f, 2.0f)), Is.LessThan(0.001f));
            Assert.That(Vector3.Distance(candidate.ShaftTipPosition, new Vector3(0f, 1.3f, 2.9f)), Is.LessThan(0.001f));

            // 촉 끝(z=2.90) 바로 앞 7.5cm -> 8cm 반경 내 검출, 최근접점은 촉(2.90)
            Vector3 nearTip = new Vector3(0f, 1.3f, 2.975f);
            Assert.IsTrue(_manager.TryFindGrabCandidate(nearTip, out FieldArrowGrabCandidate tipCandidate));
            Assert.AreEqual(idA, tipCandidate.ArrowId);
            Assert.That(Vector3.Distance(tipCandidate.ClosestShaftPoint, new Vector3(0f, 1.3f, 2.9f)), Is.LessThan(0.001f));

            // 8.1cm 바깥 -> 미검출
            Vector3 tooFar = new Vector3(-0.081f, 1.3f, 2.45f);
            Assert.IsFalse(_manager.TryFindGrabCandidate(tooFar, out _));

            // 두 화살 사이(x=0.06) -> B까지 4cm, A까지 6cm -> 더 가까운 B 선택, 전체 목록은 B->A 순
            Vector3 closerToB = new Vector3(0.06f, 1.3f, 2.45f);
            Assert.IsTrue(_manager.TryFindGrabCandidate(closerToB, out FieldArrowGrabCandidate chosenB));
            Assert.AreEqual(idB, chosenB.ArrowId);

            List<FieldArrowGrabCandidate> allCandidates = new List<FieldArrowGrabCandidate>();
            int count = _manager.GetGrabCandidates(closerToB, allCandidates);
            Assert.AreEqual(2, count);
            Assert.AreEqual(idB, allCandidates[0].ArrowId);
            Assert.AreEqual(idA, allCandidates[1].ArrowId);

            yield return null;
        }

        [UnityTest]
        public IEnumerator EmbeddedArrowPullOut_FollowsPullAxisOnly_RespectsDepthClamp_AndSupportsFastStraightPull()
        {
            GameObject target = CreateSurface("Target_PullOut", new Vector3(0f, 1.3f, 3.0f), new Vector3(2f, 2f, 0.25f), _targetMaterial);
            Physics.SyncTransforms();

            // 1) 깊은 박힘(~19cm) -> 필요 뽑기 거리는 10cm로 상한 제한 (§4.6)
            ArrowFlightController deepArrow = CreateArrow("DeepArrow", withRigidbody: false, tipLocalOffsetZ: 0.9f);
            int deepId = _manager.RegisterLaunchedArrow(
                deepArrow,
                new ArrowLaunchParams(new Vector3(0f, 1.3f, 2.5f), Vector3.forward, 48.0f));
            StepControllerUntilNotFlying(deepArrow);

            Assert.IsTrue(_manager.TryGetArrowSnapshot(deepId, out FieldArrowSnapshot embeddedSnap));
            Assert.AreEqual(FieldArrowState.Embedded, embeddedSnap.State);
            Assert.Greater(embeddedSnap.EmbedDepthMeters, 0.15f);

            Vector3 originalRootPos = deepArrow.VisualRoot.position;
            Quaternion originalRootRot = deepArrow.VisualRoot.rotation;
            Vector3 grabHandStart = originalRootPos + (deepArrow.VisualRoot.forward * 0.4f);

            Assert.IsTrue(_manager.TryBeginGrab(deepId, grabHandStart, out FieldArrowGrabResult grabResult));
            Assert.AreEqual(FieldArrowGrabOutcome.StartedPullOut, grabResult.Outcome);
            Assert.AreEqual(FieldArrowState.EmbeddedGrabbed, grabResult.CurrentState);
            Assert.That(grabResult.RequiredPullDistanceMeters, Is.EqualTo(0.10f).Within(0.0005f));
            Assert.That(grabResult.AlignDurationSeconds, Is.EqualTo(0.10f).Within(0.0005f));

            // 뽑는 방향(-forward)으로 5cm + 옆(+X)으로 15cm 이동 -> 화살은 오직 뽑는 축으로만 5cm 이동
            Vector3 pullDir = -deepArrow.VisualRoot.forward.normalized;
            Vector3 handMid = grabHandStart + (pullDir * 0.05f) + (Vector3.right * 0.15f);
            Assert.IsTrue(_manager.UpdateEmbeddedPull(deepId, handMid, out FieldArrowPullUpdateResult midResult));
            Assert.AreEqual(FieldArrowPullStatus.InProgress, midResult.Status);
            Assert.That(midResult.CurrentPullDistanceMeters, Is.EqualTo(0.05f).Within(0.001f));
            Assert.That(midResult.NormalizedProgress, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(midResult.OffAxisDeviationMeters, Is.EqualTo(0.15f).Within(0.001f));

            Vector3 expectedMidRoot = originalRootPos + (pullDir * 0.05f);
            Assert.That(Vector3.Distance(deepArrow.VisualRoot.position, expectedMidRoot), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(deepArrow.VisualRoot.rotation, originalRootRot), Is.LessThan(0.01f));

            // 필요 거리(10cm)를 훨씬 넘는 45cm를 일직선으로 단번에 당겨도 H23 오취소 없이 정상 회수 완료
            int recoveredId = 0;
            Transform recoveredRoot = null;
            ArrowFlightController recoveredController = null;
            _manager.OnArrowRecovered += (id, root, ctrl) =>
            {
                recoveredId = id;
                recoveredRoot = root;
                recoveredController = ctrl;
            };

            Vector3 handFastComplete = grabHandStart + (pullDir * 0.45f);
            Assert.IsTrue(_manager.UpdateEmbeddedPull(deepId, handFastComplete, out FieldArrowPullUpdateResult completeResult));
            Assert.AreEqual(FieldArrowPullStatus.Completed, completeResult.Status);
            Assert.AreEqual(deepId, recoveredId);
            Assert.AreEqual(deepArrow.VisualRoot, recoveredRoot);
            Assert.AreEqual(deepArrow, recoveredController);
            Assert.That(completeResult.AlignDurationSeconds, Is.EqualTo(0.10f).Within(0.0005f));

            Assert.IsTrue(_manager.TryGetArrowSnapshot(deepId, out FieldArrowSnapshot heldSnap));
            Assert.AreEqual(FieldArrowState.Held, heldSnap.State);

            // 2) 매우 얕은 박힘(1.0cm) -> 최소 뽑기 거리 2cm 하한 적용 (§4.6)
            ArrowFlightController shallowArrow = CreateArrow("ShallowArrow", withRigidbody: false, tipLocalOffsetZ: 0.9f);
            shallowArrow.ApplyExternalRootPose(new Vector3(0.5f, 1.3f, 2.0f), Quaternion.identity);
            int shallowId = _manager.RegisterPreEmbeddedArrow(shallowArrow, 0.01f);

            Assert.IsTrue(_manager.TryBeginGrab(shallowId, new Vector3(0.5f, 1.3f, 2.4f), out FieldArrowGrabResult shallowGrab));
            Assert.That(shallowGrab.RequiredPullDistanceMeters, Is.EqualTo(0.02f).Within(0.0005f));

            Assert.IsNotNull(target);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EmbeddedArrowPullCancel_ReleaseAndH23Conditions_RestoreOriginalPoseAndFreshPressRule()
        {
            ArrowFlightController arrow = CreateArrow("CancelArrow", withRigidbody: false, tipLocalOffsetZ: 0.9f);
            Vector3 initialPos = new Vector3(0f, 1.3f, 3.0f);
            Quaternion initialRot = Quaternion.Euler(5f, 12f, 0f);
            arrow.ApplyExternalRootPose(initialPos, initialRot);
            int arrowId = _manager.RegisterPreEmbeddedArrow(arrow, 0.15f);

            Vector3 pullDir = -arrow.VisualRoot.forward.normalized;
            Vector3 lateralDir = arrow.VisualRoot.right.normalized;
            Vector3 handStart = initialPos + (arrow.VisualRoot.forward * 0.35f);

            // 1) 다 뽑기 전 손 놓기 (H13) -> 원위치 복귀, RequiresFreshPress = false
            Assert.IsTrue(_manager.TryBeginGrab(arrowId, handStart, out _));
            Assert.IsTrue(_manager.UpdateEmbeddedPull(arrowId, handStart + (pullDir * 0.06f), out _));
            Assert.Greater(Vector3.Distance(arrow.VisualRoot.position, initialPos), 0.05f);

            Assert.IsTrue(_manager.CancelEmbeddedPull(arrowId, FieldArrowPullCancelReason.ReleasedBeforeComplete, out FieldArrowPullCancelResult releaseCancel));
            Assert.IsTrue(releaseCancel.WasCancelled);
            Assert.IsFalse(releaseCancel.RequiresFreshPress);
            Assert.That(Vector3.Distance(arrow.VisualRoot.position, initialPos), Is.LessThan(0.0005f));
            Assert.That(Quaternion.Angle(arrow.VisualRoot.rotation, initialRot), Is.LessThan(0.01f));

            // 2) 측면 30.0cm는 유지, 30.1cm 초과 이탈 (H23) -> 원위치 복귀 + 새 누름 대기
            Assert.IsTrue(_manager.TryBeginGrab(arrowId, handStart, out _));
            Assert.IsTrue(_manager.UpdateEmbeddedPull(arrowId, handStart + (pullDir * 0.04f) + (lateralDir * 0.300f), out FieldArrowPullUpdateResult atBoundary));
            Assert.AreEqual(FieldArrowPullStatus.InProgress, atBoundary.Status);

            FieldArrowPullCancelResult cancelEvent = default;
            _manager.OnEmbeddedPullCancelled += info => cancelEvent = info;

            Assert.IsTrue(_manager.UpdateEmbeddedPull(arrowId, handStart + (pullDir * 0.04f) + (lateralDir * 0.301f), out FieldArrowPullUpdateResult overBoundary));
            Assert.AreEqual(FieldArrowPullStatus.CancelledRequiresFreshPress, overBoundary.Status);
            Assert.IsTrue(cancelEvent.WasCancelled);
            Assert.AreEqual(FieldArrowPullCancelReason.LateralDeviationExceeded, cancelEvent.Reason);
            Assert.IsTrue(cancelEvent.RequiresFreshPress);
            Assert.That(Vector3.Distance(arrow.VisualRoot.position, initialPos), Is.LessThan(0.0005f));

            // 3) 반대쪽(표적 쪽으로 밀어넣기) 30.1cm 초과 이탈 (H23) -> 원위치 복귀 + 새 누름 대기
            Assert.IsTrue(_manager.TryBeginGrab(arrowId, handStart, out _));
            Assert.IsTrue(_manager.UpdateEmbeddedPull(arrowId, handStart - (pullDir * 0.305f), out FieldArrowPullUpdateResult pushedInCancel));
            Assert.AreEqual(FieldArrowPullStatus.CancelledRequiresFreshPress, pushedInCancel.Status);
            Assert.That(Vector3.Distance(arrow.VisualRoot.position, initialPos), Is.LessThan(0.0005f));

            // 4) 텔레포트 시작 및 안전 잠금 시작 일괄 취소 (H23) -> 원위치 복귀 + 새 누름 대기
            Assert.IsTrue(_manager.TryBeginGrab(arrowId, handStart, out _));
            Assert.IsTrue(_manager.UpdateEmbeddedPull(arrowId, handStart + (pullDir * 0.05f), out _));

            List<FieldArrowPullCancelResult> batchResults = new List<FieldArrowPullCancelResult>();
            int cancelled = _manager.CancelAllEmbeddedPulls(FieldArrowPullCancelReason.TeleportStarted, batchResults);
            Assert.AreEqual(1, cancelled);
            Assert.IsTrue(batchResults[0].RequiresFreshPress);
            Assert.That(Vector3.Distance(arrow.VisualRoot.position, initialPos), Is.LessThan(0.0005f));

            Assert.IsTrue(_manager.TryBeginGrab(arrowId, handStart, out _));
            Assert.IsTrue(_manager.CancelEmbeddedPull(arrowId, FieldArrowPullCancelReason.SafetyLockStarted, out FieldArrowPullCancelResult lockCancel));
            Assert.IsTrue(lockCancel.RequiresFreshPress);

            yield return null;
        }

        [UnityTest]
        public IEnumerator DroppedArrow_RecoversImmediately_AndDuplicateOrInvalidGrabsAreRejected()
        {
            GameObject target = CreateSurface("Target_WeakDrop", new Vector3(0f, 1.3f, 2.0f), new Vector3(2f, 2f, 0.25f), _targetMaterial);
            Physics.SyncTransforms();

            ArrowFlightController dropArrow = CreateArrow("DropArrow", withRigidbody: true, tipLocalOffsetZ: 0.9f);
            float weakSpeed = ArrowBallisticsIntegrator.ComputeSpeedFromEnergy(0.5f, ArrowBallisticsConstants.DefaultArrowMassKg);
            int dropId = _manager.RegisterLaunchedArrow(
                dropArrow,
                new ArrowLaunchParams(new Vector3(0f, 1.3f, 1.80f), Vector3.forward, weakSpeed));
            StepControllerUntilNotFlying(dropArrow);

            Assert.AreEqual(ArrowFlightState.Dropped, dropArrow.State);
            Assert.IsFalse(dropArrow.DropRigidbody.isKinematic);
            Assert.IsTrue(_manager.TryGetArrowSnapshot(dropId, out FieldArrowSnapshot droppedSnap));
            Assert.AreEqual(FieldArrowState.Dropped, droppedSnap.State);

            // 첫 번째 쥐기 -> 즉시 회수 + 낙하 물리 비활성화
            Assert.IsTrue(_manager.TryBeginGrab(dropId, dropArrow.VisualRoot.position, out FieldArrowGrabResult grab1));
            Assert.AreEqual(FieldArrowGrabOutcome.RecoveredImmediately, grab1.Outcome);
            Assert.AreEqual(FieldArrowState.Held, grab1.CurrentState);
            Assert.IsTrue(dropArrow.DropRigidbody.isKinematic);
            Assert.IsFalse(dropArrow.DropRigidbody.useGravity);

            // 이미 회수된 화살에 대한 중복 쥐기 차단
            Assert.IsFalse(_manager.TryBeginGrab(dropId, dropArrow.VisualRoot.position, out FieldArrowGrabResult grab2));
            Assert.AreEqual(FieldArrowGrabOutcome.Rejected, grab2.Outcome);

            // 박힌 화살을 이미 뽑는 중일 때 반대 손의 중복 쥐기 차단
            ArrowFlightController embeddedArrow = CreateArrow("EmbeddedDuplicateCheck", withRigidbody: false, tipLocalOffsetZ: 0.9f);
            embeddedArrow.ApplyExternalRootPose(new Vector3(1.0f, 1.3f, 2.0f), Quaternion.identity);
            int embeddedId = _manager.RegisterPreEmbeddedArrow(embeddedArrow, 0.10f);

            Assert.IsTrue(_manager.TryBeginGrab(embeddedId, new Vector3(1.0f, 1.3f, 2.4f), out _));
            Assert.IsFalse(_manager.TryBeginGrab(embeddedId, new Vector3(1.0f, 1.3f, 2.4f), out FieldArrowGrabResult dupEmbedded));
            Assert.AreEqual(FieldArrowGrabOutcome.Rejected, dupEmbedded.Outcome);
            Assert.AreEqual(FieldArrowState.EmbeddedGrabbed, dupEmbedded.CurrentState);

            // 뽑는 중인 화살은 빈손 후보 조회에서도 제외됨
            Assert.IsFalse(_manager.TryFindGrabCandidate(new Vector3(1.0f, 1.3f, 2.4f), out _));

            Assert.IsNotNull(target);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RecoveredArrow_ClearsAllFlightHistory_AndReusesVisualRootAndControllerCleanly()
        {
            // 얇은 나무판 관통 -> 뒤쪽 표적에 박힘 (충돌 2회, 관통 기록 true)
            CreateSurface("ThinBoard_Reuse", new Vector3(0f, 1.3f, 2.0f), new Vector3(2f, 2f, 0.01f), _thinBoardMaterial, overrideThickness: true, thicknessMeters: 0.01f);
            CreateSurface("Target_Reuse", new Vector3(0f, 1.3f, 3.5f), new Vector3(2f, 2f, 0.25f), _targetMaterial);
            Physics.SyncTransforms();

            ArrowFlightController reusableArrow = CreateArrow("ReusableArrow", withRigidbody: true, tipLocalOffsetZ: 0.9f);
            Transform originalVisualRoot = reusableArrow.VisualRoot;

            int arrowId = _manager.RegisterLaunchedArrow(
                reusableArrow,
                new ArrowLaunchParams(new Vector3(0f, 1.3f, 1.5f), Vector3.forward, 48.0f));
            StepControllerUntilNotFlying(reusableArrow);

            Assert.AreEqual(ArrowFlightState.Embedded, reusableArrow.State);
            Assert.IsTrue(reusableArrow.HasPenetrated);
            Assert.AreEqual(2, reusableArrow.ImpactCount);
            Assert.IsTrue(reusableArrow.HasFirstImpact);

            // 뽑아서 회수
            Vector3 handStart = reusableArrow.VisualRoot.position + (reusableArrow.VisualRoot.forward * 0.4f);
            Vector3 pullDir = -reusableArrow.VisualRoot.forward.normalized;
            Assert.IsTrue(_manager.TryBeginGrab(arrowId, handStart, out FieldArrowGrabResult grab));
            Assert.IsTrue(_manager.UpdateEmbeddedPull(arrowId, handStart + (pullDir * (grab.RequiredPullDistanceMeters + 0.02f)), out FieldArrowPullUpdateResult pullDone));
            Assert.AreEqual(FieldArrowPullStatus.Completed, pullDone.Status);

            // §4.6 다시 쓰기: 속도, 충돌 기록, 관통 기록, 놓인 순서 완전 초기화 검증
            Assert.AreEqual(ArrowFlightState.Idle, reusableArrow.State);
            Assert.AreEqual(0, reusableArrow.ImpactCount);
            Assert.AreEqual(0, reusableArrow.RicochetCount);
            Assert.IsFalse(reusableArrow.HasPenetrated);
            Assert.IsFalse(reusableArrow.HasRicocheted);
            Assert.IsFalse(reusableArrow.HasFirstImpact);
            Assert.IsFalse(reusableArrow.HasLastImpact);
            Assert.AreEqual(0f, reusableArrow.SimulatedFlightTime);
            Assert.AreEqual(Vector3.zero, reusableArrow.CurrentVelocity);

            Assert.IsTrue(_manager.TryGetArrowSnapshot(arrowId, out FieldArrowSnapshot resetSnap));
            Assert.AreEqual(FieldArrowState.Held, resetSnap.State);
            Assert.AreEqual(0f, resetSnap.PlacedTimeSeconds);
            Assert.AreEqual(0L, resetSnap.ReleaseSequence);
            Assert.AreEqual(originalVisualRoot, resetSnap.VisualRoot);

            // 동일 시각 루트와 컨트롤러를 시위에 걸고 재발사
            _manager.Tick(5.0f);
            Assert.IsTrue(_manager.TransitionToNocked(arrowId));
            Assert.IsTrue(_manager.LaunchTrackedArrow(
                arrowId,
                new ArrowLaunchParams(new Vector3(0f, 1.3f, 2.5f), Vector3.forward, 48.0f)));
            StepControllerUntilNotFlying(reusableArrow);

            Assert.AreEqual(ArrowFlightState.Embedded, reusableArrow.State);
            Assert.AreEqual(1, reusableArrow.ImpactCount, "재발사 시 이전 관통·충돌 기록이 남아 있지 않아야 합니다.");
            Assert.IsFalse(reusableArrow.HasPenetrated);
            Assert.IsTrue(_manager.TryGetArrowSnapshot(arrowId, out FieldArrowSnapshot reEmbeddedSnap));
            Assert.AreEqual(FieldArrowState.Embedded, reEmbeddedSnap.State);
            Assert.That(reEmbeddedSnap.PlacedTimeSeconds, Is.EqualTo(5.0f).Within(0.001f));

            // 다시 회수 후 손에서 낙하 전환(DropTrackedArrow)과 화살통 반환(ReturnToQuiver)도 검증
            handStart = reusableArrow.VisualRoot.position + (reusableArrow.VisualRoot.forward * 0.4f);
            pullDir = -reusableArrow.VisualRoot.forward.normalized;
            Assert.IsTrue(_manager.TryBeginGrab(arrowId, handStart, out FieldArrowGrabResult grabAgain));
            Assert.IsTrue(_manager.UpdateEmbeddedPull(arrowId, handStart + (pullDir * (grabAgain.RequiredPullDistanceMeters + 0.02f)), out _));

            _manager.Tick(2.0f);
            Assert.IsTrue(_manager.DropTrackedArrow(arrowId, new Vector3(0f, 0f, 1.5f), enableDropPhysics: true));
            Assert.IsFalse(reusableArrow.DropRigidbody.isKinematic);
            Assert.IsTrue(_manager.TryGetArrowSnapshot(arrowId, out FieldArrowSnapshot redroppedSnap));
            Assert.AreEqual(FieldArrowState.Dropped, redroppedSnap.State);
            Assert.That(redroppedSnap.PlacedTimeSeconds, Is.EqualTo(7.0f).Within(0.001f));

            // 떨어진 화살 즉시 회수 후 화살통에 되돌려 넣기 (H9)
            Assert.IsTrue(_manager.TryBeginGrab(arrowId, reusableArrow.VisualRoot.position, out _));
            FieldArrowRemovalInfo quiverRemoval = default;
            _manager.OnArrowRemoved += info => quiverRemoval = info;
            Assert.IsTrue(_manager.ReturnToQuiver(arrowId));
            Assert.AreEqual(FieldArrowRemovalReason.ReturnedToQuiver, quiverRemoval.Reason);
            Assert.IsFalse(_manager.TryGetArrowSnapshot(arrowId, out _));
            Assert.IsTrue(reusableArrow != null, "화살통 반환 시 오브젝트를 파괴하지 않고 풀 재사용 가능해야 합니다.");

            yield return null;
        }

        [UnityTest]
        public IEnumerator OutOfBounds_FlyingAndDroppedArrows_AreRemovedWithoutEvictingExistingFieldArrows()
        {
            // 60발을 사격장 안에 미리 채워둠
            List<int> initialIds = new List<int>(60);
            for (int i = 0; i < 60; i++)
            {
                _manager.Tick(0.05f);
                ArrowFlightController arrow = CreateArrow($"FieldArrow_{i}", withRigidbody: false, tipLocalOffsetZ: 0.9f);
                arrow.ApplyExternalRootPose(new Vector3(-5f + (i * 0.1f), 1.3f, 5f), Quaternion.identity);
                initialIds.Add(_manager.RegisterPreEmbeddedArrow(arrow, 0.10f));
            }

            Assert.AreEqual(60, _manager.CountedFieldArrowCount);

            List<FieldArrowRemovalInfo> removals = new List<FieldArrowRemovalInfo>();
            _manager.OnArrowRemoved += info => removals.Add(info);

            // 1) 비행 중 구역 이탈 -> 60발 미포함, 기존 60발 무사
            ArrowFlightController flyingOob = CreateArrow("FlyingOob", withRigidbody: false, tipLocalOffsetZ: 0.9f);
            int flyingOobId = _manager.RegisterLaunchedArrow(
                flyingOob,
                new ArrowLaunchParams(new Vector3(15.5f, 2.0f, 10f), Vector3.right, 48.0f));
            StepControllerUntilNotFlying(flyingOob);

            Assert.AreEqual(ArrowFlightState.EndedOutOfBounds, flyingOob.State);
            // 같은 풀 객체를 다시 놓으면 이전 종료 상태가 사라지고, 오늬가 안에 있어도 촉은 밖이다.
            flyingOob.ApplyExternalRootPose(new Vector3(0f, 1f, 61.5f), Quaternion.identity);
            int reusedId = _manager.RegisterDroppedArrow(flyingOob);
            Assert.AreEqual(ArrowFlightState.Idle, flyingOob.State);
            Assert.IsFalse(_manager.TryGetArrowSnapshot(reusedId, out _));
            Assert.IsFalse(_manager.TryGetArrowSnapshot(flyingOobId, out _));
            Assert.AreEqual(60, _manager.CountedFieldArrowCount);
            Assert.AreEqual(0, _manager.FadingArrowCount);
            Assert.AreEqual(FieldArrowRemovalReason.OutOfBounds, removals[removals.Count - 1].Reason);

            // 2) 구역 밖에서 손으로 떨어뜨림 -> 기존 60발을 퇴출하지 않고 즉시 OutOfBounds 제거
            ArrowFlightController droppedOutside = CreateArrow("DroppedOutside", withRigidbody: false, tipLocalOffsetZ: 0.9f);
            droppedOutside.ApplyExternalRootPose(new Vector3(25f, 1.0f, 10f), Quaternion.identity);
            int droppedOutsideId = _manager.RegisterDroppedArrow(droppedOutside);

            Assert.IsFalse(_manager.TryGetArrowSnapshot(droppedOutsideId, out _));
            Assert.AreEqual(60, _manager.CountedFieldArrowCount);
            Assert.AreEqual(0, _manager.FadingArrowCount);
            Assert.AreEqual(FieldArrowRemovalReason.OutOfBounds, removals[removals.Count - 1].Reason);

            // 3) 구역 안에서 떨어진 화살이 구역 밖으로 이동하면 Tick에서 OutOfBounds 제거
            // 먼저 1발을 회수해 59발로 만들고 구역 안 낙하 1발 등록(총 60발)
            Assert.IsTrue(_manager.TryBeginGrab(initialIds[59], new Vector3(-5f + (59 * 0.1f), 1.3f, 5.4f), out _));
            Assert.IsTrue(_manager.UpdateEmbeddedPull(initialIds[59], new Vector3(-5f + (59 * 0.1f), 1.3f, 5.4f - 0.15f), out _));
            Assert.IsTrue(_manager.ReturnToQuiver(initialIds[59]));
            Assert.AreEqual(59, _manager.CountedFieldArrowCount);

            ArrowFlightController rollingDrop = CreateArrow("RollingDrop", withRigidbody: false, tipLocalOffsetZ: 0.9f);
            rollingDrop.ApplyExternalRootPose(new Vector3(15f, 1.0f, 10f), Quaternion.identity);
            int rollingId = _manager.RegisterDroppedArrow(rollingDrop);
            Assert.AreEqual(60, _manager.CountedFieldArrowCount);

            rollingDrop.ApplyExternalRootPose(new Vector3(19f, 1.0f, 10f), Quaternion.identity);
            _manager.Tick(0.02f);

            Assert.IsFalse(_manager.TryGetArrowSnapshot(rollingId, out _));
            Assert.AreEqual(59, _manager.CountedFieldArrowCount);
            Assert.AreEqual(FieldArrowRemovalReason.OutOfBounds, removals[removals.Count - 1].Reason);

            yield return null;
        }

        private ArrowFlightController CreateArrow(string name, bool withRigidbody, float tipLocalOffsetZ)
        {
            GameObject go = new GameObject(name);
            if (withRigidbody)
            {
                Rigidbody rb = go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
            }

            ArrowFlightController controller = go.AddComponent<ArrowFlightController>();
            controller.BindReferences(_caster, go.GetComponent<Rigidbody>(), go.GetComponentsInChildren<Collider>(true));
            controller.Configure(
                _flightConfig,
                visualRoot: go.transform,
                tipLocalOffset: new Vector3(0f, 0f, tipLocalOffsetZ),
                useManualStepping: true,
                enableDynamicRigidbodyOnDrop: withRigidbody,
                autoDestroyOnOutOfBoundsOrTimeout: false);
            _spawnedObjects.Add(go);
            return controller;
        }

        private GameObject CreateSurface(
            string name,
            Vector3 position,
            Vector3 size,
            ArrowSurfaceMaterialData material,
            bool overrideThickness = false,
            float thicknessMeters = 0.25f)
        {
            GameObject go = new GameObject(name);
            go.transform.position = position;
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.size = size;
            ArrowSurfaceCollider surface = go.AddComponent<ArrowSurfaceCollider>();
            surface.Initialize(_caster.Registry, material, overrideThickness, thicknessMeters, col);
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
    }
}

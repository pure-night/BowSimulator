using System.Collections;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Projectiles
{
    [TestFixture]
    public sealed class RangeArrowsIntegrationPlayModeTests
    {
        private RangeArrowsTestRig _rig;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _rig = new RangeArrowsTestRig();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _rig?.Dispose();
            _rig = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator A1_FullLoop_QuiverGrab_Nock_Draw_SameFrameFire_Score_PullRecover_AndReuse()
        {
            // 5m 표적 정면 사선: (-4, 1.3, 0)에서 5m 표적 (-4, 1.3, 5)를 정면 조준
            Vector3 bowPos = new Vector3(-4.0f, 1.30f, 0.20f);
            Quaternion bowRot = Quaternion.identity;
            Vector3 restingNock = bowPos + bowRot * _rig.WeaponProfile.GetLocalRestingNockPosition();

            // 1) 빈손 초기화
            HandFrameInput left = HandFrameInput.CreateConnected(bowPos, bowRot, 0f);
            HandFrameInput right = HandFrameInput.CreateConnected(restingNock + new Vector3(0.25f, 0f, 0f), bowRot, 0f);
            _rig.StepFrame(left, right);

            // 2) 왼손 활 쥐기 + 오른손 화살통에서 화살 꺼내기
            left.GripValue = 0.85f;
            right.GripValue = 0.85f;
            _rig.StepFrame(
                left,
                right,
                extraLeftCandidates: new[] { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) },
                extraRightCandidates: new[] { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 2, right.Position, true) });

            int heldArrowId = _rig.Arrows.GetHeldArrowId(HandSide.Right);
            Assert.Greater(heldArrowId, 0, "화살통에서 꺼낸 화살 ID가 등록되어야 합니다.");
            Assert.AreEqual(0, _rig.Arrows.FieldManager.CountedFieldArrowCount);

            // 3) 시위에 걸기 (H11)
            right.Position = restingNock;
            right.HasExplicitArrowPose = true;
            right.ArrowNockPosition = restingNock;
            right.ArrowForward = Vector3.forward;
            WeaponFrameOutput nockOut = _rig.StepFrame(left, right);

            Assert.IsTrue(nockOut.Events.HasArrowNocked);
            Assert.AreEqual(heldArrowId, _rig.Arrows.NockedArrowId);
            Assert.AreEqual(0, _rig.Arrows.GetHeldArrowId(HandSide.Right));

            // 4) 100% 당기기 (약간 위로 겨냥해 5m 중력 낙차 5cm 보정)
            Vector3 fullDrawPos = restingNock + new Vector3(0f, -0.008f, -0.55f);
            right.Position = fullDrawPos;
            right.HasExplicitArrowPose = false;
            WeaponFrameOutput drawOut = default;
            for (int i = 0; i < 20; i++)
            {
                drawOut = _rig.StepFrame(left, right);
            }

            Assert.Greater(drawOut.Weapon.DrawRatio, 0.95f);

            // 5) 시위 놓기 -> 같은 프레임 즉시 실제 발사 및 득점 티켓 발급 (§1.4 #5, §3.7)
            right.GripValue = 0f;
            WeaponFrameOutput fireOut = _rig.StepFrame(left, right);

            Assert.IsTrue(fireOut.Shot.HasShot);
            Assert.AreEqual(0, _rig.Arrows.NockedArrowId);
            Assert.AreEqual(1, _rig.Score.Shots);
            Assert.AreEqual(1, _rig.Arrows.FieldManager.FlyingArrowCount);
            Assert.IsTrue(_rig.Arrows.TryGetArrowInstance(heldArrowId, out Transform arrowRoot, out ArrowFlightController arrowCtrl, out _));
            Assert.IsTrue(arrowCtrl.IsFlying);

            // 6) 실제 비행 -> 5m 표적 앞면 박힘 + 점수판 기록
            _rig.StepArrowsUntilIdle();

            Assert.AreEqual(ArrowFlightState.Embedded, arrowCtrl.State);
            Assert.AreEqual(1, _rig.Arrows.FieldManager.CountedFieldArrowCount);
            Assert.AreEqual(1, _rig.Score.Entries);
            ShotRecord firstRecord = _rig.Score.Recent(0);
            Assert.AreEqual(5, firstRecord.Face.Range);
            Assert.AreEqual(ImpactKind.Stuck, firstRecord.Kind);
            Assert.Greater(firstRecord.Points, 0);
            Assert.IsFalse(firstRecord.HasAssist);

            // C2: 촉 출발점 ~ 착탄점 실제 거리 오차 1cm 이하
            float expectedDist = Vector3.Distance(fireOut.Shot.TipPosition, arrowCtrl.FirstImpact.HitPoint);
            Assert.That(firstRecord.Distance, Is.EqualTo(expectedDist).Within(0.01f));

            // 7) 5m 표적까지 걸어가 박힌 화살대 근처 4cm에서 빈손으로 잡아 뽑기 -> 회수
            Vector3 shaftMid = arrowRoot.position + (arrowRoot.forward * 0.45f);
            Vector3 grabHandPos = shaftMid + new Vector3(0.04f, 0f, 0f);
            right.Position = grabHandPos;
            right.GripValue = 0f;
            _rig.StepFrame(left, right);

            right.GripValue = 0.85f;
            WeaponFrameOutput grabEmbeddedOut = _rig.StepFrame(left, right);
            Assert.AreEqual(HandState.HoldingEmbeddedArrow, grabEmbeddedOut.RightHand.State);
            Assert.AreEqual(heldArrowId, _rig.Arrows.GetPullingArrowId(HandSide.Right));
            Assert.AreEqual(0, _rig.Arrows.FieldManager.CountedFieldArrowCount, "뽑는 중에는 60발 셈에서 제외되어 보호됩니다.");

            // 뽑는 방향(-forward)으로 12cm 당겨 회수 완료 (H12)
            Vector3 pullDir = -arrowRoot.forward.normalized;
            right.Position = grabHandPos + (pullDir * 0.12f);
            WeaponFrameOutput pullCompleteOut = _rig.StepFrame(left, right);

            Assert.AreEqual(HandState.HoldingArrow, pullCompleteOut.RightHand.State);
            Assert.AreEqual(0, _rig.Arrows.GetPullingArrowId(HandSide.Right));
            Assert.AreEqual(heldArrowId, _rig.Arrows.GetHeldArrowId(HandSide.Right));
            Assert.AreEqual(ArrowFlightState.Idle, arrowCtrl.State);
            Assert.AreEqual(0, arrowCtrl.ImpactCount, "회수한 화살은 이전 충돌 기록이 모두 지워져야 합니다.");

            // 8) 회수한 동일 화살을 다시 걸고 2번째 발사 -> 재사용 득점 확인
            right.Position = restingNock;
            right.HasExplicitArrowPose = true;
            right.ArrowNockPosition = restingNock;
            right.ArrowForward = Vector3.forward;
            WeaponFrameOutput renockOut = _rig.StepFrame(left, right);
            Assert.IsTrue(renockOut.Events.HasArrowNocked);
            Assert.AreEqual(heldArrowId, _rig.Arrows.NockedArrowId);

            right.Position = fullDrawPos;
            right.HasExplicitArrowPose = false;
            for (int i = 0; i < 20; i++)
            {
                _rig.StepFrame(left, right);
            }

            right.GripValue = 0f;
            WeaponFrameOutput refireOut = _rig.StepFrame(left, right);
            Assert.IsTrue(refireOut.Shot.HasShot);
            _rig.StepArrowsUntilIdle();

            Assert.AreEqual(2, _rig.Score.Shots);
            Assert.AreEqual(2, _rig.Score.Entries);
            Assert.IsTrue(_rig.Arrows.TryGetArrowInstance(heldArrowId, out Transform reusedRoot, out ArrowFlightController reusedCtrl, out _));
            Assert.AreEqual(arrowRoot, reusedRoot, "회수한 동일 시각 루트를 그대로 재사용해야 합니다.");
            Assert.AreEqual(arrowCtrl, reusedCtrl, "회수한 동일 ArrowFlightController를 그대로 재사용해야 합니다.");

            yield return null;
        }

        [UnityTest]
        public IEnumerator DualHandHold_TwoArrowsSimultaneously_StoreOneInQuiverAndDropOtherSameFrame()
        {
            Vector3 leftPos = new Vector3(-0.3f, 1.3f, 0f);
            Vector3 rightPos = new Vector3(0.3f, 1.3f, 0f);

            HandFrameInput left = HandFrameInput.CreateConnected(leftPos, Quaternion.identity, 0f);
            HandFrameInput right = HandFrameInput.CreateConnected(rightPos, Quaternion.identity, 0f);
            _rig.StepFrame(left, right);

            // 양손 동시에 화살통에서 1발씩 꺼냄 -> 손별 2발 동시 보유
            left.GripValue = 0.85f;
            right.GripValue = 0.85f;
            _rig.StepFrame(
                left,
                right,
                extraLeftCandidates: new[] { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 10, leftPos, true) },
                extraRightCandidates: new[] { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 11, rightPos, true) });

            int leftId = _rig.Arrows.GetHeldArrowId(HandSide.Left);
            int rightId = _rig.Arrows.GetHeldArrowId(HandSide.Right);
            Assert.Greater(leftId, 0);
            Assert.Greater(rightId, 0);
            Assert.AreNotEqual(leftId, rightId);
            Assert.AreEqual(2, _rig.Arrows.FieldManager.ProtectedArrowCount);
            Assert.AreEqual(0, _rig.Arrows.FieldManager.CountedFieldArrowCount);

            // 각 손 이동 시 두 화살이 각 가상 손 위치를 정확히 추종
            left.Position = new Vector3(-0.5f, 1.4f, 0.2f);
            right.Position = new Vector3(0.6f, 1.2f, 0.1f);
            _rig.StepFrame(left, right);

            Assert.IsTrue(_rig.Arrows.TryGetArrowInstance(leftId, out Transform leftRoot, out _, out _));
            Assert.IsTrue(_rig.Arrows.TryGetArrowInstance(rightId, out Transform rightRoot, out _, out _));
            Assert.That(Vector3.Distance(leftRoot.position, left.Position), Is.LessThan(0.002f));
            Assert.That(Vector3.Distance(rightRoot.position, right.Position), Is.LessThan(0.002f));

            // 같은 프레임에 왼손은 화살통 입구에서 반환(H9), 오른손은 허공에서 떨어뜨림(H10)
            left.GripValue = 0f;
            left.IsInWornQuiverEntrance = true;
            right.GripValue = 0f;
            right.IsInWornQuiverEntrance = false;
            right.Velocity = new Vector3(0f, 0f, 1.5f);
            _rig.StepFrame(left, right);

            Assert.AreEqual(0, _rig.Arrows.GetHeldArrowId(HandSide.Left));
            Assert.AreEqual(0, _rig.Arrows.GetHeldArrowId(HandSide.Right));
            Assert.IsFalse(_rig.Arrows.FieldManager.TryGetArrowSnapshot(leftId, out _), "화살통에 넣은 화살은 풀로 반환되어야 합니다.");
            Assert.IsTrue(_rig.Arrows.FieldManager.TryGetArrowSnapshot(rightId, out FieldArrowSnapshot droppedSnap));
            Assert.AreEqual(FieldArrowState.Dropped, droppedSnap.State);
            Assert.AreEqual(1, _rig.Arrows.FieldManager.CountedFieldArrowCount);

            yield return null;
        }

        [UnityTest]
        public IEnumerator PullCancel_ExternalCancelPullAndRelease_RestoreOriginalDepthAndFreshPressRule()
        {
            Vector3 embeddedRootPos = new Vector3(0f, 1.3f, 2.0f);
            int embeddedId = _rig.Arrows.SpawnEmbeddedArrowForTest(embeddedRootPos, Quaternion.identity, 0.15f);
            Assert.IsTrue(_rig.Arrows.TryGetArrowInstance(embeddedId, out Transform arrowRoot, out _, out _));

            Vector3 handPos = embeddedRootPos + new Vector3(0.03f, 0f, 0.45f);
            HandFrameInput left = HandFrameInput.CreateConnected(new Vector3(-1f, 1.3f, 0f), Quaternion.identity, 0f);
            HandFrameInput right = HandFrameInput.CreateConnected(handPos, Quaternion.identity, 0f);
            _rig.StepFrame(left, right);

            // 1) 뽑기 시작 후 중간까지 당긴 상태에서 외부 cancelPull: true (H23 안전잠금/텔레포트 취소)
            right.GripValue = 0.85f;
            _rig.StepFrame(left, right);
            Assert.AreEqual(embeddedId, _rig.Arrows.GetPullingArrowId(HandSide.Right));

            right.Position = handPos + new Vector3(0f, 0f, -0.06f);
            _rig.StepFrame(left, right);
            Assert.Greater(Vector3.Distance(arrowRoot.position, embeddedRootPos), 0.05f);

            WeaponFrameOutput cancelOut = _rig.StepFrame(left, right, cancelRightPull: true);
            Assert.AreEqual(HandState.WaitingForNewPress, cancelOut.RightHand.State, "H23 취소 시 새 누름 대기 상태여야 합니다.");
            Assert.AreEqual(0, _rig.Arrows.GetPullingArrowId(HandSide.Right));
            Assert.That(Vector3.Distance(arrowRoot.position, embeddedRootPos), Is.LessThan(0.001f));

            // 2) 버튼 떼어 새 누름 대기 해제 -> 다시 뽑기 시작 -> 다 뽑기 전 손 놓기 (H13)
            right.GripValue = 0f;
            right.Position = handPos;
            _rig.StepFrame(left, right);

            right.GripValue = 0.85f;
            _rig.StepFrame(left, right);
            right.Position = handPos + new Vector3(0f, 0f, -0.05f);
            _rig.StepFrame(left, right);

            right.GripValue = 0f;
            WeaponFrameOutput releaseOut = _rig.StepFrame(left, right);
            Assert.AreEqual(HandState.Empty, releaseOut.RightHand.State);
            Assert.AreEqual(0, _rig.Arrows.GetPullingArrowId(HandSide.Right));
            Assert.That(Vector3.Distance(arrowRoot.position, embeddedRootPos), Is.LessThan(0.001f));

            yield return null;
        }

        [UnityTest]
        public IEnumerator RangeSurface5Materials_ScoringFrontFaceOffsetSign_Pierce_Rebound_Drop_AndClear()
        {
            Assert.GreaterOrEqual(_rig.Arrows.BoundSurfaceCount, 9, "5개 표적과 4개 소품/지면 표면이 모두 바인딩되어야 합니다.");

            // 1) 5m 표적 앞면 오른쪽(+X 3cm), 위쪽(+Y 2cm)에 정면 박힘 -> Offset 부호 정상(+0.03, +0.02), Assist=true
            _rig.Preferences.Set(RangeOption.Reticle, 1);
            Vector3 target5Center = RangeLayout.Targets[0].FaceCenter; // (-4, 1.3, 5)
            Vector3 hitAim = target5Center + new Vector3(0.03f, 0.02f, 0f);
            _rig.Arrows.FireArrowForTest(new ArrowLaunchParams(hitAim - new Vector3(0f, 0f, 0.40f), Vector3.forward, 48.0f));
            _rig.StepArrowsUntilIdle();

            Assert.AreEqual(1, _rig.Score.Entries);
            ShotRecord frontHit = _rig.Score.Recent(0);
            Assert.AreEqual(5, frontHit.Face.Range);
            Assert.AreEqual(ImpactKind.Stuck, frontHit.Kind);
            Assert.IsTrue(frontHit.HasAssist, "발사 순간 보조가 켜졌으므로 HasAssist=true여야 합니다.");
            Assert.That(frontHit.Offset.x, Is.EqualTo(0.03f).Within(0.003f), "플레이어 기준 오른쪽 탄착은 +X여야 합니다.");
            Assert.That(frontHit.Offset.y, Is.EqualTo(0.02f).Within(0.003f), "위쪽 탄착은 +Y여야 합니다.");

            // 발사 뒤 보조를 꺼도 지난 기록의 HasAssist는 유지 (§5.3, C3)
            _rig.Preferences.Set(RangeOption.Reticle, 0);
            Assert.IsTrue(_rig.Score.Recent(0).HasAssist);

            // 2) 표적 뒷면(-Z 방향)으로 박힘 -> 점수판 미기록 (§5.2)
            _rig.Arrows.FireArrowForTest(new ArrowLaunchParams(target5Center + new Vector3(0f, 0f, 0.65f), Vector3.back, 48.0f));
            _rig.StepArrowsUntilIdle();
            Assert.AreEqual(1, _rig.Score.Entries, "표적 뒷면에 맞은 화살은 점수판에 기록되지 않아야 합니다.");

            // 3) 표적 앞면에 약한 에너지(0.5J) 충돌 -> 떨어짐 · 0점 (§5.3, N5)
            float weakSpeed = ArrowBallisticsIntegrator.ComputeSpeedFromEnergy(0.5f, ArrowBallisticsConstants.DefaultArrowMassKg);
            _rig.Arrows.FireArrowForTest(new ArrowLaunchParams(target5Center - new Vector3(0f, 0f, 0.12f), Vector3.forward, weakSpeed));
            _rig.StepArrowsUntilIdle();
            Assert.AreEqual(2, _rig.Score.Entries);
            Assert.AreEqual(ImpactKind.Dropped, _rig.Score.Recent(0).Kind);
            Assert.AreEqual(0, _rig.Score.Recent(0).Points);

            // 4) 1cm 얇은 나무판 관통 후 5m 표적 앞면 박힘 -> 정상 점수, 발사 위치 기준 실제 거리 (§5.3)
            _rig.AddExtraRangeSurfaceBox(
                "InlineThinBoard",
                target5Center - new Vector3(0f, 0f, 1.0f),
                new Vector3(0.6f, 0.6f, 0.01f),
                RangeSurfaceKind.ThinWood,
                0.01f);

            Vector3 pierceOrigin = target5Center - new Vector3(0f, 0f, 1.5f);
            _rig.Arrows.FireArrowForTest(new ArrowLaunchParams(pierceOrigin, Vector3.forward, 48.0f));
            _rig.StepArrowsUntilIdle();

            Assert.AreEqual(3, _rig.Score.Entries);
            ShotRecord pierceRecord = _rig.Score.Recent(0);
            Assert.AreEqual(ImpactKind.Stuck, pierceRecord.Kind);
            Assert.Greater(pierceRecord.Points, 0);
            Assert.That(pierceRecord.Distance, Is.EqualTo(1.5f).Within(0.03f));

            // 5) 수평 돌판에 튕긴 뒤 10m 표적 앞면에 박힘 -> 튕김 · 0점 (§5.3, N6)
            Vector3 target10Center = RangeLayout.Targets[1].FaceCenter; // (-2, 1.3, 10)
            _rig.AddExtraRangeSurfaceBox(
                "DeflectorStone",
                new Vector3(target10Center.x, 1.00f, target10Center.z - 0.50f),
                new Vector3(1.0f, 0.20f, 1.0f),
                RangeSurfaceKind.StoneMetal,
                0f);

            // 돌 윗면(y=1.10, z=9.50)을 향해 비스듬히 발사 -> 반사 후 10m 표적 앞면(y≈1.22, z=10.0)에 박힘
            Vector3 reboundOrigin = new Vector3(target10Center.x, 1.40f, target10Center.z - 1.10f);
            Vector3 reboundDir = new Vector3(0f, -0.30f, 0.60f).normalized;
            _rig.Arrows.FireArrowForTest(new ArrowLaunchParams(reboundOrigin, reboundDir, 48.0f));
            _rig.StepArrowsUntilIdle();

            Assert.AreEqual(4, _rig.Score.Entries);
            Assert.AreEqual(ImpactKind.Rebounded, _rig.Score.Recent(0).Kind);
            Assert.AreEqual(0, _rig.Score.Recent(0).Points);

            // 6) 비행 중 점수판 초기화(Clear) 후 도착한 화살은 기록되지 않음 (§5.3)
            Vector3 target20Center = RangeLayout.Targets[2].FaceCenter; // (0, 1.3, 20)
            _rig.Arrows.FireArrowForTest(new ArrowLaunchParams(target20Center - new Vector3(0f, 0f, 4.0f), Vector3.forward, 48.0f));
            _rig.Arrows.StepSimulation(0.01f); // 비행 중
            _rig.Score.Clear();
            _rig.StepArrowsUntilIdle();

            Assert.AreEqual(0, _rig.Score.Entries, "초기화 전 발사된 화살은 초기화 후 도착해도 기록되지 않아야 합니다.");

            yield return null;
        }

        [UnityTest]
        public IEnumerator AimAssist_Sec43Rules_MatchesRealFlightWithin1cm_AndDoesNotAlterFlight_B3_B4()
        {
            Vector3 bowPos = new Vector3(-4.0f, 1.30f, 0.20f);
            Quaternion bowRot = Quaternion.identity;
            Vector3 restingNock = bowPos + bowRot * _rig.WeaponProfile.GetLocalRestingNockPosition();

            HandFrameInput left = HandFrameInput.CreateConnected(bowPos, bowRot, 0f);
            HandFrameInput right = HandFrameInput.CreateConnected(restingNock + new Vector3(0.20f, 0f, 0f), bowRot, 0f);
            _rig.StepFrame(left, right);

            // 활·화살 쥐기 -> 걸기
            left.GripValue = 0.85f;
            right.GripValue = 0.85f;
            _rig.StepFrame(
                left,
                right,
                extraLeftCandidates: new[] { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) },
                extraRightCandidates: new[] { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 2, right.Position, true) });

            right.Position = restingNock;
            right.HasExplicitArrowPose = true;
            right.ArrowNockPosition = restingNock;
            right.ArrowForward = Vector3.forward;

            // 보조 3종 모두 꺼짐 -> 전부 숨김
            _rig.StepFrame(left, right);
            Assert.IsFalse(_rig.Arrows.IsReticleVisible);
            Assert.IsFalse(_rig.Arrows.IsTrajectoryVisible);
            Assert.IsFalse(_rig.Arrows.IsImpactMarkerVisible);

            // 보조 3종 모두 켬 + 걸림 상태(당김 5% 미만) -> 조준점만 표시, 궤적·착탄점은 숨김 (§4.3)
            _rig.Preferences.Set(RangeOption.Reticle, 1);
            _rig.Preferences.Set(RangeOption.Trajectory, 1);
            _rig.Preferences.Set(RangeOption.Impact, 1);
            _rig.StepFrame(left, right);

            Assert.IsTrue(_rig.Arrows.IsReticleVisible, "걸림 상태에서 조준점은 표시되어야 합니다.");
            Assert.IsFalse(_rig.Arrows.IsTrajectoryVisible, "당김 5% 미만에서는 궤적을 숨겨야 합니다.");
            Assert.IsFalse(_rig.Arrows.IsImpactMarkerVisible, "당김 5% 미만에서는 예상 착탄점을 숨겨야 합니다.");

            // 당김 100%(5% 이상) -> 3종 모두 표시
            right.Position = restingNock + new Vector3(0f, -0.008f, -0.55f);
            right.HasExplicitArrowPose = false;
            for (int i = 0; i < 20; i++)
            {
                _rig.StepFrame(left, right);
            }

            Assert.IsTrue(_rig.Arrows.IsReticleVisible);
            Assert.IsTrue(_rig.Arrows.IsTrajectoryVisible);
            Assert.GreaterOrEqual(_rig.Arrows.TrajectoryPointCount, 2);
            Assert.IsTrue(_rig.Arrows.IsImpactMarkerVisible);
            Vector3 predictedImpact = _rig.Arrows.ImpactMarkerPoint;

            // 메뉴 열림(안전 잠금) -> 세 가지 모두 숨김 (§4.3)
            _rig.StepFrame(left, right, isMenuOpen: true);
            Assert.IsFalse(_rig.Arrows.IsReticleVisible);
            Assert.IsFalse(_rig.Arrows.IsTrajectoryVisible);
            Assert.IsFalse(_rig.Arrows.IsImpactMarkerVisible);

            // 메뉴 닫고 0.25초 이상 재정렬 해제 후 발사 -> 예상 착탄점과 실제 착탄점 차이 1cm 이하 (B3)
            for (int i = 0; i < 35; i++)
            {
                _rig.StepFrame(left, right, isMenuOpen: false);
            }

            Assert.IsTrue(_rig.Arrows.IsImpactMarkerVisible);
            predictedImpact = _rig.Arrows.ImpactMarkerPoint;

            int assistArrowId = 0;
            void CaptureLaunched(int id, ArrowLaunchParams _) => assistArrowId = id;
            _rig.Arrows.OnArrowLaunched += CaptureLaunched;

            right.GripValue = 0f;
            WeaponFrameOutput shotWithAssist = _rig.StepFrame(left, right);
            _rig.Arrows.OnArrowLaunched -= CaptureLaunched;

            Assert.IsTrue(shotWithAssist.Shot.HasShot);
            Assert.Greater(assistArrowId, 0);
            _rig.StepArrowsUntilIdle();

            Assert.IsTrue(_rig.Arrows.TryGetArrowInstance(assistArrowId, out _, out ArrowFlightController assistCtrl, out _));
            Vector3 actualImpactWithAssist = assistCtrl.FirstImpact.HitPoint;
            Assert.That(Vector3.Distance(predictedImpact, actualImpactWithAssist), Is.LessThanOrEqualTo(0.01f), "B3: 예상 착탄점과 실제 착탄점 차이는 1cm 이하여야 합니다.");

            // B4: 동일 발사 파라미터를 조준 보조 끈 상태에서 발사 -> 착탄 차이 1mm 이하
            _rig.Preferences.Set(RangeOption.Reticle, 0);
            _rig.Preferences.Set(RangeOption.Trajectory, 0);
            _rig.Preferences.Set(RangeOption.Impact, 0);
            int noAssistId = _rig.Arrows.FireArrowForTest(in shotWithAssist.Shot, overrideHasAssist: false);
            _rig.StepArrowsUntilIdle();

            Assert.IsTrue(_rig.Arrows.TryGetArrowInstance(noAssistId, out _, out ArrowFlightController noAssistCtrl, out _));
            Assert.That(
                Vector3.Distance(actualImpactWithAssist, noAssistCtrl.FirstImpact.HitPoint),
                Is.LessThanOrEqualTo(0.001f),
                "B4: 조준 보조 유무가 실제 화살 비행을 바꾸지 않아야 합니다.");

            yield return null;
        }

        [UnityTest]
        public IEnumerator FieldLimit60_AndPoolReuse_ThroughRangeArrows()
        {
            // 손에 쥔 화살 1발 보호 유지
            HandFrameInput left = HandFrameInput.CreateConnected(new Vector3(-1f, 1.3f, 0f), Quaternion.identity, 0f);
            HandFrameInput right = HandFrameInput.CreateConnected(new Vector3(1f, 1.3f, 0f), Quaternion.identity, 0f);
            _rig.StepFrame(left, right);

            left.GripValue = 0.85f;
            _rig.StepFrame(
                left,
                right,
                extraLeftCandidates: new[] { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 99, left.Position, true) });
            int protectedHeldId = _rig.Arrows.GetHeldArrowId(HandSide.Left);
            Assert.Greater(protectedHeldId, 0);

            // 60발을 5m 표적에 발사해 박음
            Vector3 target5Center = RangeLayout.Targets[0].FaceCenter;
            int firstFieldId = 0;
            for (int i = 0; i < 60; i++)
            {
                _rig.Arrows.StepSimulation(0.05f);
                float offsetX = ((i % 10) - 4.5f) * 0.03f;
                float offsetY = ((i / 10) - 2.5f) * 0.03f;
                Vector3 origin = target5Center + new Vector3(offsetX, offsetY, -0.45f);
                int id = _rig.Arrows.FireArrowForTest(new ArrowLaunchParams(origin, Vector3.forward, 48.0f));
                if (i == 0)
                {
                    firstFieldId = id;
                }

                _rig.StepArrowsUntilIdle();
            }

            Assert.AreEqual(60, _rig.Arrows.FieldManager.CountedFieldArrowCount);
            Assert.AreEqual(0, _rig.Arrows.FieldManager.FadingArrowCount);

            // 61번째 발사 착탄 -> 같은 프레임에 1번 화살 페이드 시작, 손 보호 화살 유지
            _rig.Arrows.StepSimulation(0.05f);
            _rig.Arrows.FireArrowForTest(new ArrowLaunchParams(target5Center - new Vector3(0f, 0f, 0.45f), Vector3.forward, 48.0f));
            _rig.StepArrowsUntilIdle();

            Assert.AreEqual(60, _rig.Arrows.FieldManager.CountedFieldArrowCount);
            Assert.AreEqual(1, _rig.Arrows.FieldManager.FadingArrowCount);
            Assert.IsTrue(_rig.Arrows.FieldManager.TryGetArrowSnapshot(firstFieldId, out FieldArrowSnapshot fadingSnap));
            Assert.AreEqual(FieldArrowState.FadingOut, fadingSnap.State);
            Assert.AreEqual(protectedHeldId, _rig.Arrows.GetHeldArrowId(HandSide.Left));

            // 0.3초 경과 -> 페이드 완료 후 오브젝트 풀 반환
            _rig.Arrows.StepSimulation(0.35f);
            Assert.AreEqual(0, _rig.Arrows.FieldManager.FadingArrowCount);
            Assert.GreaterOrEqual(_rig.Arrows.PooledAvailableCount, 1, "제거된 화살은 파괴되지 않고 풀로 반환되어야 합니다.");
            Assert.IsTrue(_rig.Arrows.FieldManager.TryGetArrowSnapshot(protectedHeldId, out FieldArrowSnapshot heldStillAlive));
            Assert.AreEqual(FieldArrowState.Held, heldStillAlive.State);

            yield return null;
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.Scoring;
using BowSimulator.Tests.PlayMode.Weapons;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Extensions
{
    /// <summary>
    /// §7.2 F2-1~F2-7 걸쇠 무기 시험: 장전 절차와 발사 신호만 교체하고
    /// 실제 무기 세션→공통 안전 잠금(1손 복귀 엄밀 검증)→발사→ArrowFlightController 비행→
    /// 실제 표적 재질 충돌→공통 ScoreSession 기록까지 통합 검증한다.
    /// </summary>
    [TestFixture]
    public sealed class F2LatchedPipelinePlayModeTests
    {
        private const float ExpectedLatchedSpeedMps = 57.735027f;
        private const float ExpectedLatchedEnergyJoules = 50.0f;

        private WeaponPipelineTestHarness _pipeline;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _pipeline = new WeaponPipelineTestHarness();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _pipeline?.Dispose();
            _pipeline = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator F2_1_CockLatchReleaseLoadFire_RunsRealFlightTargetImpactAndScoreAcrossBodyDrawSettings()
        {
            _pipeline.ConfigureTarget(10, new Vector3(0f, 1.34f, 10.0f));
            int[] personalDrawSettingsCm = { 45, 55, 70 };

            for (int i = 0; i < personalDrawSettingsCm.Length; i++)
            {
                int personalDrawCm = personalDrawSettingsCm[i];
                PlayModeWeaponDriver driver = CreateF2Driver(personalDrawCm);
                try
                {
                    yield return null;

                    Vector3 gripPos = new Vector3(0f, 1.30f, 0f);
                    Quaternion aimRot = Quaternion.Euler(-0.5f, 0f, 0f);

                    GrabGripAndCockToRatio(driver, gripPos, aimRot, 1.0f, out HandFrameInput gripIn, out HandFrameInput drawIn);
                    Assert.IsTrue(driver.Controller.Session.LoadingProcedure.IsTensionLatched, $"개인 당김 {personalDrawCm}cm 고정 실패");

                    // 당기던 손을 놓고 무기에서 75cm 이상 멀리 치움
                    drawIn.GripValue = 0f;
                    drawIn.Position = gripPos + new Vector3(0.80f, -0.35f, -0.25f);
                    WeaponFrameOutput releasedDrawHand = driver.Step(gripIn, drawIn);
                    Assert.AreEqual(HandState.Empty, releasedDrawHand.RightHand.State);
                    Assert.IsTrue(releasedDrawHand.Weapon.IsLatched);

                    // 화살 올리기
                    WeaponFrameOutput loaded = driver.Step(gripIn, drawIn, externalLoadRequested: true);
                    Assert.IsTrue(loaded.Events.HasArrowNocked);
                    Assert.IsTrue(loaded.Weapon.HasArrowNocked);

                    // 고정 뒤에는 두 손 정렬을 쓰지 않음: 당기던 빈손이 옆/뒤로 크게 움직여도 화살 방향은 그립 손 앞쪽과 일치
                    drawIn.Position = gripPos + new Vector3(-0.90f, 0.50f, -0.40f);
                    WeaponFrameOutput aimed = driver.Step(gripIn, drawIn);
                    float aimAngleDiff = Vector3.Angle(aimed.Weapon.ArrowDirection, aimRot * Vector3.forward);
                    Assert.LessOrEqual(aimAngleDiff, 0.01f, "걸쇠 고정 후에는 두 손 정렬 없이 그립 손 무기의 앞쪽을 따라야 합니다.");

                    // 발사 신호 1회 -> 정확히 1발, 57.7m/s (50.0J, 개인 당김 설정과 무관)
                    WeaponFrameOutput shotOut = driver.Step(gripIn, drawIn, externalFireSignal: true);
                    Assert.IsTrue(shotOut.Shot.HasShot);
                    Assert.AreEqual(1, driver.FiredShots.Count);
                    Assert.That(shotOut.Shot.EnergyJoules, Is.EqualTo(ExpectedLatchedEnergyJoules).Within(0.01f));
                    Assert.That(shotOut.Shot.InitialSpeedMetersPerSecond, Is.EqualTo(ExpectedLatchedSpeedMps).Within(0.05f));
                    Assert.LessOrEqual(Vector3.Angle(shotOut.Shot.Direction, aimRot * Vector3.forward), 0.01f);

                    // 실제 비행 → 실제 10m 표적 충돌 → 공통 ScoreSession 기록
                    WeaponPipelineShotOutcome outcome = _pipeline.LaunchAndSimulateToScore(
                        in shotOut.Shot,
                        hasAssist: false,
                        arrowName: $"F2_1_Arrow_{personalDrawCm}cm");

                    Assert.IsTrue(outcome.HasImpact, "F2-1 실제 비행 표적 충돌 미발생");
                    Assert.AreEqual(ArrowSurfaceKind.Target, outcome.FirstImpact.SurfaceKind);
                    Assert.AreEqual(ArrowImpactOutcome.Embed, outcome.FirstImpact.Outcome);
                    Assert.AreEqual(ArrowFlightEndReason.Embedded, outcome.FlightEnd.EndReason);
                    Assert.That(outcome.FirstImpact.EmbedDepthMeters, Is.EqualTo(0.20f).Within(0.005f), "50J 정면 충돌은 표적 최대 박힘 깊이 20cm에 도달해야 합니다.");

                    Assert.IsTrue(outcome.WasRecordedInScoreSession);
                    Assert.AreEqual(ImpactKind.Stuck, outcome.RecordedScore.Kind);
                    Assert.Greater(outcome.RecordedScore.Points, 0);
                    float expectedDist = Vector3.Distance(shotOut.Shot.TipPosition, outcome.FirstImpact.HitPoint);
                    Assert.That(outcome.RecordedScore.Distance, Is.EqualTo(expectedDist).Within(0.01f));
                }
                finally
                {
                    driver.Dispose();
                }
            }

            Assert.AreEqual(personalDrawSettingsCm.Length, _pipeline.ScoreSession.Shots);
            Assert.AreEqual(personalDrawSettingsCm.Length, _pipeline.ScoreSession.Entries);
        }

        [UnityTest]
        public IEnumerator F2_2_Draw80PercentAndRelease_DoesNotLatchAndFiresZero()
        {
            PlayModeWeaponDriver driver = CreateF2Driver(55);
            try
            {
                yield return null;

                Vector3 gripPos = new Vector3(0f, 1.30f, 0f);
                GrabGripAndCockToRatio(driver, gripPos, Quaternion.identity, 0.80f, out HandFrameInput gripIn, out HandFrameInput drawIn);
                Assert.IsFalse(driver.Controller.Session.LoadingProcedure.IsTensionLatched, "80% 당김에서는 고정되면 안 됩니다.");

                drawIn.GripValue = 0f;
                WeaponFrameOutput released = driver.Step(gripIn, drawIn);
                Assert.IsFalse(released.Shot.HasShot);
                Assert.IsFalse(released.Weapon.IsLatched);
                Assert.AreEqual(HandState.Empty, released.RightHand.State);
                Assert.AreEqual(0, driver.FiredShots.Count);
                Assert.AreEqual(0, _pipeline.ScoreSession.Shots);
            }
            finally
            {
                driver.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator F2_3_LoadBeforeLatch_IsRejectedAndArrowRemainsInHand()
        {
            PlayModeWeaponDriver driver = CreateF2Driver(55);
            try
            {
                yield return null;

                Vector3 gripPos = new Vector3(0f, 1.30f, 0f);
                Vector3 restingNock = gripPos + driver.Profile.GetLocalRestingNockPosition();

                List<GrabCandidate> leftCands = new List<GrabCandidate>
                {
                    new GrabCandidate(GrabCandidateKind.GroundBow, 1, gripPos, true)
                };
                List<GrabCandidate> rightCands = new List<GrabCandidate>
                {
                    new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 2, restingNock, true)
                };

                HandFrameInput gripIn = HandFrameInput.CreateConnected(gripPos, Quaternion.identity, 0f, grabCandidates: leftCands);
                HandFrameInput arrowHandIn = HandFrameInput.CreateConnected(restingNock, Quaternion.identity, 0f, grabCandidates: rightCands);
                driver.Step(gripIn, arrowHandIn);

                // 왼손 무기 쥐기 + 오른손 화살 쥐기 (고정 전 상태)
                gripIn.GripValue = 0.85f;
                arrowHandIn.GripValue = 0.85f;
                driver.Step(gripIn, arrowHandIn);
                leftCands.Clear();
                rightCands.Clear();

                Assert.AreEqual(HandState.HoldingBow, driver.Controller.Session.GetHandState(HandSide.Left));
                Assert.AreEqual(HandState.HoldingArrow, driver.Controller.Session.GetHandState(HandSide.Right));

                // 1) 손에 든 화살을 시위 위치에 가져다 대며 장전 시도 -> 거부, 화살은 손에 유지
                arrowHandIn.HasExplicitArrowPose = true;
                arrowHandIn.ArrowNockPosition = restingNock;
                arrowHandIn.ArrowForward = Vector3.forward;
                WeaponFrameOutput attemptByHand = driver.Step(gripIn, arrowHandIn, externalLoadRequested: false);
                Assert.IsFalse(attemptByHand.Events.HasArrowNocked);
                Assert.IsFalse(attemptByHand.Weapon.HasArrowNocked);
                Assert.AreEqual(HandState.HoldingArrow, attemptByHand.RightHand.State);

                // 2) 외부 장전 신호로도 시도 -> 고정 전이므로 거부, 화살은 여전히 손에 유지
                WeaponFrameOutput attemptByRequest = driver.Step(gripIn, arrowHandIn, externalLoadRequested: true);
                Assert.IsFalse(attemptByRequest.Events.HasArrowNocked);
                Assert.IsFalse(attemptByRequest.Weapon.HasArrowNocked);
                Assert.AreEqual(HandState.HoldingArrow, attemptByRequest.RightHand.State);
                Assert.AreEqual(0, driver.FiredShots.Count);
            }
            finally
            {
                driver.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator F2_4_FireSignalWithoutProjectile_FiresZeroKeepsLatchAndNeverQueuesSignal()
        {
            _pipeline.ConfigureTarget(10, new Vector3(0f, 1.34f, 10.0f));
            PlayModeWeaponDriver driver = CreateF2Driver(55);
            try
            {
                yield return null;

                Vector3 gripPos = new Vector3(0f, 1.30f, 0f);
                GrabGripAndCockToRatio(driver, gripPos, Quaternion.identity, 1.0f, out HandFrameInput gripIn, out HandFrameInput drawIn);
                drawIn.GripValue = 0f;
                drawIn.Position = gripPos + new Vector3(0.75f, 0f, 0f);
                driver.Step(gripIn, drawIn);

                // 화살 없이 발사 신호 5회 -> 발사 0회, 고정 유지
                for (int i = 0; i < 5; i++)
                {
                    WeaponFrameOutput dryFire = driver.Step(gripIn, drawIn, externalFireSignal: true);
                    Assert.IsFalse(dryFire.Shot.HasShot);
                    Assert.IsTrue(dryFire.Weapon.IsLatched);
                    Assert.IsFalse(dryFire.Weapon.HasArrowNocked);
                }

                Assert.AreEqual(0, driver.FiredShots.Count);

                // 이제 화살 올리고 새 신호 없이 1초 대기 -> 이전 신호가 저장되지 않아 발사 0회
                WeaponFrameOutput loaded = driver.Step(gripIn, drawIn, externalLoadRequested: true, externalFireSignal: false);
                Assert.IsTrue(loaded.Weapon.HasArrowNocked);

                for (int f = 0; f < 80; f++)
                {
                    WeaponFrameOutput waitOut = driver.Step(gripIn, drawIn, externalFireSignal: false);
                    Assert.IsFalse(waitOut.Shot.HasShot);
                }

                Assert.AreEqual(0, driver.FiredShots.Count);

                // 새 발사 신호 1회에만 정확히 1발 발사 → 실제 비행 → 표적 박힘 → ScoreSession 기록
                WeaponFrameOutput shotOut = driver.Step(gripIn, drawIn, externalFireSignal: true);
                Assert.IsTrue(shotOut.Shot.HasShot);
                Assert.AreEqual(1, driver.FiredShots.Count);

                WeaponPipelineShotOutcome outcome = _pipeline.LaunchAndSimulateToScore(in shotOut.Shot, arrowName: "F2_4_Arrow");
                Assert.AreEqual(ArrowImpactOutcome.Embed, outcome.FirstImpact.Outcome);
                Assert.IsTrue(outcome.WasRecordedInScoreSession);
                Assert.AreEqual(1, _pipeline.ScoreSession.Entries);
            }
            finally
            {
                driver.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator F2_5_6_7_AllThreeLockCauses_VerifyStrictSingleHandRecoveryAndRealPipeline()
        {
            _pipeline.ConfigureTarget(10, new Vector3(0f, 1.34f, 10.0f));
            LockScenario[] scenarios =
            {
                LockScenario.SettingsMenu,
                LockScenario.GripHandFullLoss,
                LockScenario.SystemOverlay
            };

            for (int s = 0; s < scenarios.Length; s++)
            {
                LockScenario scenario = scenarios[s];
                PlayModeWeaponDriver driver = CreateF2Driver(55);
                try
                {
                    yield return null;

                    Vector3 gripPos = new Vector3(0f, 1.30f, 0f);
                    Vector3 farAwayPos = gripPos + new Vector3(0.75f, -0.20f, -0.30f);

                    // 1) 100% 당겨 고정 → 당기던 손 놓기(75cm 이격) → 화살 올리기
                    GrabGripAndCockToRatio(driver, gripPos, Quaternion.identity, 1.0f, out HandFrameInput gripIn, out HandFrameInput drawIn);
                    drawIn.GripValue = 0f;
                    drawIn.Position = farAwayPos;
                    driver.Step(gripIn, drawIn);

                    WeaponFrameOutput loaded = driver.Step(gripIn, drawIn, externalLoadRequested: true);
                    Assert.IsTrue(loaded.Weapon.HasArrowNocked);
                    Assert.IsTrue(loaded.Weapon.IsLatched);

                    // 2) F2-5: 그립 손만 쥔 채 안전 잠금 진입 + 발사 신호 10회 -> 발사 0회, 고정·화살 유지
                    bool isMenu = scenario == LockScenario.SettingsMenu;
                    bool isSystem = scenario == LockScenario.SystemOverlay;
                    if (scenario == LockScenario.GripHandFullLoss)
                    {
                        gripIn.IsConnected = false;
                    }

                    for (int pulse = 0; pulse < 10; pulse++)
                    {
                        WeaponFrameOutput lockedOut = driver.Step(
                            gripIn,
                            drawIn,
                            dt: 0.02f,
                            isMenuOpen: isMenu,
                            isSystemOverlay: isSystem,
                            externalFireSignal: true);

                        Assert.IsTrue(lockedOut.Weapon.IsSafetyLocked, $"{scenario}: 잠금 상태 유지 실패");
                        Assert.IsFalse(lockedOut.Shot.HasShot, $"{scenario}: 잠금 중 오발 발생");
                        Assert.IsTrue(lockedOut.Weapon.IsLatched, $"{scenario}: 잠금 중 고정 풀림");
                        Assert.IsTrue(lockedOut.Weapon.HasArrowNocked, $"{scenario}: 잠금 중 화살 소실");
                        Assert.IsTrue(lockedOut.LeftHand.RequiresRealignment, $"{scenario}: 활성 그립 손에 복귀 고리가 필요함");
                        Assert.IsFalse(lockedOut.RightHand.RequiresRealignment, $"{scenario}: 비활성 빈손은 복귀 조건에 포함되면 안 됨");
                    }

                    Assert.AreEqual(0, driver.FiredShots.Count);

                    // 3) F2-6 원인 종료 (완전 상실은 재연결 + 0.1초 연속 위치 보임으로 TrackingState.Normal 회복 확인)
                    gripIn.IsConnected = true;
                    gripIn.Position = gripPos + new Vector3(0.18f, 0f, 0f); // 10cm 밖

                    if (scenario == LockScenario.GripHandFullLoss)
                    {
                        for (int f = 0; f < 6; f++)
                        {
                            driver.Step(gripIn, drawIn, dt: 0.02f);
                        }

                        Assert.AreEqual(TrackingState.Normal, driver.Controller.LastOutput.LeftHand.TrackingState);
                    }

                    // 4) 엄밀한 1손 복귀 (a): 그립 손이 10cm 밖인 상태에서 일부러 빈손을 멈춘 그립/오늬 위치에 대고 1초 대기 -> 잠금 유지!
                    drawIn.Position = gripPos;
                    for (int f = 0; f < 50; f++)
                    {
                        WeaponFrameOutput outsideOut = driver.Step(gripIn, drawIn, dt: 0.02f);
                        Assert.IsTrue(outsideOut.Weapon.IsSafetyLocked, $"{scenario}: 그립 손 10cm 밖인데 잠금이 풀렸습니다.");
                        Assert.AreEqual(0f, outsideOut.Weapon.LockReleaseProgress, 1e-5f);
                    }

                    // 5) 엄밀한 1손 복귀 (b): 빈손을 다시 75cm 멀리 둔 채 그립 손만 10cm 이내로 0.16초 -> 아직 잠금 + 중간 이탈 시 리셋 확인
                    drawIn.Position = farAwayPos;
                    gripIn.Position = gripPos + new Vector3(0.05f, 0f, 0f);
                    for (int f = 0; f < 8; f++)
                    {
                        driver.Step(gripIn, drawIn, dt: 0.02f);
                    }

                    Assert.IsTrue(driver.Controller.LastOutput.Weapon.IsSafetyLocked, $"{scenario}: 0.16초 만에 조기 해제되면 안 됩니다.");
                    Assert.Greater(driver.Controller.LastOutput.Weapon.LockReleaseProgress, 0.5f);

                    // 10cm 밖(12cm)으로 이탈 -> 진행도 0 리셋
                    gripIn.Position = gripPos + new Vector3(0.12f, 0f, 0f);
                    WeaponFrameOutput resetOut = driver.Step(gripIn, drawIn, dt: 0.02f);
                    Assert.IsTrue(resetOut.Weapon.IsSafetyLocked);
                    Assert.AreEqual(0f, resetOut.Weapon.LockReleaseProgress, 1e-5f);

                    // 6) 엄밀한 1손 복귀 (c): 빈손은 여전히 75cm 이상 떨어져 있고, 그립 손만 10cm 이내 0.2초 연속 유지 -> 그립 손만으로 해제!
                    gripIn.Position = gripPos + new Vector3(0.04f, 0f, 0f);
                    for (int f = 0; f < 9; f++)
                    {
                        WeaponFrameOutput holdingOut = driver.Step(gripIn, drawIn, dt: 0.02f);
                        Assert.IsTrue(holdingOut.Weapon.IsSafetyLocked, $"{scenario}: 0.2초 도달 전({(f + 1) * 0.02f:F2}s) 해제되면 안 됩니다.");
                    }

                    WeaponFrameOutput unlockedOut = driver.Step(gripIn, drawIn, dt: 0.02f);
                    Assert.IsFalse(unlockedOut.Weapon.IsSafetyLocked, $"{scenario}: 그립 손만 0.2초 유지했는데 잠금이 해제되지 않았습니다.");
                    Assert.IsTrue(unlockedOut.Weapon.IsLatched);
                    Assert.IsTrue(unlockedOut.Weapon.HasArrowNocked);

                    // 7) 해제 뒤 새 신호 없이 1초 대기 -> 잠금 중 10회 신호가 지연 발사되지 않음(발사 0회)
                    for (int f = 0; f < 50; f++)
                    {
                        WeaponFrameOutput waitOut = driver.Step(gripIn, drawIn, dt: 0.02f, externalFireSignal: false);
                        Assert.IsFalse(waitOut.Shot.HasShot, $"{scenario}: 해제 후 새 신호 없이 지연 발사 발생");
                    }

                    Assert.AreEqual(0, driver.FiredShots.Count);

                    // 8) 새 발사 신호 1회 -> 정확히 1발(57.7m/s) → 실제 비행 → 표적 박힘 → ScoreSession 기록
                    WeaponFrameOutput firedOut = driver.Step(gripIn, drawIn, dt: 0.02f, externalFireSignal: true);
                    Assert.IsTrue(firedOut.Shot.HasShot, $"{scenario}: 해제 후 새 발사 신호에서 발사 실패");
                    Assert.AreEqual(1, driver.FiredShots.Count);
                    Assert.That(firedOut.Shot.InitialSpeedMetersPerSecond, Is.EqualTo(ExpectedLatchedSpeedMps).Within(0.05f));

                    WeaponPipelineShotOutcome outcome = _pipeline.LaunchAndSimulateToScore(
                        in firedOut.Shot,
                        hasAssist: false,
                        arrowName: $"F2_7_Arrow_{scenario}");

                    Assert.IsTrue(outcome.HasImpact, $"{scenario}: 해제 후 발사 화살 표적 충돌 미발생");
                    Assert.AreEqual(ArrowImpactOutcome.Embed, outcome.FirstImpact.Outcome);
                    Assert.IsTrue(outcome.WasRecordedInScoreSession);
                    Assert.AreEqual(ImpactKind.Stuck, outcome.RecordedScore.Kind);
                    Assert.Greater(outcome.RecordedScore.Points, 0);
                }
                finally
                {
                    driver.Dispose();
                }
            }

            Assert.AreEqual(scenarios.Length, _pipeline.ScoreSession.Shots);
            Assert.AreEqual(scenarios.Length, _pipeline.ScoreSession.Entries);
        }

        [UnityTest]
        public IEnumerator F2_InactiveHandFullLossDoesNotLockWeapon_AndReleasingGripInLockCancelsAndClearsRecovery()
        {
            PlayModeWeaponDriver driver = CreateF2Driver(55);
            try
            {
                yield return null;

                Vector3 gripPos = new Vector3(0f, 1.30f, 0f);
                GrabGripAndCockToRatio(driver, gripPos, Quaternion.identity, 1.0f, out HandFrameInput gripIn, out HandFrameInput drawIn);
                drawIn.GripValue = 0f;
                drawIn.Position = gripPos + new Vector3(0.75f, 0f, 0f);
                driver.Step(gripIn, drawIn);
                driver.Step(gripIn, drawIn, externalLoadRequested: true);

                // §6.5: 무기를 쥐지 않은 비활성 빈손(오른손)의 완전 상실은 무기를 잠그지 않음
                drawIn.IsConnected = false;
                WeaponFrameOutput inactiveLoss = driver.Step(gripIn, drawIn);
                Assert.IsFalse(inactiveLoss.Weapon.IsSafetyLocked, "비활성 빈손의 완전 상실은 걸쇠 무기를 잠그면 안 됩니다.");
                Assert.IsTrue(inactiveLoss.RightHand.IsLocked);
                Assert.IsFalse(inactiveLoss.LeftHand.IsLocked);

                // §6.6: 메뉴 잠금 중 마지막 활성 손(그립 손)을 놓으면 무기·화살이 떨어지고 해제 조건 소멸
                drawIn.IsConnected = true;
                WeaponFrameOutput menuLock = driver.Step(gripIn, drawIn, isMenuOpen: true);
                Assert.IsTrue(menuLock.Weapon.IsSafetyLocked);

                gripIn.GripValue = 0f;
                WeaponFrameOutput droppedInLock = driver.Step(gripIn, drawIn, isMenuOpen: true);
                Assert.IsTrue(droppedInLock.Events.HasDroppedBow);
                Assert.IsTrue(droppedInLock.Events.HasDroppedArrow);
                Assert.IsFalse(droppedInLock.Weapon.HasArrowNocked);
                Assert.IsFalse(droppedInLock.Weapon.IsLatched);
                Assert.IsFalse(droppedInLock.Weapon.IsSafetyLocked);
                Assert.IsFalse(droppedInLock.LeftHand.RequiresRealignment);
                Assert.AreEqual(0, driver.FiredShots.Count);
            }
            finally
            {
                driver.Dispose();
            }
        }

        private static PlayModeWeaponDriver CreateF2Driver(int personalMaxDrawCm)
        {
            return new PlayModeWeaponDriver(
                profile: PlayModeF2ProfileFactory.CreateLatchedTestProfile(),
                loadingProcedure: new PlayModeF2LatchedLoadingProcedure(),
                fireSignal: new PlayModeF2TriggerFireSignal(),
                personalMaxDrawCm: personalMaxDrawCm);
        }

        private static void GrabGripAndCockToRatio(
            PlayModeWeaponDriver driver,
            Vector3 gripPos,
            Quaternion gripRot,
            float targetDrawRatio,
            out HandFrameInput gripIn,
            out HandFrameInput drawIn)
        {
            Vector3 restingNock = gripPos + gripRot * driver.Profile.GetLocalRestingNockPosition();
            List<GrabCandidate> leftCands = new List<GrabCandidate>
            {
                new GrabCandidate(GrabCandidateKind.GroundBow, 1, gripPos, true)
            };
            List<GrabCandidate> rightCands = new List<GrabCandidate>();

            gripIn = HandFrameInput.CreateConnected(gripPos, gripRot, 0f, grabCandidates: leftCands);
            drawIn = HandFrameInput.CreateConnected(restingNock, gripRot, 0f, grabCandidates: rightCands);
            driver.Step(gripIn, drawIn);

            gripIn.GripValue = 0.85f;
            driver.Step(gripIn, drawIn);
            leftCands.Clear();

            rightCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowString, 2, restingNock, true));
            drawIn.GripValue = 0.85f;
            driver.Step(gripIn, drawIn);
            rightCands.Clear();

            float personalMaxDrawMeters = driver.Controller.Session.PersonalDrawSettings.ComputeWeaponMaxDrawMeters(driver.Profile);
            float drawMeters = personalMaxDrawMeters * targetDrawRatio;
            drawIn.Position = gripPos + gripRot * driver.Profile.GetLocalDrawnNockPosition(drawMeters);

            for (int f = 0; f < 6; f++)
            {
                driver.Step(gripIn, drawIn);
            }
        }

        private enum LockScenario
        {
            SettingsMenu,
            GripHandFullLoss,
            SystemOverlay
        }
    }
}

using System.Collections;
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
    /// §7.1 F1 렛오프 시험 프로필을 데이터만 교체해 실제 무기 세션→공통 안전 잠금→발사→
    /// ArrowFlightController 비행→실제 표적 재질 충돌→공통 ScoreSession 기록까지 통합 검증한다.
    /// </summary>
    [TestFixture]
    public sealed class F1LetOffPipelinePlayModeTests
    {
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
        public IEnumerator F1_DataOnlyLetOffProfile_FiveDrawPoints_MatchSpecAndCompleteRealFlightAndScore()
        {
            WeaponProfile f1Profile = PlayModeF1ProfileFactory.CreateLetOffTestProfile();
            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(
                profile: f1Profile,
                loadingProcedure: null,
                fireSignal: null,
                personalMaxDrawCm: 55);

            try
            {
                Assert.IsInstanceOf<LongbowLoadingProcedure>(driver.Controller.Session.LoadingProcedure);
                Assert.IsInstanceOf<StringReleaseFireSignal>(driver.Controller.Session.FireSignal);

                yield return null;

                // §7.1 5개 기준 지점 (5%, 25%, 50%, 75%, 100%)
                // NockSide.Left의 1.5cm 받침점 오프셋(§3.1·§3.4)과 중력 낙차를 감안해 25%·50%는 5m 과녁 중앙을 조준한다.
                DrawCheckPoint[] points =
                {
                    new DrawCheckPoint(0.0502f, 0.183f, 0.30f, 4.47f, 0.45f, Quaternion.identity, expectEmbed: false),
                    new DrawCheckPoint(0.25f, 0.775f, 7.04f, 21.66f, 5.0f, Quaternion.Euler(-3.0f, 3.0f, 0f), expectEmbed: true),
                    new DrawCheckPoint(0.50f, 1.000f, 22.67f, 38.88f, 5.0f, Quaternion.Euler(-0.8f, 2.1f, 0f), expectEmbed: true),
                    new DrawCheckPoint(0.75f, 0.733f, 38.17f, 50.44f, 5.0f, Quaternion.identity, expectEmbed: true),
                    new DrawCheckPoint(1.00f, 0.250f, 45.00f, 54.77f, 5.0f, Quaternion.identity, expectEmbed: true)
                };

                float previousEnergy = 0f;
                float peakForceRatio = 0f;
                float fullDrawForceRatio = 0f;
                float draw25EmbedDepth = 0f;
                float draw100EmbedDepth = 0f;

                for (int i = 0; i < points.Length; i++)
                {
                    DrawCheckPoint point = points[i];
                    driver.Controller.Session.ResetSession();

                    Vector3 bowPos = new Vector3(0f, 1.30f, 0f);
                    driver.GrabBowAndNockArrow(
                        HandSide.Left,
                        NockSide.Left,
                        bowPos,
                        point.BowRotation,
                        out HandFrameInput bowIn,
                        out HandFrameInput strIn);

                    float drawMeters = f1Profile.StandardDrawLengthMeters * point.DrawRatio;
                    strIn.Position = bowPos + point.BowRotation * f1Profile.GetLocalDrawnNockPosition(drawMeters);

                    WeaponFrameOutput drawn = default;
                    for (int f = 0; f < 24; f++)
                    {
                        drawn = driver.StepByRole(HandSide.Left, bowIn, strIn);
                    }

                    Assert.That(
                        drawn.Weapon.ForceRatio,
                        Is.EqualTo(point.ExpectedForceRatio).Within(0.01f),
                        $"F1 {point.DrawRatio * 100f:F0}% 힘 비율 불일치");

                    if (drawn.Weapon.ForceRatio > peakForceRatio)
                    {
                        peakForceRatio = drawn.Weapon.ForceRatio;
                    }

                    if (i == points.Length - 1)
                    {
                        fullDrawForceRatio = drawn.Weapon.ForceRatio;
                    }

                    strIn.GripValue = 0f;
                    WeaponFrameOutput shotOut = driver.StepByRole(HandSide.Left, bowIn, strIn);
                    Assert.IsTrue(shotOut.Shot.HasShot, $"F1 {point.DrawRatio * 100f:F0}% 발사 실패");

                    float speedRelErr = Mathf.Abs(shotOut.Shot.InitialSpeedMetersPerSecond - point.ExpectedSpeedMps) / point.ExpectedSpeedMps;
                    Assert.LessOrEqual(
                        speedRelErr,
                        0.005f,
                        $"F1 {point.DrawRatio * 100f:F0}% 처음 속도 오차 0.5% 초과 (실측 {shotOut.Shot.InitialSpeedMetersPerSecond:F3}m/s, 기대 {point.ExpectedSpeedMps:F2}m/s)");

                    Assert.Greater(shotOut.Shot.EnergyJoules, previousEnergy, "F1 에너지는 당김 증가에 따라 계속 증가해야 합니다.");
                    previousEnergy = shotOut.Shot.EnergyJoules;

                    // 실제 5m 표적 배치 (5% 약한 발사는 사선 제한 없음 규칙대로 표적 가까이 0.45m 앞 위치에서 재질 Drop 확인)
                    Vector3 targetFrontCenter = point.ExpectEmbed
                        ? new Vector3(0f, 1.34f, point.TargetFrontZ)
                        : new Vector3(shotOut.Shot.TipPosition.x, shotOut.Shot.TipPosition.y, shotOut.Shot.TipPosition.z + point.TargetFrontZ);
                    _pipeline.ConfigureTarget(5, targetFrontCenter);

                    WeaponPipelineShotOutcome outcome = _pipeline.LaunchAndSimulateToScore(
                        in shotOut.Shot,
                        hasAssist: false,
                        arrowName: $"F1Arrow_{i}");

                    Assert.IsTrue(outcome.HasImpact, $"F1 {point.DrawRatio * 100f:F0}% 실제 비행 충돌 미발생");
                    Assert.AreEqual(ArrowSurfaceKind.Target, outcome.FirstImpact.SurfaceKind);
                    Assert.IsTrue(outcome.WasRecordedInScoreSession, $"F1 {point.DrawRatio * 100f:F0}% ScoreSession 기록 누락");

                    float expectedDistance = Vector3.Distance(shotOut.Shot.TipPosition, outcome.FirstImpact.HitPoint);
                    Assert.That(outcome.RecordedScore.Distance, Is.EqualTo(expectedDistance).Within(0.01f));

                    if (point.ExpectEmbed)
                    {
                        Assert.AreEqual(ArrowImpactOutcome.Embed, outcome.FirstImpact.Outcome);
                        Assert.AreEqual(ArrowFlightEndReason.Embedded, outcome.FlightEnd.EndReason);
                        Assert.AreEqual(ImpactKind.Stuck, outcome.RecordedScore.Kind);
                        Assert.Greater(outcome.RecordedScore.Points, 0);

                        if (i == 1)
                        {
                            draw25EmbedDepth = outcome.FirstImpact.EmbedDepthMeters;
                        }
                        else if (i == points.Length - 1)
                        {
                            draw100EmbedDepth = outcome.FirstImpact.EmbedDepthMeters;
                        }
                    }
                    else
                    {
                        Assert.AreEqual(ArrowImpactOutcome.Drop, outcome.FirstImpact.Outcome);
                        Assert.AreEqual(ArrowFlightEndReason.Dropped, outcome.FlightEnd.EndReason);
                        Assert.AreEqual(ImpactKind.Dropped, outcome.RecordedScore.Kind);
                        Assert.AreEqual(0, outcome.RecordedScore.Points);
                    }
                }

                // 끝에서 힘은 정점의 25%로 줄고, 에너지는 계속 늘어 박힘 깊이도 깊어짐 확인
                Assert.That(fullDrawForceRatio / peakForceRatio, Is.EqualTo(0.25f).Within(0.01f));
                Assert.Greater(draw100EmbedDepth, draw25EmbedDepth);
                Assert.AreEqual(points.Length, _pipeline.ScoreSession.Shots);
                Assert.AreEqual(points.Length, _pipeline.ScoreSession.Entries);
            }
            finally
            {
                driver.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator F1_PassesCommonSafetyLock_ScalesPersonalDraw_AndLeavesDefaultLongbowUnchanged()
        {
            _pipeline.ConfigureTarget(5, new Vector3(0f, 1.34f, 5.0f));

            // 1) F1 프로필: 개인 최대 당김 70cm 체형 보정(63.64cm) + 공통 안전 잠금 통과 → 발사 → 실제 비행 → 표적 충돌 → ScoreSession
            WeaponProfile f1Profile = PlayModeF1ProfileFactory.CreateLetOffTestProfile();
            PlayModeWeaponDriver f1Driver = new PlayModeWeaponDriver(
                profile: f1Profile,
                personalMaxDrawCm: 70);

            try
            {
                yield return null;

                float scaledMaxDraw = f1Profile.ComputePersonalMaxDrawMeters(0.70f);
                Assert.That(scaledMaxDraw, Is.EqualTo(0.50f * (70f / 55f)).Within(0.001f));

                Vector3 bowPos = new Vector3(0f, 1.30f, 0f);
                f1Driver.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    bowPos,
                    Quaternion.identity,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn);

                strIn.Position = bowPos + f1Profile.GetLocalDrawnNockPosition(scaledMaxDraw);
                for (int f = 0; f < 24; f++)
                {
                    f1Driver.StepByRole(HandSide.Left, bowIn, strIn);
                }

                // 공통 안전 잠금 진입 (설정 메뉴)
                WeaponFrameOutput locked = f1Driver.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: true);
                Assert.IsTrue(locked.Weapon.IsSafetyLocked);
                Assert.IsTrue(locked.LeftHand.RequiresRealignment);
                Assert.IsTrue(locked.RightHand.RequiresRealignment);

                // 메뉴 종료 후 두 손 모두 10cm 이내 0.2초 유지해야 잠금 해제
                Vector3 savedBowPos = bowIn.Position;
                bowIn.Position = savedBowPos + new Vector3(0.15f, 0f, 0f);
                for (int f = 0; f < 20; f++)
                {
                    f1Driver.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f, isMenuOpen: false);
                }

                Assert.IsTrue(f1Driver.Controller.LastOutput.Weapon.IsSafetyLocked, "활 손이 10cm 밖이면 F1 잠금이 유지되어야 합니다.");

                bowIn.Position = savedBowPos;
                for (int f = 0; f < 12; f++)
                {
                    f1Driver.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f, isMenuOpen: false);
                }

                Assert.IsFalse(f1Driver.Controller.LastOutput.Weapon.IsSafetyLocked, "두 손 0.2초 복귀 후 F1 잠금이 해제되어야 합니다.");

                // 0.1초 복귀 블렌드 완료 후 발사
                for (int f = 0; f < 8; f++)
                {
                    f1Driver.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f);
                }

                strIn.GripValue = 0f;
                WeaponFrameOutput f1Shot = f1Driver.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f);
                Assert.IsTrue(f1Shot.Shot.HasShot);
                Assert.That(f1Shot.Shot.InitialSpeedMetersPerSecond, Is.EqualTo(54.77f).Within(0.27f));

                WeaponPipelineShotOutcome f1Outcome = _pipeline.LaunchAndSimulateToScore(in f1Shot.Shot, arrowName: "F1_PostLockArrow");
                Assert.AreEqual(ArrowImpactOutcome.Embed, f1Outcome.FirstImpact.Outcome);
                Assert.IsTrue(f1Outcome.WasRecordedInScoreSession);
                Assert.AreEqual(ImpactKind.Stuck, f1Outcome.RecordedScore.Kind);
                Assert.Greater(f1Outcome.RecordedScore.Points, 0);
            }
            finally
            {
                f1Driver.Dispose();
            }

            // 2) 기본 장궁 프로필: 동일한 파이프라인에서 55cm 100% → 48.0m/s, 박힘, 점수 기록이 변함없이 유지됨 확인
            PlayModeWeaponDriver longbowDriver = new PlayModeWeaponDriver(
                profile: WeaponProfile.CreateDefaultLongbow(),
                personalMaxDrawCm: 55);

            try
            {
                Vector3 bowPos = new Vector3(0f, 1.30f, 0f);
                longbowDriver.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    bowPos,
                    Quaternion.identity,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn);

                strIn.Position = bowPos + longbowDriver.Profile.GetLocalDrawnNockPosition(0.55f);
                for (int f = 0; f < 24; f++)
                {
                    longbowDriver.StepByRole(HandSide.Left, bowIn, strIn);
                }

                strIn.GripValue = 0f;
                WeaponFrameOutput bowShot = longbowDriver.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsTrue(bowShot.Shot.HasShot);
                Assert.That(bowShot.Shot.InitialSpeedMetersPerSecond, Is.EqualTo(48.0f).Within(0.05f));
                Assert.That(bowShot.Shot.EnergyJoules, Is.EqualTo(34.56f).Within(0.05f));

                WeaponPipelineShotOutcome bowOutcome = _pipeline.LaunchAndSimulateToScore(in bowShot.Shot, arrowName: "Longbow_BaselineArrow");
                Assert.AreEqual(ArrowImpactOutcome.Embed, bowOutcome.FirstImpact.Outcome);
                Assert.That(bowOutcome.FirstImpact.EmbedDepthMeters, Is.EqualTo(0.186f).Within(0.015f));
                Assert.IsTrue(bowOutcome.WasRecordedInScoreSession);
                Assert.AreEqual(ImpactKind.Stuck, bowOutcome.RecordedScore.Kind);
                Assert.Greater(bowOutcome.RecordedScore.Points, 0);
                Assert.AreEqual(2, _pipeline.ScoreSession.Shots);
                Assert.AreEqual(2, _pipeline.ScoreSession.Entries);
            }
            finally
            {
                longbowDriver.Dispose();
            }
        }

        private readonly struct DrawCheckPoint
        {
            public float DrawRatio { get; }
            public float ExpectedForceRatio { get; }
            public float ExpectedEnergyJoules { get; }
            public float ExpectedSpeedMps { get; }
            public float TargetFrontZ { get; }
            public Quaternion BowRotation { get; }
            public bool ExpectEmbed { get; }

            public DrawCheckPoint(
                float drawRatio,
                float expectedForceRatio,
                float expectedEnergyJoules,
                float expectedSpeedMps,
                float targetFrontZ,
                Quaternion bowRotation,
                bool expectEmbed)
            {
                DrawRatio = drawRatio;
                ExpectedForceRatio = expectedForceRatio;
                ExpectedEnergyJoules = expectedEnergyJoules;
                ExpectedSpeedMps = expectedSpeedMps;
                TargetFrontZ = targetFrontZ;
                BowRotation = bowRotation;
                ExpectEmbed = expectEmbed;
            }
        }
    }
}

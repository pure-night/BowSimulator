using System.Collections;
using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.Locomotion;
using BowSimulator.Scoring;
using BowSimulator.Tests.PlayMode.Weapons;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Extensions
{
    /// <summary>
    /// §1.4, §4.1, §6.1, §7.3 S8 이동 중 발사 검증:
    /// 실제 MovementProfile·StickMotion으로 앞·뒤·좌·우 4방향 2.0m/s 이동 중 각 5발(총 20발)을 발사하고,
    /// 같은 자세 정지 발사와 출발점(1mm 이하)·처음 속도·방향·실제 ArrowFlightController 비행 변위를 비교한다.
    /// </summary>
    [TestFixture]
    public sealed class S8MovingShotPipelinePlayModeTests
    {
        private const float FixedDeltaTime = PlayModeWeaponDriver.FixedDeltaTime;
        private const float ExpectedWalkSpeedMps = 2.0f;
        private const int ShotsPerDirection = 5;
        private const float FreeFlightComparisonSeconds = 0.25f;

        private static readonly Vector3 LocalHeadOffset = new Vector3(0f, 1.65f, 0f);
        private static readonly Vector3 LocalBowOffset = new Vector3(0f, 1.30f, 0f);

        private WeaponPipelineTestHarness _pipeline;
        private MovementProfile _movementProfile;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _pipeline = new WeaponPipelineTestHarness();
            _movementProfile = ScriptableObject.CreateInstance<MovementProfile>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _pipeline?.Dispose();
            _pipeline = null;

            if (_movementProfile != null)
            {
                Object.Destroy(_movementProfile);
                _movementProfile = null;
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator S8_RealStickMovement_FourDirectionsFiveShotsEach_MatchesStationaryOriginSpeedDirectionAndFlight()
        {
            // 1) 정지 기준 발사 확보 (동일한 로컬 자세, 이동 0)
            ArrowShotResult baselineShot = FireStationaryBaseline(out Vector3 baselineTipLocalToRig);
            _pipeline.LaunchAndSimulateDuration(
                in baselineShot,
                FreeFlightComparisonSeconds,
                out Vector3 baselineEndTip,
                out Vector3 baselineEndVelocity,
                "S8_StationaryBaselineArrow");
            Vector3 baselineFlightDisplacement = baselineEndTip - baselineShot.TipPosition;

            Assert.That(baselineShot.InitialSpeedMetersPerSecond, Is.EqualTo(48.0f).Within(0.01f));

            // 2) 앞·뒤·좌·우 4방향 × 각 5발 = 총 20발 (실제 StickMotion 2.0m/s 연속 주행 중 발사)
            MoveDirectionCase[] directions =
            {
                new MoveDirectionCase("Forward", Vector2.up, Vector3.forward),
                new MoveDirectionCase("Backward", Vector2.down, Vector3.back),
                new MoveDirectionCase("Left", Vector2.left, Vector3.left),
                new MoveDirectionCase("Right", Vector2.right, Vector3.right)
            };

            int totalVerifiedShots = 0;

            for (int d = 0; d < directions.Length; d++)
            {
                MoveDirectionCase dirCase = directions[d];
                StickMotion motion = new StickMotion(_movementProfile);
                PlayModeWeaponDriver driver = new PlayModeWeaponDriver(personalMaxDrawCm: 55);

                try
                {
                    yield return null;

                    Vector3 rigPosition = Vector3.zero;
                    List<GrabCandidate> leftCands = new List<GrabCandidate>();
                    List<GrabCandidate> rightCands = new List<GrabCandidate>();

                    // 왼손으로 활을 쥐고 정면 유지
                    Vector3 restingLocalNock = LocalBowOffset + driver.Profile.GetLocalRestingNockPosition();
                    Vector3 drawnLocalNock = LocalBowOffset + driver.Profile.GetLocalDrawnNockPosition(0.55f);
                    Vector3 arrowForward = (Vector3.forward + Vector3.left * 0.06f).normalized;

                    HandFrameInput bowIn = HandFrameInput.CreateConnected(rigPosition + LocalBowOffset, Quaternion.identity, 0f, grabCandidates: leftCands);
                    HandFrameInput strIn = HandFrameInput.CreateConnected(rigPosition + restingLocalNock, Quaternion.identity, 0f, grabCandidates: rightCands);
                    driver.Step(bowIn, strIn, FixedDeltaTime, headPos: rigPosition + LocalHeadOffset);

                    leftCands.Add(new GrabCandidate(GrabCandidateKind.GroundBow, 10, bowIn.Position, true));
                    bowIn.GripValue = 0.85f;
                    driver.Step(bowIn, strIn, FixedDeltaTime, headPos: rigPosition + LocalHeadOffset);
                    leftCands.Clear();
                    Assert.AreEqual(HandState.HoldingBow, driver.Controller.Session.GetHandState(HandSide.Left));

                    // 실제 StickMotion으로 2.0m/s 도달까지 가속 (0.15초 = 12프레임 @ 80Hz)
                    for (int f = 0; f < 12; f++)
                    {
                        StepStickMovementAndWeapon(
                            motion,
                            dirCase.StickInput,
                            ref rigPosition,
                            driver,
                            ref bowIn,
                            ref strIn,
                            restingLocalNock,
                            out _);
                    }

                    // 이동을 멈추지 않고 연속 2.0m/s 주행 중 5발 발사
                    for (int shotIndex = 0; shotIndex < ShotsPerDirection; shotIndex++)
                    {
                        // (a) 화살 꺼내기
                        Vector3 quiverGrabLocal = restingLocalNock + Vector3.left * 0.18f;
                        rightCands.Clear();
                        rightCands.Add(new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 100 + shotIndex, rigPosition + quiverGrabLocal, true));
                        strIn.GripValue = 0.85f;
                        strIn.HasExplicitArrowPose = false;

                        // 이동이 먼저 적용되므로 후보 좌표도 이동 후 손 위치와 일치하도록 스텝 내부에서 갱신
                        StepStickMovementAndGrabArrow(
                            motion,
                            dirCase.StickInput,
                            ref rigPosition,
                            driver,
                            ref bowIn,
                            ref strIn,
                            quiverGrabLocal,
                            rightCands,
                            100 + shotIndex);
                        rightCands.Clear();
                        Assert.AreEqual(HandState.HoldingArrow, driver.Controller.Session.GetHandState(HandSide.Right));

                        // (b) 화살 걸기 (이동 적용된 프레임의 시위 위치)
                        strIn.HasExplicitArrowPose = true;
                        strIn.ArrowForward = arrowForward;
                        WeaponFrameOutput nockedOut = StepStickMovementAndWeapon(
                            motion,
                            dirCase.StickInput,
                            ref rigPosition,
                            driver,
                            ref bowIn,
                            ref strIn,
                            restingLocalNock,
                            out _);
                        Assert.IsTrue(nockedOut.Events.HasArrowNocked, $"{dirCase.Name} #{shotIndex + 1} 화살 걸기 실패");

                        // (c) 100% 당김 유지 (0.25초 = 20프레임 @ 80Hz, 0.2초 정렬 블렌드 완전 종료)
                        strIn.HasExplicitArrowPose = false;
                        for (int f = 0; f < 20; f++)
                        {
                            StepStickMovementAndWeapon(
                                motion,
                                dirCase.StickInput,
                                ref rigPosition,
                                driver,
                                ref bowIn,
                                ref strIn,
                                drawnLocalNock,
                                out _);
                        }

                        // (d) 시위 손 놓기 -> §1.4 순서(3단계 이동 적용 → 4단계 정렬 → 5단계 즉시 발사)
                        strIn.GripValue = 0f;
                        WeaponFrameOutput shotOut = StepStickMovementAndWeapon(
                            motion,
                            dirCase.StickInput,
                            ref rigPosition,
                            driver,
                            ref bowIn,
                            ref strIn,
                            drawnLocalNock,
                            out Vector3 frameMoveVelocity);

                        // 실제 2.0m/s 이동 속도 및 방향 확인
                        Assert.That(
                            Vector3.Dot(frameMoveVelocity, dirCase.ExpectedWorldDirection),
                            Is.EqualTo(ExpectedWalkSpeedMps).Within(0.01f),
                            $"{dirCase.Name} #{shotIndex + 1} 발사 프레임 이동 속도가 2.0m/s가 아닙니다.");

                        // 1) 놓은 바로 그 프레임에 발사됨 (지연 0ms)
                        Assert.IsTrue(shotOut.Shot.HasShot, $"{dirCase.Name} #{shotIndex + 1} 놓은 프레임 즉시 발사 실패");

                        // 2) 출발점과 그 프레임에 보이는 촉의 차이 1mm 이하 (§7.3 S8)
                        float visibleTipError = Vector3.Distance(shotOut.Shot.TipPosition, shotOut.Weapon.ArrowTipPosition);
                        Assert.LessOrEqual(
                            visibleTipError,
                            0.001f,
                            $"{dirCase.Name} #{shotIndex + 1} 출발점과 보이는 촉 오차 초과: {visibleTipError * 1000f:F3}mm");

                        // 이동이 먼저 반영된 그 프레임의 활 로컬 촉 위치와 정지 기준 발사의 로컬 촉 위치도 1mm 이하 일치
                        Vector3 movingTipLocalToRig = shotOut.Shot.TipPosition - rigPosition;
                        float rigSyncedTipError = Vector3.Distance(movingTipLocalToRig, baselineTipLocalToRig);
                        Assert.LessOrEqual(
                            rigSyncedTipError,
                            0.001f,
                            $"{dirCase.Name} #{shotIndex + 1} 이동 프레임 출발점이 활과 벌어짐: {rigSyncedTipError * 1000f:F3}mm");

                        // 3) 처음 속도 일치 (플레이어 이동 속도 2.0m/s 미합산)
                        Assert.That(
                            shotOut.Shot.InitialSpeedMetersPerSecond,
                            Is.EqualTo(baselineShot.InitialSpeedMetersPerSecond).Within(0.001f),
                            $"{dirCase.Name} #{shotIndex + 1} 이동 속도가 화살 처음 속도에 합산되었습니다.");

                        // 4) 처음 방향 일치 (횡이동 속도 미합산)
                        float directionDiffDeg = Vector3.Angle(shotOut.Shot.Direction, baselineShot.Direction);
                        Assert.LessOrEqual(
                            directionDiffDeg,
                            0.01f,
                            $"{dirCase.Name} #{shotIndex + 1} 이동 속도가 화살 방향을 편향시켰습니다: {directionDiffDeg:F4}도");

                        // 5) 실제 ArrowFlightController 비행 변위와 종단 속도가 정지 발사와 1mm 이하 일치
                        _pipeline.LaunchAndSimulateDuration(
                            in shotOut.Shot,
                            FreeFlightComparisonSeconds,
                            out Vector3 movingEndTip,
                            out Vector3 movingEndVelocity,
                            $"S8_{dirCase.Name}_{shotIndex + 1}");

                        Vector3 movingFlightDisplacement = movingEndTip - shotOut.Shot.TipPosition;
                        float displacementDiff = Vector3.Distance(movingFlightDisplacement, baselineFlightDisplacement);
                        float velocityDiff = Vector3.Distance(movingEndVelocity, baselineEndVelocity);
                        Assert.LessOrEqual(displacementDiff, 0.001f, $"{dirCase.Name} #{shotIndex + 1} 실제 비행 변위 불일치");
                        Assert.LessOrEqual(velocityDiff, 0.001f, $"{dirCase.Name} #{shotIndex + 1} 실제 비행 종단 속도 불일치");

                        totalVerifiedShots++;
                    }

                    Assert.AreEqual(ShotsPerDirection, driver.FiredShots.Count);
                    Assert.Greater(rigPosition.magnitude, 2.0f, $"{dirCase.Name}: 실제 이동 누적이 충분하지 않습니다.");
                }
                finally
                {
                    driver.Dispose();
                }
            }

            Assert.AreEqual(20, totalVerifiedShots);
        }

        [UnityTest]
        public IEnumerator S8_MovingShotsInAllFourDirections_HitRealTargetAndRecordScoreSession()
        {
            _pipeline.ConfigureTarget(5, new Vector3(0f, 1.34f, 5.0f));

            MoveDirectionCase[] directions =
            {
                new MoveDirectionCase("Forward", Vector2.up, Vector3.forward),
                new MoveDirectionCase("Backward", Vector2.down, Vector3.back),
                new MoveDirectionCase("Left", Vector2.left, Vector3.left),
                new MoveDirectionCase("Right", Vector2.right, Vector3.right)
            };

            for (int d = 0; d < directions.Length; d++)
            {
                MoveDirectionCase dirCase = directions[d];
                StickMotion motion = new StickMotion(_movementProfile);
                PlayModeWeaponDriver driver = new PlayModeWeaponDriver(personalMaxDrawCm: 55);

                try
                {
                    yield return null;

                    // 24프레임(0.30초) 가속+등속 주행 거리 약 0.50m를 거슬러 시작해 원점 근처를 2.0m/s로 통과하며 발사
                    Vector3 rigPosition = -dirCase.ExpectedWorldDirection * 0.50f;
                    Vector3 bowPos = rigPosition + LocalBowOffset;

                    driver.GrabBowAndNockArrow(
                        HandSide.Left,
                        NockSide.Left,
                        bowPos,
                        Quaternion.identity,
                        out HandFrameInput bowIn,
                        out HandFrameInput strIn);

                    Vector3 drawnLocalNock = LocalBowOffset + driver.Profile.GetLocalDrawnNockPosition(0.55f);
                    for (int f = 0; f < 24; f++)
                    {
                        StepStickMovementAndWeapon(
                            motion,
                            dirCase.StickInput,
                            ref rigPosition,
                            driver,
                            ref bowIn,
                            ref strIn,
                            drawnLocalNock,
                            out _);
                    }

                    strIn.GripValue = 0f;
                    WeaponFrameOutput shotOut = StepStickMovementAndWeapon(
                        motion,
                        dirCase.StickInput,
                        ref rigPosition,
                        driver,
                        ref bowIn,
                        ref strIn,
                        drawnLocalNock,
                        out Vector3 moveVel);

                    Assert.That(Vector3.Dot(moveVel, dirCase.ExpectedWorldDirection), Is.EqualTo(ExpectedWalkSpeedMps).Within(0.01f));
                    Assert.IsTrue(shotOut.Shot.HasShot);

                    WeaponPipelineShotOutcome outcome = _pipeline.LaunchAndSimulateToScore(
                        in shotOut.Shot,
                        hasAssist: false,
                        arrowName: $"S8_TargetArrow_{dirCase.Name}");

                    Assert.IsTrue(outcome.HasImpact, $"{dirCase.Name}: 이동 중 발사 화살 표적 충돌 미발생");
                    Assert.AreEqual(ArrowSurfaceKind.Target, outcome.FirstImpact.SurfaceKind);
                    Assert.AreEqual(ArrowImpactOutcome.Embed, outcome.FirstImpact.Outcome);
                    Assert.IsTrue(outcome.WasRecordedInScoreSession);
                    Assert.AreEqual(ImpactKind.Stuck, outcome.RecordedScore.Kind);
                    Assert.Greater(outcome.RecordedScore.Points, 0);

                    float expectedDistance = Vector3.Distance(shotOut.Shot.TipPosition, outcome.FirstImpact.HitPoint);
                    Assert.That(outcome.RecordedScore.Distance, Is.EqualTo(expectedDistance).Within(0.01f));
                }
                finally
                {
                    driver.Dispose();
                }
            }

            Assert.AreEqual(4, _pipeline.ScoreSession.Shots);
            Assert.AreEqual(4, _pipeline.ScoreSession.Entries);
        }

        private ArrowShotResult FireStationaryBaseline(out Vector3 baselineTipLocalToRig)
        {
            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(personalMaxDrawCm: 55);
            try
            {
                driver.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    LocalBowOffset,
                    Quaternion.identity,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn);

                strIn.Position = LocalBowOffset + driver.Profile.GetLocalDrawnNockPosition(0.55f);
                strIn.HasExplicitArrowPose = false;
                for (int f = 0; f < 24; f++)
                {
                    driver.Step(bowIn, strIn, FixedDeltaTime, headPos: LocalHeadOffset);
                }

                strIn.GripValue = 0f;
                WeaponFrameOutput shotOut = driver.Step(bowIn, strIn, FixedDeltaTime, headPos: LocalHeadOffset);
                Assert.IsTrue(shotOut.Shot.HasShot, "정지 기준 발사 실패");
                baselineTipLocalToRig = shotOut.Shot.TipPosition;
                return shotOut.Shot;
            }
            finally
            {
                driver.Dispose();
            }
        }

        private static WeaponFrameOutput StepStickMovementAndWeapon(
            StickMotion motion,
            Vector2 stickInput,
            ref Vector3 rigPosition,
            PlayModeWeaponDriver driver,
            ref HandFrameInput bowIn,
            ref HandFrameInput strIn,
            Vector3 stringLocalOffset,
            out Vector3 frameMoveVelocity)
        {
            // §1.4 3단계: 스틱 이동을 놓기·발사보다 먼저 적용
            motion.Read(
                stickInput,
                Vector2.zero,
                stickPressed: false,
                forward: Vector3.forward,
                canWalk: true,
                canTeleport: false,
                smoothTurn: false,
                dt: FixedDeltaTime);

            rigPosition += motion.Translation;
            frameMoveVelocity = motion.Translation / FixedDeltaTime;

            bowIn.Position = rigPosition + LocalBowOffset;
            bowIn.Velocity = frameMoveVelocity;

            strIn.Position = rigPosition + stringLocalOffset;
            strIn.Velocity = frameMoveVelocity;
            if (strIn.HasExplicitArrowPose)
            {
                strIn.ArrowNockPosition = strIn.Position;
            }

            // §1.4 4~5단계: 이동 적용 후의 활·손 자세로 정렬·당김·발사
            return driver.Step(bowIn, strIn, FixedDeltaTime, headPos: rigPosition + LocalHeadOffset);
        }

        private static void StepStickMovementAndGrabArrow(
            StickMotion motion,
            Vector2 stickInput,
            ref Vector3 rigPosition,
            PlayModeWeaponDriver driver,
            ref HandFrameInput bowIn,
            ref HandFrameInput strIn,
            Vector3 quiverGrabLocalOffset,
            List<GrabCandidate> rightCands,
            int targetId)
        {
            motion.Read(
                stickInput,
                Vector2.zero,
                stickPressed: false,
                forward: Vector3.forward,
                canWalk: true,
                canTeleport: false,
                smoothTurn: false,
                dt: FixedDeltaTime);

            rigPosition += motion.Translation;
            Vector3 frameMoveVelocity = motion.Translation / FixedDeltaTime;

            bowIn.Position = rigPosition + LocalBowOffset;
            bowIn.Velocity = frameMoveVelocity;

            Vector3 grabWorldPos = rigPosition + quiverGrabLocalOffset;
            rightCands.Clear();
            rightCands.Add(new GrabCandidate(GrabCandidateKind.WornQuiverArrow, targetId, grabWorldPos, true));
            strIn.Position = grabWorldPos;
            strIn.Velocity = frameMoveVelocity;
            strIn.GrabCandidates = rightCands;

            driver.Step(bowIn, strIn, FixedDeltaTime, headPos: rigPosition + LocalHeadOffset);
        }

        private readonly struct MoveDirectionCase
        {
            public string Name { get; }
            public Vector2 StickInput { get; }
            public Vector3 ExpectedWorldDirection { get; }

            public MoveDirectionCase(string name, Vector2 stickInput, Vector3 expectedWorldDirection)
            {
                Name = name;
                StickInput = stickInput;
                ExpectedWorldDirection = expectedWorldDirection;
            }
        }
    }
}

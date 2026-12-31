using System;
using System.Collections;
using System.Collections.Generic;
using BowSimulator.Core;
using BowSimulator.Equipment;
using BowSimulator.Flight;
using BowSimulator.Gear;
using BowSimulator.Locomotion;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Core;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.D5
{
    /// <summary>
    /// 03 §3.5(R0-D5) · 04 §9 기준선 측정 PlayMode 시험.
    /// 첫 대여·재사용·강제 확장 × 정지·2m/s 4방향 × 5발 × 72/80/90/120Hz 목표,
    /// 자동군 + 수동 고정 간격 대조군 + 자동 실측 간격 재짝짓기 대조군을 실제 그래픽 렌더와 함께 측정한다.
    /// 기준선 위반은 덮거나 바꾸지 않고 원값과 별도 판정으로 보고한다.
    /// </summary>
    [TestFixture]
    public sealed class D5FirstMovementBaselinePlayModeTests
    {
        private static readonly int[] TargetRefreshRates = { 72, 80, 90, 120 };
        private static readonly D5PoolState[] PoolStates = { D5PoolState.FirstRent, D5PoolState.Reuse, D5PoolState.ForcedExpansion };
        private static readonly D5MotionState[] MotionStates =
        {
            D5MotionState.Stationary,
            D5MotionState.Forward,
            D5MotionState.Backward,
            D5MotionState.Left,
            D5MotionState.Right
        };

        private const int ShotsPerDirection = 5;
        private const int NoiseMeasurementFrames = 15;
        private const int PostReleaseObserveFrames = 3;
        private const float OneMillimeterMeters = 0.001f;
        private const float MinWalkAccelSeconds = 0.22f;
        private const int MinWalkAccelFrames = 16;
        private const float MinDecelSettleSeconds = 0.16f;
        private const int MinDecelSettleFrames = 12;
        private const int PostOriginSettleFrames = 4;
        private const float MinDrawHoldSeconds = 0.24f;
        private const int MinDrawHoldFrames = 6;
        private const float ExpectedWalkSpeedMps = 2.0f;
        private const float WalkSpeedToleranceMps = 0.05f;
        private const float WalkDirectionAngleToleranceDeg = 1.0f;
        private const float StationaryMaxDisplacementMeters = 1e-5f;
        private const float StationaryMaxSpeedMps = 1e-3f;

        // P1-1: 방향별 충분한 이동 여유와 전방(+Z) 무충돌 사격 공간을 확보한 시작 좌표 (WalkMin=(-17.5,-9.5), WalkMax=(15.5,52))
        private static readonly Vector3 StationaryOrigin = new Vector3(10.5f, 0f, 15.0f);
        private static readonly Vector3 ForwardOrigin = new Vector3(10.5f, 0f, 2.0f);
        private static readonly Vector3 BackwardOrigin = new Vector3(10.5f, 0f, 32.0f);
        private static readonly Vector3 LeftOrigin = new Vector3(13.0f, 0f, 38.0f);
        private static readonly Vector3 RightOrigin = new Vector3(-15.0f, 0f, 38.0f);

        private static readonly Pose HeadLocalPose = new Pose(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
        private static readonly Vector3 BowLocalPos = new Vector3(0f, 1.30f, 0.35f);
        private static readonly Vector3 RightRestLocalPos = new Vector3(0.30f, 1.15f, 0.05f);

        private int _savedVSyncCount;
        private int _savedTargetFrameRate;
        private Scene _previousScene;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savedVSyncCount = QualitySettings.vSyncCount;
            _savedTargetFrameRate = Application.targetFrameRate;
            _previousScene = SceneManager.GetActiveScene();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            RangeInput.D5TestInputOverride = null;
            GameManager.D5BeforeUpdate = null;
            GameManager.D5AfterUpdate = null;
            LongbowVisual.D5OnSetDraw = null;
            LongbowVisual.D5BeforePlayRelease = null;
            LongbowVisual.D5OnLateUpdate = null;
            ArrowFlightController.D5Observer = null;

            QualitySettings.vSyncCount = _savedVSyncCount;
            Application.targetFrameRate = _savedTargetFrameRate;

            if (_previousScene.IsValid() && _previousScene.isLoaded)
            {
                SceneManager.SetActiveScene(_previousScene);
            }

            yield return null;
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator D5_FullMatrix_AutoAndManualBaselineMeasurement()
        {
            Assert.AreNotEqual(GraphicsDeviceType.Null, SystemInfo.graphicsDeviceType,
                "D5 측정은 실제 그래픽 렌더러가 필요합니다 (-nographics 사용 불가).");

            var allShots = new List<D5ShotRecord>(1024);
            var archivedTimelines = new List<D5TimelineEvent>(32768);
            string renderProofSummary = string.Empty;
            float measuredNoiseFloor = 0f;
            int measuredNoiseSamples = 0;
            int totalRenderContexts = 0;
            int totalMainCameraSubs = 0;

            // 1) 정지 노이즈 바닥 및 실제 프레임버퍼 픽셀 렌더 검증
            yield return MeasureNoiseFloorAndRenderProof(
                (proof, noiseFloor, noiseSamples, ctxCount, camCount) =>
                {
                    renderProofSummary = proof;
                    measuredNoiseFloor = noiseFloor;
                    measuredNoiseSamples = noiseSamples;
                    totalRenderContexts += ctxCount;
                    totalMainCameraSubs += camCount;
                });

            Assert.Greater(measuredNoiseSamples, 0, "정지 노이즈 바닥 측정 중 Main Camera 렌더 제출이 0회입니다.");

            // 2) 전체 매트릭스: 4 Hz × 3 PoolState × (Auto + ManualFixed + ManualRepaired) × 5 MotionState × 5 Shots
            for (int h = 0; h < TargetRefreshRates.Length; h++)
            {
                int targetHz = TargetRefreshRates[h];
                for (int p = 0; p < PoolStates.Length; p++)
                {
                    D5PoolState poolState = PoolStates[p];

                    var replayByMotion = new Dictionary<D5MotionState, List<D5FrameReplaySample>>();
                    var autoBlockShots = new List<D5ShotRecord>(25);
                    var manualFixedBlockShots = new List<D5ShotRecord>(25);
                    var manualRepairedBlockShots = new List<D5ShotRecord>(25);

                    // (A) 자동군: 실제 GameManager.Update -> GameFlow.Tick(float) + 실제 ArrowFlightController.Update + 실제 렌더
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = targetHz;
                    yield return RunAutoBlock(
                        targetHz,
                        poolState,
                        measuredNoiseFloor,
                        autoBlockShots,
                        replayByMotion,
                        archivedTimelines,
                        (ctxCount, camCount) =>
                        {
                            totalRenderContexts += ctxCount;
                            totalMainCameraSubs += camCount;
                        });

                    // (B) 수동 대조군 (고정 간격 1/targetHz)
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = -1;
                    yield return RunManualFixedBlock(
                        targetHz,
                        poolState,
                        measuredNoiseFloor,
                        manualFixedBlockShots,
                        archivedTimelines,
                        (ctxCount, camCount) =>
                        {
                            totalRenderContexts += ctxCount;
                            totalMainCameraSubs += camCount;
                        });

                    // (C) 수동 대조군 (자동군 실측 간격 재짝짓기)
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = -1;
                    yield return RunManualRepairedBlock(
                        targetHz,
                        poolState,
                        measuredNoiseFloor,
                        replayByMotion,
                        manualRepairedBlockShots,
                        archivedTimelines,
                        (ctxCount, camCount) =>
                        {
                            totalRenderContexts += ctxCount;
                            totalMainCameraSubs += camCount;
                        });

                    ComputeStationaryComparisons(autoBlockShots);
                    ComputeStationaryComparisons(manualFixedBlockShots);
                    ComputeStationaryComparisons(manualRepairedBlockShots);
                    ComputeCrossGroupComparisons(targetHz, autoBlockShots, manualFixedBlockShots, manualRepairedBlockShots);
                    EvaluateBaselineJudgments(autoBlockShots);
                    EvaluateBaselineJudgments(manualFixedBlockShots);
                    EvaluateBaselineJudgments(manualRepairedBlockShots);

                    allShots.AddRange(autoBlockShots);
                    allShots.AddRange(manualFixedBlockShots);
                    allShots.AddRange(manualRepairedBlockShots);
                }
            }

            string outputDir = D5MeasurementReportWriter.ResolveOutputDirectory();
            D5MeasurementReportWriter.WriteAll(
                allShots,
                archivedTimelines,
                renderProofSummary,
                measuredNoiseFloor,
                measuredNoiseSamples,
                totalRenderContexts,
                totalMainCameraSubs,
                outputDir);

            // 측정 무결성 단언 (기준선 위반 자체는 덮지 않고 별도 판정으로 보고하되, 측정 누락/결함은 즉시 실패)
            int expectedPerGroup = TargetRefreshRates.Length * PoolStates.Length * MotionStates.Length * ShotsPerDirection;
            Assert.AreEqual(expectedPerGroup * 3, allShots.Count, "전체 매트릭스 측정 발수 불일치");
            Assert.Greater(totalMainCameraSubs, 0, "Main Camera 렌더 제출 0회");

            int autoExceed1mm = 0;
            int autoUnverified = 0;
            int autoFirstPhysF0 = 0;
            int autoFirstPhysF1 = 0;
            int autoFirstRenderF0 = 0;
            int autoFirstRenderF1 = 0;

            for (int i = 0; i < allShots.Count; i++)
            {
                D5ShotRecord s = allShots[i];
                AssertShotMotionAndNockedFMinus1Integrity(s);

                Assert.IsTrue(s.IsSampleSeqMatched, $"양손 표본 번호 불일치: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");
                Assert.AreEqual(1, s.GameManagerUpdateCountOnF, $"F 프레임 Tick/Update 횟수!=1: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");
                Assert.AreEqual(1, s.WeaponStepCountOnF, $"F 프레임 Step 횟수!=1: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");
                Assert.IsTrue(s.HasValidLongbowAnchors, $"장궁 앵커 관찰 실패: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");
                Assert.IsTrue(s.HasValidArrowAnchors, $"화살 앵커 관찰 실패: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");
                Assert.AreEqual("Observed", s.DisplayStatus, $"렌더 표시 미확인: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");
                Assert.AreEqual("Observed", s.InterpolationStatus, $"보간 미관측: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex} ({s.InterpolationStatus}, impacts={s.ImpactCountDuringCapture})");
                Assert.GreaterOrEqual(s.FirstPhysicsMoveFrameOffset, 0, $"최초 물리 이동 미관측: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");
                Assert.GreaterOrEqual(s.FirstInterpolatedMoveFrameOffset, 0, $"최초 보간 이동 미관측: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");
                Assert.GreaterOrEqual(s.FirstRenderSubmissionMoveFrameOffset, 0, $"최초 렌더 제출 이동 미관측: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");
                Assert.AreEqual(0, s.ImpactCountDuringCapture, $"관측 구간 조기 충돌 간섭: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");
                Assert.IsFalse(s.HasEndedBeforeInterpolation, $"보간 전 비행 종료: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");
                Assert.IsFalse(s.HasUnverifiedItem, $"미확인 항목 존재: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");

                Vector3 recomputedRef = s.NockWorldN + ((s.RestWorldR - s.NockWorldN).normalized * s.ArrowLengthL);
                Assert.Less(Vector3.Distance(s.IndependentReferenceTip, recomputedRef), 1e-5f,
                    $"독립 기준 촉 재검산 불일치: {s.Group}/{s.TargetHz}/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}");

                if (s.Group == D5RunGroup.Auto)
                {
                    if (s.HasExceeded1mmVsIndependentRef) autoExceed1mm++;
                    if (s.HasUnverifiedItem) autoUnverified++;
                    if (s.FirstPhysicsMoveFrameOffset == 0) autoFirstPhysF0++;
                    else if (s.FirstPhysicsMoveFrameOffset == 1) autoFirstPhysF1++;
                    if (s.FirstRenderSubmissionMoveFrameOffset == 0) autoFirstRenderF0++;
                    else if (s.FirstRenderSubmissionMoveFrameOffset == 1) autoFirstRenderF1++;
                }
            }

            TestContext.WriteLine(
                $"D5_BASELINE_DONE totalShots={allShots.Count} autoShots={expectedPerGroup} " +
                $"measuredSha={D5MeasurementReportWriter.ResolveMeasuredCommitSha()} parentSha={D5MeasurementReportWriter.ResolveParentCommitSha()} " +
                $"noiseFloorMm={measuredNoiseFloor * 1000f:F6} autoExceed1mm={autoExceed1mm} autoUnverified={autoUnverified} " +
                $"autoFirstPhys(F+0={autoFirstPhysF0},F+1={autoFirstPhysF1}) autoFirstRender(F+0={autoFirstRenderF0},F+1={autoFirstRenderF1}) " +
                $"renderContexts={totalRenderContexts} mainCamSubs={totalMainCameraSubs} outputDir={outputDir}");
        }

        private IEnumerator MeasureNoiseFloorAndRenderProof(Action<string, float, int, int, int> onComplete)
        {
            using var session = new D5SceneSession(isManual: false);
            yield return session.Open();

            // 정지 화살 1발을 카메라 전방 1.5m에 고정 배치
            Vector3 eyePos = session.MainCamera.transform.position;
            Vector3 arrowPos = eyePos + (session.MainCamera.transform.forward * 1.5f) - (Vector3.up * 0.1f);
            int stationaryId = session.Game.Arrows.SpawnEmbeddedArrowForTest(arrowPos, Quaternion.Euler(0f, 90f, 0f));
            Assert.IsTrue(session.Game.Arrows.TryGetArrowInstance(stationaryId, out _, out ArrowFlightController ctrl, out ArrowVisual visual));

            session.Recorder.BeginNoiseFloorMeasurement(ctrl, visual);
            for (int i = 0; i < NoiseMeasurementFrames; i++)
            {
                yield return null;
            }
            session.Recorder.EndNoiseFloorMeasurement();

            // 실제 그래픽 파이프라인 픽셀 렌더 증명 (카메라를 방해하지 않는 1회 오프스크린 RenderTexture 검증 + URP 콜백 확인)
            RenderTexture rt = new RenderTexture(128, 128, 24, RenderTextureFormat.ARGB32);
            Texture2D readback = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            RenderTexture prevTarget = session.MainCamera.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            int nonBlackPixels = 0;
            float meanLuma = 0f;
            try
            {
                session.MainCamera.targetTexture = rt;
                session.MainCamera.Render();
                RenderTexture.active = rt;
                readback.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
                readback.Apply(false);
                Color32[] pixels = readback.GetPixels32();
                double lumaSum = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 c = pixels[i];
                    if (c.r > 0 || c.g > 0 || c.b > 0)
                    {
                        nonBlackPixels++;
                    }
                    lumaSum += (0.299 * c.r + 0.587 * c.g + 0.114 * c.b) / 255.0;
                }
                meanLuma = (float)(lumaSum / pixels.Length);
            }
            finally
            {
                session.MainCamera.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                UnityEngine.Object.Destroy(readback);
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }

            Assert.Greater(nonBlackPixels, 0, "실제 그래픽 렌더 픽셀이 모두 0입니다.");

            string proof = $"RT 128x128 nonBlack={nonBlackPixels}/16384 meanLuma={meanLuma:F4} mainCamURPSubs={session.Recorder.TotalMainCameraSubmissions}";
            onComplete(
                proof,
                session.Recorder.StationaryNoiseFloorMeters,
                session.Recorder.NoiseSampleCount,
                session.Recorder.TotalRenderContextSubmissions,
                session.Recorder.TotalMainCameraSubmissions);

            yield return session.Close();
        }

        private IEnumerator RunAutoBlock(
            int targetHz,
            D5PoolState poolState,
            float noiseFloorMeters,
            List<D5ShotRecord> outputShots,
            Dictionary<D5MotionState, List<D5FrameReplaySample>> replayByMotion,
            List<D5TimelineEvent> archivedTimelines,
            Action<int, int> onRenderCounts)
        {
            using var session = new D5SceneSession(isManual: false);
            yield return session.Open();
            session.Recorder.SetStationaryNoiseFloor(noiseFloorMeters);

            var rentCounts = new Dictionary<int, int>();
            var returnedForReuseIds = new HashSet<int>();

            // 자동 모드 입력 공급기 상태
            D5FrameReplaySample nextBundle = CreateIdleBundle(Vector3.zero, Vector3.zero, 0f, 0f, Vector2.zero);
            session.InputAdapter.Configure(session.MainCamera.transform, () => nextBundle);

            // 초기 AlignOnce 및 0.1s 추적 확인 잠금 해제 대기
            Vector3 rackBowLocal = session.Tracking.InverseTransformPoint(session.Range.Rack.BowSocket.position);
            Vector3 rackQuiverLocal = session.Tracking.InverseTransformPoint(session.Range.Rack.QuiverSocket.position);
            nextBundle = CreateIdleBundle(rackBowLocal, rackQuiverLocal, 0f, 0f, Vector2.zero);
            int unlockGuard = 0;
            while (unlockGuard < 60)
            {
                yield return null;
                unlockGuard++;
                rackBowLocal = session.Tracking.InverseTransformPoint(session.Range.Rack.BowSocket.position);
                rackQuiverLocal = session.Tracking.InverseTransformPoint(session.Range.Rack.QuiverSocket.position);
                nextBundle = CreateIdleBundle(rackBowLocal, rackQuiverLocal, 0f, 0f, Vector2.zero);
                if (unlockGuard >= 3 &&
                    !session.Game.LastFrame.LeftHand.IsLocked &&
                    !session.Game.LastFrame.RightHand.IsLocked &&
                    session.Game.LastFrame.LeftHand.State == HandState.Empty &&
                    session.Game.LastFrame.RightHand.State == HandState.Empty)
                {
                    break;
                }
            }

            // 1) 거치대에서 활·화살통 집기 + 오른 허리에 화살통 장착 (실제 자동 루프)
            nextBundle = CreateIdleBundle(rackBowLocal, rackQuiverLocal, 1f, 1f, Vector2.zero);
            for (int f = 0; f < 10 && (session.Game.Gear.BowLocation != GearLocation.Held || session.Game.Gear.QuiverLocation != GearLocation.Held); f++)
            {
                yield return null;
            }
            Assert.AreEqual(GearLocation.Held, session.Game.Gear.BowLocation,
                $"자동군 활 쥐기 실패 (leftState={session.Game.LastFrame.LeftHand.State}, leftLocked={session.Game.LastFrame.LeftHand.IsLocked})");
            Assert.AreEqual(GearLocation.Held, session.Game.Gear.QuiverLocation,
                $"자동군 화살통 쥐기 실패 (rightState={session.Game.LastFrame.RightHand.State}, rightLocked={session.Game.LastFrame.RightHand.IsLocked})");

            Vector3 hipLocal = session.Tracking.InverseTransformPoint(session.Game.Slots.Center(BodySlots.Right));
            nextBundle = CreateIdleBundle(BowLocalPos, hipLocal, 1f, 1f, Vector2.zero);
            yield return null;
            yield return null;
            hipLocal = session.Tracking.InverseTransformPoint(session.Game.Slots.Center(BodySlots.Right));
            nextBundle = CreateIdleBundle(BowLocalPos, hipLocal, 1f, 0f, Vector2.zero);
            for (int f = 0; f < 15 && session.Game.Gear.QuiverLocation != GearLocation.Mounted; f++)
            {
                yield return null;
            }
            Assert.AreEqual(GearLocation.Mounted, session.Game.Gear.QuiverLocation, "자동군 화살통 장착 실패");

            // 각 방향 블록 실행
            for (int m = 0; m < MotionStates.Length; m++)
            {
                D5MotionState motion = MotionStates[m];
                Vector2 stickDir = MotionToStick(motion);
                Vector3 blockOrigin = GetOriginForMotion(motion);

                // 직전 블록의 스틱 입력이 남지 않도록 즉시 중립화 후 완전 정지 감속
                nextBundle = CreateIdleBundle(BowLocalPos, RightRestLocalPos, 1f, 0f, Vector2.zero);

                // 풀 상태 사전 조건 구성 (FirstRent / Reuse / ForcedExpansion)
                if (poolState == D5PoolState.Reuse)
                {
                    yield return PrepareAutoReuseArrows(session, ShotsPerDirection + 2, rentCounts, returnedForReuseIds);
                }
                else if (poolState == D5PoolState.ForcedExpansion)
                {
                    yield return PrepareForcedExpansionPool(session, isManual: false);
                }

                // 이전 이동 속도를 완전히 0으로 감속 (>= 0.16s, >= 12프레임)
                float decelElapsed = 0f;
                int decelFrames = 0;
                while (decelFrames < MinDecelSettleFrames || decelElapsed < MinDecelSettleSeconds)
                {
                    yield return null;
                    decelFrames++;
                    decelElapsed += Time.unscaledDeltaTime;
                }

                // 방향별 개방 구역으로 초기 위치 정렬 (블록 시작 전 1회만; 블록 중 이동은 100% StickMotion)
                session.Rig.transform.SetPositionAndRotation(blockOrigin, Quaternion.identity);
                Physics.SyncTransforms();
                session.Weapon.Session.ResetHandOrigins();

                // 위치 정렬 후 활 보간 안정화 (스틱 0)
                for (int f = 0; f < PostOriginSettleFrames; f++)
                {
                    yield return null;
                }

                // 리플레이 기록 시작 (ManualRepaired 간격 재짝짓기용)
                session.InputAdapter.ClearReplayBuffer();
                session.InputAdapter.IsRecordingReplay = true;

                // 가속 단계 (정지는 8프레임 유지, 이동은 2.0m/s 도달까지 >= 0.22s & >= 16프레임)
                float accelElapsed = 0f;
                int accelFrames = 0;
                int targetAccelFrames = motion == D5MotionState.Stationary ? 8 : MinWalkAccelFrames;
                float targetAccelSeconds = motion == D5MotionState.Stationary ? 0f : MinWalkAccelSeconds;

                nextBundle = CreateIdleBundle(BowLocalPos, RightRestLocalPos, 1f, 0f, stickDir);
                while (accelFrames < targetAccelFrames || accelElapsed < targetAccelSeconds)
                {
                    yield return null;
                    accelFrames++;
                    accelElapsed += Time.unscaledDeltaTime;
                }

                Vector3 restingNockLocal = BowLocalPos + session.Weapon.Session.Profile.GetLocalRestingNockPosition();
                Vector3 drawnNockLocal = restingNockLocal + new Vector3(0f, -0.008f, -0.55f);

                for (int shotIdx = 0; shotIdx < ShotsPerDirection; shotIdx++)
                {
                    // (1) 허리 화살통에서 화살 꺼내기
                    Vector3 currentHipLocal = session.Tracking.InverseTransformPoint(session.Game.Slots.Center(BodySlots.Right));
                    nextBundle = CreateIdleBundle(BowLocalPos, currentHipLocal, 1f, 0f, stickDir);
                    yield return null;
                    if (poolState == D5PoolState.ForcedExpansion)
                    {
                        EnsureZeroPoolAvailable(session);
                    }
                    int poolCapBefore = session.Game.Arrows.PoolCapacity;
                    int poolAvailBefore = session.Game.Arrows.PooledAvailableCount;
                    nextBundle = CreateIdleBundle(BowLocalPos, currentHipLocal, 1f, 1f, stickDir);
                    int guard = 0;
                    while (session.Game.Arrows.GetHeldArrowId(HandSide.Right) <= 0 && guard < 20)
                    {
                        yield return null;
                        guard++;
                    }
                    int heldArrowId = session.Game.Arrows.GetHeldArrowId(HandSide.Right);
                    Assert.Greater(heldArrowId, 0, $"자동군 화살 꺼내기 실패 ({targetHz}Hz/{poolState}/{motion}/#{shotIdx + 1})");

                    int poolCapAfter = session.Game.Arrows.PoolCapacity;
                    Assert.IsTrue(session.Game.Arrows.TryGetArrowInstance(heldArrowId, out Transform arrowRoot, out ArrowFlightController arrowCtrl, out ArrowVisual arrowVisual));
                    int arrowInstId = arrowCtrl.GetInstanceID();
                    rentCounts.TryGetValue(arrowInstId, out int prevRents);
                    int currentRentCount = prevRents + 1;
                    rentCounts[arrowInstId] = currentRentCount;
                    bool isForcedExpansion = poolCapAfter > poolCapBefore;

                    VerifyPoolStateExpectation(poolState, poolCapBefore, poolCapAfter, poolAvailBefore, currentRentCount, returnedForReuseIds.Contains(arrowInstId),
                        $"Auto/{targetHz}Hz/{poolState}/{motion}/#{shotIdx + 1}");

                    session.Recorder.BindTrackedArrow(arrowCtrl, arrowVisual);

                    // (2) 오늬에 걸기
                    nextBundle = CreateIdleBundle(BowLocalPos, restingNockLocal, 1f, 1f, stickDir);
                    guard = 0;
                    while (!session.Game.LastFrame.Weapon.HasArrowNocked && guard < 20)
                    {
                        yield return null;
                        guard++;
                    }
                    Assert.IsTrue(session.Game.LastFrame.Weapon.HasArrowNocked,
                        $"자동군 화살 걸기 실패 ({targetHz}Hz/{poolState}/{motion}/#{shotIdx + 1})");

                    // (3) 55cm 만작 당김 및 정렬 안정화
                    nextBundle = CreateIdleBundle(BowLocalPos, drawnNockLocal, 1f, 1f, stickDir);
                    float drawElapsed = 0f;
                    int drawFrames = 0;
                    while ((drawFrames < MinDrawHoldFrames || drawElapsed < MinDrawHoldSeconds || session.Game.LastFrame.Weapon.IsAligning) && drawFrames < 60)
                    {
                        yield return null;
                        drawFrames++;
                        drawElapsed += Time.unscaledDeltaTime;
                    }

                    // 발사 전 실제 화살 축·스케일로부터 독립 길이 L 측정 (§9.1)
                    bool hasValidArrowAnchors = D5LongbowReferenceAdapter.MeasureArrowLengthBeforeLaunch(
                        arrowVisual,
                        arrowRoot,
                        out float arrowLengthL,
                        out float arrowScaledLengthL,
                        out float arrowAxisAngleDeg);

                    // (4) 프레임 F: 놓기 & 발사!
                    WeaponFrameOutput preRelease = session.Game.LastFrame;
                    session.Recorder.BeginShotCapture();
                    nextBundle = CreateIdleBundle(BowLocalPos, drawnNockLocal, 1f, 0f, stickDir, isReleaseFrame: true, shotNum: shotIdx + 1);
                    yield return null;

                    WeaponFrameOutput postRelease = session.Game.LastFrame;
                    Assert.IsTrue(postRelease.Shot.HasShot,
                        $"자동군 F 발사 실패 ({targetHz}Hz/{poolState}/{motion}/#{shotIdx + 1}) " +
                        $"PRE[nocked={preRelease.Weapon.HasArrowNocked},draw={preRelease.Weapon.DrawRatio:F3},align={preRelease.Weapon.IsAligning},wall={preRelease.Weapon.IsWallBlocked},lock={preRelease.Weapon.IsSafetyLocked},L={preRelease.LeftHand.State},R={preRelease.RightHand.State}] " +
                        $"POST[nocked={postRelease.Weapon.HasArrowNocked},draw={postRelease.Weapon.DrawRatio:F3},cancel={postRelease.Events.HasAimCancelled},drop={postRelease.Events.HasDroppedArrow},wall={postRelease.Weapon.IsWallBlocked},lock={postRelease.Weapon.IsSafetyLocked},L={postRelease.LeftHand.State},R={postRelease.RightHand.State},readL={session.InputAdapter.LeftReadCountOnFrame},readR={session.InputAdapter.RightReadCountOnFrame},dt={Time.unscaledDeltaTime:F4}]");

                    // (5) F+1, F+2, F+3 후속 프레임 관찰 (실제 자동 Update + 실제 렌더)
                    nextBundle = CreateIdleBundle(BowLocalPos, drawnNockLocal, 1f, 0f, stickDir);
                    for (int post = 0; post < PostReleaseObserveFrames; post++)
                    {
                        yield return null;
                    }

                    var shotRecord = new D5ShotRecord
                    {
                        Group = D5RunGroup.Auto,
                        TargetHz = targetHz,
                        PoolState = poolState,
                        MotionState = motion,
                        ShotIndex = shotIdx + 1,
                        ArrowObjectName = arrowCtrl.gameObject.name,
                        ArrowInstanceId = arrowInstId,
                        PoolCapacityBefore = poolCapBefore,
                        PoolCapacityAfter = poolCapAfter,
                        PoolAvailableBefore = poolAvailBefore,
                        RentCountForInstance = currentRentCount,
                        IsForcedExpansion = isForcedExpansion
                    };

                    session.Recorder.PopulateShotRecord(shotRecord, arrowLengthL, arrowScaledLengthL, arrowAxisAngleDeg, hasValidArrowAnchors);
                    shotRecord.StationaryNoiseFloorMeters = noiseFloorMeters;
                    shotRecord.MovementDetectionThresholdMeters = Mathf.Max(noiseFloorMeters * 2f, 1e-6f);
                    session.Recorder.EndShotCapture(
                        shouldArchiveTimeline: true,
                        archiveTag: $"Auto|{targetHz}Hz|{poolState}|{motion}|Shot{shotIdx + 1}");

                    // P1-1 / P1-2: 매 발 즉시 단언 (미달 시 즉시 실패)
                    AssertShotMotionAndNockedFMinus1Integrity(shotRecord);

                    outputShots.Add(shotRecord);
                }

                session.InputAdapter.IsRecordingReplay = false;
                replayByMotion[motion] = new List<D5FrameReplaySample>(session.InputAdapter.RecordedFrames);
            }

            archivedTimelines.AddRange(session.Recorder.ArchivedTimelines);
            onRenderCounts(session.Recorder.TotalRenderContextSubmissions, session.Recorder.TotalMainCameraSubmissions);
            yield return session.Close();
        }

        private IEnumerator RunManualFixedBlock(
            int targetHz,
            D5PoolState poolState,
            float noiseFloorMeters,
            List<D5ShotRecord> outputShots,
            List<D5TimelineEvent> archivedTimelines,
            Action<int, int> onRenderCounts)
        {
            using var session = new D5SceneSession(isManual: true);
            yield return session.Open();
            session.Recorder.SetStationaryNoiseFloor(noiseFloorMeters);

            float fixedDt = 1f / targetHz;
            double manualNow = 10.0;
            int logicalFrame = 0;
            int seqId = 0;
            var rentCounts = new Dictionary<int, int>();
            var returnedForReuseIds = new HashSet<int>();

            // 1) 거치대에서 활·화살통 집기 + 오른 허리에 장착 (수동 Tick, 초기 0.1s 추적 잠금 해제 포함)
            Vector3 rackBowLocal = session.Tracking.InverseTransformPoint(session.Range.Rack.BowSocket.position);
            Vector3 rackQuiverLocal = session.Tracking.InverseTransformPoint(session.Range.Rack.QuiverSocket.position);
            for (int f = 0; f < 25; f++)
            {
                StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                    CreateIdleBundle(rackBowLocal, rackQuiverLocal, 0f, 0f, Vector2.zero), shouldStepFlightBeforeTick: false);
                if (f >= 2 && !session.Game.LastFrame.LeftHand.IsLocked && !session.Game.LastFrame.RightHand.IsLocked)
                {
                    break;
                }
            }
            for (int f = 0; f < 10 && (session.Game.Gear.BowLocation != GearLocation.Held || session.Game.Gear.QuiverLocation != GearLocation.Held); f++)
            {
                StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                    CreateIdleBundle(rackBowLocal, rackQuiverLocal, 1f, 1f, Vector2.zero), shouldStepFlightBeforeTick: false);
            }
            Assert.AreEqual(GearLocation.Held, session.Game.Gear.BowLocation, "수동 고정군 활 쥐기 실패");
            Assert.AreEqual(GearLocation.Held, session.Game.Gear.QuiverLocation, "수동 고정군 화살통 쥐기 실패");

            Vector3 hipLocal = session.Tracking.InverseTransformPoint(session.Game.Slots.Center(BodySlots.Right));
            for (int f = 0; f < 3; f++)
            {
                StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                    CreateIdleBundle(BowLocalPos, hipLocal, 1f, 1f, Vector2.zero), shouldStepFlightBeforeTick: false);
            }
            for (int f = 0; f < 15 && session.Game.Gear.QuiverLocation != GearLocation.Mounted; f++)
            {
                StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                    CreateIdleBundle(BowLocalPos, hipLocal, 1f, 0f, Vector2.zero), shouldStepFlightBeforeTick: false);
            }
            Assert.AreEqual(GearLocation.Mounted, session.Game.Gear.QuiverLocation, "수동 고정군 화살통 장착 실패");

            Vector3 restingNockLocal = BowLocalPos + session.Weapon.Session.Profile.GetLocalRestingNockPosition();
            Vector3 drawnNockLocal = restingNockLocal + new Vector3(0f, -0.008f, -0.55f);

            int decelFrames = Mathf.Max(MinDecelSettleFrames, Mathf.CeilToInt(MinDecelSettleSeconds * targetHz));

            for (int m = 0; m < MotionStates.Length; m++)
            {
                D5MotionState motion = MotionStates[m];
                Vector2 stickDir = MotionToStick(motion);
                Vector3 blockOrigin = GetOriginForMotion(motion);

                if (poolState == D5PoolState.Reuse)
                {
                    PrepareManualReuseArrows(session, ShotsPerDirection + 2, rentCounts, returnedForReuseIds);
                }
                else if (poolState == D5PoolState.ForcedExpansion)
                {
                    yield return PrepareForcedExpansionPool(session, isManual: true);
                }

                for (int f = 0; f < decelFrames; f++)
                {
                    StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                        CreateIdleBundle(BowLocalPos, RightRestLocalPos, 1f, 0f, Vector2.zero), shouldStepFlightBeforeTick: true);
                }

                session.Rig.transform.SetPositionAndRotation(blockOrigin, Quaternion.identity);
                Physics.SyncTransforms();
                session.Weapon.Session.ResetHandOrigins();

                for (int f = 0; f < PostOriginSettleFrames; f++)
                {
                    StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                        CreateIdleBundle(BowLocalPos, RightRestLocalPos, 1f, 0f, Vector2.zero), shouldStepFlightBeforeTick: true);
                }

                int accelFrames = motion == D5MotionState.Stationary
                    ? 8
                    : Mathf.Max(MinWalkAccelFrames, Mathf.CeilToInt(MinWalkAccelSeconds * targetHz));
                for (int f = 0; f < accelFrames; f++)
                {
                    StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                        CreateIdleBundle(BowLocalPos, RightRestLocalPos, 1f, 0f, stickDir), shouldStepFlightBeforeTick: true);
                }

                for (int shotIdx = 0; shotIdx < ShotsPerDirection; shotIdx++)
                {
                    Vector3 currentHipLocal = session.Tracking.InverseTransformPoint(session.Game.Slots.Center(BodySlots.Right));
                    StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                        CreateIdleBundle(BowLocalPos, currentHipLocal, 1f, 0f, stickDir), shouldStepFlightBeforeTick: true);
                    int poolCapBefore = session.Game.Arrows.PoolCapacity;
                    int poolAvailBefore = session.Game.Arrows.PooledAvailableCount;
                    int guard = 0;
                    while (session.Game.Arrows.GetHeldArrowId(HandSide.Right) <= 0 && guard < 20)
                    {
                        session.Game.Arrows.StepSimulation(fixedDt);
                        if (poolState == D5PoolState.ForcedExpansion)
                        {
                            EnsureZeroPoolAvailable(session);
                        }
                        poolCapBefore = session.Game.Arrows.PoolCapacity;
                        poolAvailBefore = session.Game.Arrows.PooledAvailableCount;
                        StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                            CreateIdleBundle(BowLocalPos, currentHipLocal, 1f, 1f, stickDir), shouldStepFlightBeforeTick: false);
                        guard++;
                    }
                    int heldArrowId = session.Game.Arrows.GetHeldArrowId(HandSide.Right);
                    Assert.Greater(heldArrowId, 0, $"수동 고정군 화살 꺼내기 실패 ({targetHz}Hz/{poolState}/{motion}/#{shotIdx + 1})");

                    int poolCapAfter = session.Game.Arrows.PoolCapacity;
                    Assert.IsTrue(session.Game.Arrows.TryGetArrowInstance(heldArrowId, out Transform arrowRoot, out ArrowFlightController arrowCtrl, out ArrowVisual arrowVisual));
                    int arrowInstId = arrowCtrl.GetInstanceID();
                    rentCounts.TryGetValue(arrowInstId, out int prevRents);
                    int currentRentCount = prevRents + 1;
                    rentCounts[arrowInstId] = currentRentCount;
                    bool isForcedExpansion = poolCapAfter > poolCapBefore;

                    VerifyPoolStateExpectation(poolState, poolCapBefore, poolCapAfter, poolAvailBefore, currentRentCount, returnedForReuseIds.Contains(arrowInstId),
                        $"ManualFixed/{targetHz}Hz/{poolState}/{motion}/#{shotIdx + 1}");

                    session.Recorder.BindTrackedArrow(arrowCtrl, arrowVisual);

                    guard = 0;
                    while (!session.Game.LastFrame.Weapon.HasArrowNocked && guard < 20)
                    {
                        StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                            CreateIdleBundle(BowLocalPos, restingNockLocal, 1f, 1f, stickDir), shouldStepFlightBeforeTick: true);
                        guard++;
                    }
                    Assert.IsTrue(session.Game.LastFrame.Weapon.HasArrowNocked);

                    int drawHoldFrames = Mathf.Max(MinDrawHoldFrames, Mathf.CeilToInt(MinDrawHoldSeconds * targetHz));
                    for (int f = 0; f < drawHoldFrames || session.Game.LastFrame.Weapon.IsAligning; f++)
                    {
                        if (f > 60) break;
                        StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                            CreateIdleBundle(BowLocalPos, drawnNockLocal, 1f, 1f, stickDir), shouldStepFlightBeforeTick: true);
                    }

                    bool hasValidArrowAnchors = D5LongbowReferenceAdapter.MeasureArrowLengthBeforeLaunch(
                        arrowVisual, arrowRoot, out float arrowLengthL, out float arrowScaledLengthL, out float arrowAxisAngleDeg);

                    // 프레임 F 발사 + 실제 카메라 렌더 1회
                    session.Recorder.BeginShotCapture();
                    session.Recorder.SetManualReleaseDeltaTimes(fixedDt, fixedDt, seqId + 1);
                    WeaponFrameOutput releaseOutput = StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                        CreateIdleBundle(BowLocalPos, drawnNockLocal, 1f, 0f, stickDir), shouldStepFlightBeforeTick: true);
                    Assert.IsTrue(releaseOutput.Shot.HasShot, $"수동 고정군 F 발사 실패 ({targetHz}Hz/{poolState}/{motion}/#{shotIdx + 1})");
                    yield return null; // F 프레임 실제 URP 카메라 렌더 제출

                    // F+1, F+2, F+3 (매 프레임 StepSimulation + Tick + 실제 URP 카메라 렌더)
                    for (int post = 0; post < PostReleaseObserveFrames; post++)
                    {
                        StepManual(session, ref logicalFrame, ref seqId, ref manualNow, fixedDt, fixedDt,
                            CreateIdleBundle(BowLocalPos, drawnNockLocal, 1f, 0f, stickDir), shouldStepFlightBeforeTick: true);
                        yield return null;
                    }

                    var shotRecord = new D5ShotRecord
                    {
                        Group = D5RunGroup.ManualFixed,
                        TargetHz = targetHz,
                        PoolState = poolState,
                        MotionState = motion,
                        ShotIndex = shotIdx + 1,
                        ArrowObjectName = arrowCtrl.gameObject.name,
                        ArrowInstanceId = arrowInstId,
                        PoolCapacityBefore = poolCapBefore,
                        PoolCapacityAfter = poolCapAfter,
                        PoolAvailableBefore = poolAvailBefore,
                        RentCountForInstance = currentRentCount,
                        IsForcedExpansion = isForcedExpansion
                    };

                    session.Recorder.PopulateShotRecord(shotRecord, arrowLengthL, arrowScaledLengthL, arrowAxisAngleDeg, hasValidArrowAnchors);
                    shotRecord.StationaryNoiseFloorMeters = noiseFloorMeters;
                    shotRecord.MovementDetectionThresholdMeters = Mathf.Max(noiseFloorMeters * 2f, 1e-6f);
                    session.Recorder.EndShotCapture(
                        shouldArchiveTimeline: true,
                        archiveTag: $"ManualFixed|{targetHz}Hz|{poolState}|{motion}|Shot{shotIdx + 1}");

                    // P1-1 / P1-2: 매 발 즉시 단언 (미달 시 즉시 실패)
                    AssertShotMotionAndNockedFMinus1Integrity(shotRecord);

                    outputShots.Add(shotRecord);
                }
            }

            archivedTimelines.AddRange(session.Recorder.ArchivedTimelines);
            onRenderCounts(session.Recorder.TotalRenderContextSubmissions, session.Recorder.TotalMainCameraSubmissions);
            yield return session.Close();
        }

        private IEnumerator RunManualRepairedBlock(
            int targetHz,
            D5PoolState poolState,
            float noiseFloorMeters,
            Dictionary<D5MotionState, List<D5FrameReplaySample>> replayByMotion,
            List<D5ShotRecord> outputShots,
            List<D5TimelineEvent> archivedTimelines,
            Action<int, int> onRenderCounts)
        {
            using var session = new D5SceneSession(isManual: true);
            yield return session.Open();
            session.Recorder.SetStationaryNoiseFloor(noiseFloorMeters);

            float setupDt = 1f / targetHz;
            double manualNow = 10.0;
            int logicalFrame = 0;
            int seqId = 0;
            var rentCounts = new Dictionary<int, int>();
            var returnedForReuseIds = new HashSet<int>();

            // 1) 거치대에서 활·화살통 집기 + 오른 허리에 장착 (초기 0.1s 추적 잠금 해제 포함)
            Vector3 rackBowLocal = session.Tracking.InverseTransformPoint(session.Range.Rack.BowSocket.position);
            Vector3 rackQuiverLocal = session.Tracking.InverseTransformPoint(session.Range.Rack.QuiverSocket.position);
            for (int f = 0; f < 25; f++)
            {
                StepManual(session, ref logicalFrame, ref seqId, ref manualNow, setupDt, setupDt,
                    CreateIdleBundle(rackBowLocal, rackQuiverLocal, 0f, 0f, Vector2.zero), shouldStepFlightBeforeTick: false);
                if (f >= 2 && !session.Game.LastFrame.LeftHand.IsLocked && !session.Game.LastFrame.RightHand.IsLocked)
                {
                    break;
                }
            }
            for (int f = 0; f < 10 && (session.Game.Gear.BowLocation != GearLocation.Held || session.Game.Gear.QuiverLocation != GearLocation.Held); f++)
            {
                StepManual(session, ref logicalFrame, ref seqId, ref manualNow, setupDt, setupDt,
                    CreateIdleBundle(rackBowLocal, rackQuiverLocal, 1f, 1f, Vector2.zero), shouldStepFlightBeforeTick: false);
            }
            Assert.AreEqual(GearLocation.Held, session.Game.Gear.BowLocation, "수동 재짝짓기군 활 쥐기 실패");
            Assert.AreEqual(GearLocation.Held, session.Game.Gear.QuiverLocation, "수동 재짝짓기군 화살통 쥐기 실패");
            Vector3 hipLocal = session.Tracking.InverseTransformPoint(session.Game.Slots.Center(BodySlots.Right));
            for (int f = 0; f < 3; f++)
            {
                StepManual(session, ref logicalFrame, ref seqId, ref manualNow, setupDt, setupDt,
                    CreateIdleBundle(BowLocalPos, hipLocal, 1f, 1f, Vector2.zero), shouldStepFlightBeforeTick: false);
            }
            for (int f = 0; f < 15 && session.Game.Gear.QuiverLocation != GearLocation.Mounted; f++)
            {
                StepManual(session, ref logicalFrame, ref seqId, ref manualNow, setupDt, setupDt,
                    CreateIdleBundle(BowLocalPos, hipLocal, 1f, 0f, Vector2.zero), shouldStepFlightBeforeTick: false);
            }
            Assert.AreEqual(GearLocation.Mounted, session.Game.Gear.QuiverLocation, "수동 재짝짓기군 화살통 장착 실패");

            int decelFrames = Mathf.Max(MinDecelSettleFrames, Mathf.CeilToInt(MinDecelSettleSeconds * targetHz));

            // 2) Auto가 기록한 정확한 프레임별 (LeftHand, RightHand, HeadLocalPose, UnscaledDeltaTime, DeltaTime) 재짝짓기 재생!
            for (int m = 0; m < MotionStates.Length; m++)
            {
                D5MotionState motion = MotionStates[m];
                List<D5FrameReplaySample> recorded = replayByMotion[motion];
                Vector3 blockOrigin = GetOriginForMotion(motion);

                if (poolState == D5PoolState.Reuse)
                {
                    PrepareManualReuseArrows(session, ShotsPerDirection + 2, rentCounts, returnedForReuseIds);
                }
                else if (poolState == D5PoolState.ForcedExpansion)
                {
                    yield return PrepareForcedExpansionPool(session, isManual: true);
                }

                for (int f = 0; f < decelFrames; f++)
                {
                    StepManual(session, ref logicalFrame, ref seqId, ref manualNow, setupDt, setupDt,
                        CreateIdleBundle(BowLocalPos, RightRestLocalPos, 1f, 0f, Vector2.zero), shouldStepFlightBeforeTick: true);
                }

                session.Rig.transform.SetPositionAndRotation(blockOrigin, Quaternion.identity);
                Physics.SyncTransforms();
                session.Weapon.Session.ResetHandOrigins();

                for (int f = 0; f < PostOriginSettleFrames; f++)
                {
                    StepManual(session, ref logicalFrame, ref seqId, ref manualNow, setupDt, setupDt,
                        CreateIdleBundle(BowLocalPos, RightRestLocalPos, 1f, 0f, Vector2.zero), shouldStepFlightBeforeTick: true);
                }

                int shotNumberObserved = 0;
                int prevHeldArrowId = 0;
                int poolCapBeforeGrab = session.Game.Arrows.PoolCapacity;
                int poolAvailBeforeGrab = session.Game.Arrows.PooledAvailableCount;
                int activeShotCapBefore = 0;
                int activeShotCapAfter = 0;
                int activeShotAvailBefore = 0;
                int activeShotRentCount = 0;
                bool isActiveShotForcedExpansion = false;
                ArrowFlightController trackedCtrl = null;
                ArrowVisual trackedVisual = null;
                Transform trackedRoot = null;
                float arrowLengthL = 0f;
                float arrowScaledLengthL = 0f;
                float arrowAxisAngleDeg = 0f;
                bool hasValidArrowAnchors = false;
                bool isCapturingPost = false;
                int postFramesRemaining = 0;

                for (int i = 0; i < recorded.Count; i++)
                {
                    D5FrameReplaySample sample = recorded[i];
                    float tickDt = Mathf.Max(1e-5f, sample.UnscaledDeltaTime);
                    float stepDt = Mathf.Max(1e-5f, sample.DeltaTime);

                    bool shouldStepBeforeTick = true;
                    if (prevHeldArrowId <= 0 && poolState == D5PoolState.ForcedExpansion && sample.RightHand.Grip >= 0.5f && !session.Game.LastFrame.Weapon.HasArrowNocked)
                    {
                        session.Game.Arrows.StepSimulation(stepDt);
                        EnsureZeroPoolAvailable(session);
                        shouldStepBeforeTick = false;
                    }

                    if (prevHeldArrowId <= 0)
                    {
                        poolCapBeforeGrab = session.Game.Arrows.PoolCapacity;
                        poolAvailBeforeGrab = session.Game.Arrows.PooledAvailableCount;
                    }

                    bool isNextRelease = sample.IsReleaseFrame;
                    if (isNextRelease && trackedCtrl != null)
                    {
                        hasValidArrowAnchors = D5LongbowReferenceAdapter.MeasureArrowLengthBeforeLaunch(
                            trackedVisual, trackedRoot, out arrowLengthL, out arrowScaledLengthL, out arrowAxisAngleDeg);
                        session.Recorder.BeginShotCapture();
                        session.Recorder.SetManualReleaseDeltaTimes(tickDt, stepDt, sample.SampleSeqId);
                    }

                    WeaponFrameOutput output = StepManual(session, ref logicalFrame, ref seqId, ref manualNow, tickDt, stepDt, sample, shouldStepFlightBeforeTick: shouldStepBeforeTick);

                    int currentHeld = session.Game.Arrows.GetHeldArrowId(HandSide.Right);
                    if (prevHeldArrowId <= 0 && currentHeld > 0)
                    {
                        int capAfter = session.Game.Arrows.PoolCapacity;
                        Assert.IsTrue(session.Game.Arrows.TryGetArrowInstance(currentHeld, out trackedRoot, out trackedCtrl, out trackedVisual));
                        int instId = trackedCtrl.GetInstanceID();
                        rentCounts.TryGetValue(instId, out int prevRents);
                        activeShotRentCount = prevRents + 1;
                        rentCounts[instId] = activeShotRentCount;
                        activeShotCapBefore = poolCapBeforeGrab;
                        activeShotCapAfter = capAfter;
                        activeShotAvailBefore = poolAvailBeforeGrab;
                        isActiveShotForcedExpansion = capAfter > poolCapBeforeGrab;
                        session.Recorder.BindTrackedArrow(trackedCtrl, trackedVisual);
                    }
                    prevHeldArrowId = currentHeld;

                    if (output.Shot.HasShot)
                    {
                        shotNumberObserved++;
                        yield return null; // F 프레임 실제 URP 카메라 렌더
                        isCapturingPost = true;
                        postFramesRemaining = PostReleaseObserveFrames;
                    }
                    else if (isCapturingPost)
                    {
                        yield return null; // F+1, F+2, F+3 매 프레임 실제 URP 카메라 렌더

                        postFramesRemaining--;
                        if (postFramesRemaining <= 0)
                        {
                            isCapturingPost = false;
                            var shotRecord = new D5ShotRecord
                            {
                                Group = D5RunGroup.ManualRepaired,
                                TargetHz = targetHz,
                                PoolState = poolState,
                                MotionState = motion,
                                ShotIndex = shotNumberObserved,
                                ArrowObjectName = trackedCtrl != null ? trackedCtrl.gameObject.name : string.Empty,
                                ArrowInstanceId = trackedCtrl != null ? trackedCtrl.GetInstanceID() : 0,
                                PoolCapacityBefore = activeShotCapBefore,
                                PoolCapacityAfter = activeShotCapAfter,
                                PoolAvailableBefore = activeShotAvailBefore,
                                RentCountForInstance = activeShotRentCount,
                                IsForcedExpansion = isActiveShotForcedExpansion
                            };

                            session.Recorder.PopulateShotRecord(shotRecord, arrowLengthL, arrowScaledLengthL, arrowAxisAngleDeg, hasValidArrowAnchors);
                            shotRecord.StationaryNoiseFloorMeters = noiseFloorMeters;
                            shotRecord.MovementDetectionThresholdMeters = Mathf.Max(noiseFloorMeters * 2f, 1e-6f);
                            session.Recorder.EndShotCapture(
                                shouldArchiveTimeline: true,
                                archiveTag: $"ManualRepaired|{targetHz}Hz|{poolState}|{motion}|Shot{shotNumberObserved}");

                            // P1-1 / P1-2: 매 발 즉시 단언 (미달 시 즉시 실패)
                            AssertShotMotionAndNockedFMinus1Integrity(shotRecord);

                            outputShots.Add(shotRecord);
                            trackedCtrl = null;
                            trackedVisual = null;
                            trackedRoot = null;
                        }
                    }
                }

                Assert.AreEqual(ShotsPerDirection, shotNumberObserved,
                    $"간격 재짝짓기 대조군 발사 수 불일치 ({targetHz}Hz/{poolState}/{motion})");
            }

            archivedTimelines.AddRange(session.Recorder.ArchivedTimelines);
            onRenderCounts(session.Recorder.TotalRenderContextSubmissions, session.Recorder.TotalMainCameraSubmissions);
            yield return session.Close();
        }

        private static void AssertShotMotionAndNockedFMinus1Integrity(D5ShotRecord s)
        {
            string tag = $"{s.Group}/{s.TargetHz}Hz/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}";

            // P1-1: F 직전(F-1) 및 F 실제 변위·dt·속도·방향 단언
            Assert.AreEqual(s.ReleaseFrameF - 1, s.RigFrameBeforeRelease,
                $"F 직전 리그 프레임 불일치: {tag} (F={s.ReleaseFrameF}, rigF-1={s.RigFrameBeforeRelease})");
            Assert.AreEqual(s.ReleaseFrameF, s.RigFrameOnF,
                $"F 리그 프레임 불일치: {tag} (F={s.ReleaseFrameF}, rigF={s.RigFrameOnF})");
            Assert.Greater(s.RigDeltaTimeBeforeReleaseSeconds, 0f,
                $"F 직전 리그 dt <= 0: {tag}");
            Assert.Greater(s.RigDeltaTimeOnFSeconds, 0f,
                $"F 리그 dt <= 0: {tag}");

            if (s.MotionState == D5MotionState.Stationary)
            {
                Assert.LessOrEqual(s.RigDisplacementBeforeReleaseMeters, StationaryMaxDisplacementMeters,
                    $"정지 조건 F 직전 변위 초과: {tag} disp={s.RigDisplacementBeforeReleaseMeters:F7}m");
                Assert.LessOrEqual(s.RigSpeedBeforeReleaseMps, StationaryMaxSpeedMps,
                    $"정지 조건 F 직전 속도 초과: {tag} speed={s.RigSpeedBeforeReleaseMps:F6}m/s");
                Assert.LessOrEqual(s.RigDisplacementOnFMeters, StationaryMaxDisplacementMeters,
                    $"정지 조건 F 변위 초과: {tag} disp={s.RigDisplacementOnFMeters:F7}m");
                Assert.LessOrEqual(s.RigSpeedOnFMps, StationaryMaxSpeedMps,
                    $"정지 조건 F 속도 초과: {tag} speed={s.RigSpeedOnFMps:F6}m/s");
            }
            else
            {
                Assert.Greater(s.RigDisplacementBeforeReleaseMeters, StationaryMaxDisplacementMeters,
                    $"이동 조건 F 직전 실제 변위 0 (경계 정지 의심): {tag} grip={s.GripWorld}");
                Assert.AreEqual(ExpectedWalkSpeedMps, s.RigSpeedBeforeReleaseMps, WalkSpeedToleranceMps,
                    $"이동 조건 F 직전 속도 2m/s 미달: {tag} speed={s.RigSpeedBeforeReleaseMps:F5}m/s dt={s.RigDeltaTimeBeforeReleaseSeconds * 1000f:F4}ms disp={s.RigDisplacementBeforeRelease}");
                Assert.LessOrEqual(s.RigDirectionAngleErrorBeforeReleaseDeg, WalkDirectionAngleToleranceDeg,
                    $"이동 조건 F 직전 방향 불일치: {tag} dir={s.RigDirectionBeforeRelease} errDeg={s.RigDirectionAngleErrorBeforeReleaseDeg:F4}");

                Assert.Greater(s.RigDisplacementOnFMeters, StationaryMaxDisplacementMeters,
                    $"이동 조건 F 실제 변위 0 (경계 정지 의심): {tag} grip={s.GripWorld}");
                Assert.AreEqual(ExpectedWalkSpeedMps, s.RigSpeedOnFMps, WalkSpeedToleranceMps,
                    $"이동 조건 F 속도 2m/s 미달: {tag} speed={s.RigSpeedOnFMps:F5}m/s dt={s.RigDeltaTimeOnFSeconds * 1000f:F4}ms disp={s.RigDisplacementOnF}");
                Assert.LessOrEqual(s.RigDirectionAngleErrorOnFDeg, WalkDirectionAngleToleranceDeg,
                    $"이동 조건 F 방향 불일치: {tag} dir={s.RigDirectionOnF} errDeg={s.RigDirectionAngleErrorOnFDeg:F4}");
            }

            Assert.IsTrue(s.IsRigMotionValidBeforeRelease, $"F 직전 이동 유효성 플래그 실패: {tag}");
            Assert.IsTrue(s.IsRigMotionValidOnF, $"F 이동 유효성 플래그 실패: {tag}");

            // P1-2: 매 발 장전 실물 F-1 실제 표본·프레임·대상 일치 단언 및 F 미관측 대체 금지 확인
            Assert.IsTrue(s.HasValidNockedFMinus1Sample,
                $"장전 실물 F-1 실제 표본 누락/불일치: {tag} status={s.NockedArrowObservationStatus} lastFrame={s.NockedArrowLastUpdateFrame} F={s.ReleaseFrameF} fMinus1InstId={s.NockedFMinus1ArrowInstanceId} expectedInstId={s.ArrowInstanceId} samples={s.NockedFMinus1SampleCountBeforeLaunch}");
            Assert.AreEqual(s.ArrowInstanceId, s.NockedFMinus1ArrowInstanceId,
                $"장전 실물 F-1 대상 화살 InstanceId 불일치: {tag}");
            Assert.AreEqual(s.ArrowObjectName, s.NockedFMinus1ArrowObjectName,
                $"장전 실물 F-1 대상 화살 이름 불일치: {tag}");
            Assert.Greater(s.NockedFMinus1SampleCountBeforeLaunch, 0,
                $"장전 실물 발사 전 표본 횟수 0: {tag}");
            Assert.IsTrue(IsFiniteVector3(s.NockedArrowFMinus1ResidualTip) && s.NockedArrowFMinus1ResidualTip.sqrMagnitude > 1e-6f,
                $"장전 실물 F-1 촉 좌표 무효: {tag} tip={s.NockedArrowFMinus1ResidualTip}");
            Assert.IsTrue(IsFiniteVector3(s.NockedFMinus1RootPosition),
                $"장전 실물 F-1 루트 좌표 무효: {tag}");
            Assert.IsTrue(IsFiniteVector3(s.NockedFMinus1NockPosition),
                $"장전 실물 F-1 오늬 좌표 무효: {tag}");

            if (!s.IsNockedArrowUpdatedOnF)
            {
                Assert.AreEqual(s.ReleaseFrameF - 1, s.NockedArrowLastUpdateFrame,
                    $"장전 실물 F-1 프레임 불일치: {tag} lastFrame={s.NockedArrowLastUpdateFrame} F={s.ReleaseFrameF}");
                Assert.IsTrue(float.IsNaN(s.NockedArrowTipVsRefMeters),
                    $"F 미관측 시 NockedArrowTipVsRefMeters는 NaN으로 보존되어야 함(F-1 대체 금지): {tag} val={s.NockedArrowTipVsRefMeters}");
                Assert.AreEqual("UnobservedOnF_ResidualOnly", s.NockedArrowObservationStatus,
                    $"F 미관측 상태 표기 불일치: {tag} status={s.NockedArrowObservationStatus}");
            }
            else
            {
                Assert.AreEqual(s.ReleaseFrameF, s.NockedArrowLastUpdateFrame,
                    $"F 관측 프레임 불일치: {tag}");
                Assert.AreEqual("ObservedOnF", s.NockedArrowObservationStatus,
                    $"F 관측 상태 표기 불일치: {tag}");
            }
        }

        private static bool IsFiniteVector3(Vector3 v)
        {
            return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        }

        private static Vector3 GetOriginForMotion(D5MotionState motion)
        {
            switch (motion)
            {
                case D5MotionState.Forward: return ForwardOrigin;
                case D5MotionState.Backward: return BackwardOrigin;
                case D5MotionState.Left: return LeftOrigin;
                case D5MotionState.Right: return RightOrigin;
                default: return StationaryOrigin;
            }
        }

        private static WeaponFrameOutput StepManual(
            D5SceneSession session,
            ref int logicalFrame,
            ref int seqId,
            ref double manualNow,
            float tickDt,
            float stepDt,
            D5FrameReplaySample sample,
            bool shouldStepFlightBeforeTick)
        {
            logicalFrame++;
            seqId++;
            session.Recorder.SetManualLogicalFrame(logicalFrame, tickDt, stepDt);

            if (shouldStepFlightBeforeTick)
            {
                session.Game.Arrows.StepSimulation(stepDt);
            }

            session.MainCamera.transform.localPosition = sample.HeadLocalPose.position;
            session.MainCamera.transform.localRotation = sample.HeadLocalPose.rotation;

            manualNow += tickDt;
            session.Recorder.NotifyManualTickBoundary(logicalFrame, tickDt, seqId);
            WeaponFrameOutput output = session.Game.Tick(
                in sample.LeftHand,
                in sample.RightHand,
                sample.LeftHand.LocalPose,
                sample.RightHand.LocalPose,
                sample.CanOperateHeadset,
                manualNow,
                tickDt);
            session.Recorder.NotifyManualTickExit(logicalFrame);
            return output;
        }

        private static IEnumerator PrepareAutoReuseArrows(
            D5SceneSession session,
            int count,
            Dictionary<int, int> rentCounts,
            HashSet<int> returnedForReuseIds)
        {
            var pendingIds = new List<int>(count);
            for (int i = 0; i < count; i++)
            {
                int id = session.Game.Arrows.FireArrowForTest(
                    new ArrowLaunchParams(new Vector3(-17.95f, 2f + i * 0.1f, 12f), Vector3.left, 50f));
                if (session.Game.Arrows.TryGetArrowInstance(id, out _, out ArrowFlightController ctrl, out _))
                {
                    int instId = ctrl.GetInstanceID();
                    rentCounts.TryGetValue(instId, out int prev);
                    rentCounts[instId] = prev + 1;
                    returnedForReuseIds.Add(instId);
                }
                pendingIds.Add(id);
            }

            int waitFrames = 0;
            while (waitFrames < 30)
            {
                bool hasAnyActive = false;
                for (int i = 0; i < pendingIds.Count; i++)
                {
                    if (session.Game.Arrows.TryGetArrowInstance(pendingIds[i], out _, out _, out _))
                    {
                        hasAnyActive = true;
                        break;
                    }
                }
                if (!hasAnyActive)
                {
                    break;
                }
                yield return null;
                waitFrames++;
            }

            Assert.Less(waitFrames, 30, "재사용 화살 풀 반환 대기 시간 초과");
        }

        private static void PrepareManualReuseArrows(
            D5SceneSession session,
            int count,
            Dictionary<int, int> rentCounts,
            HashSet<int> returnedForReuseIds)
        {
            for (int i = 0; i < count; i++)
            {
                int id = session.Game.Arrows.FireArrowForTest(
                    new ArrowLaunchParams(new Vector3(-17.95f, 2f + i * 0.1f, 12f), Vector3.left, 50f));
                if (session.Game.Arrows.TryGetArrowInstance(id, out _, out ArrowFlightController ctrl, out _))
                {
                    int instId = ctrl.GetInstanceID();
                    rentCounts.TryGetValue(instId, out int prev);
                    rentCounts[instId] = prev + 1;
                    returnedForReuseIds.Add(instId);
                }
            }

            for (int s = 0; s < 5; s++)
            {
                session.Game.Arrows.StepSimulation(0.01f);
            }
        }

        private static IEnumerator PrepareForcedExpansionPool(D5SceneSession session, bool isManual)
        {
            // 1) 현장 박힌 화살 60발 확보 (60발 상한까지; 사격 경로와 분리된 전방 하단 배치)
            int embeddedToAdd = Mathf.Max(0, 60 - session.Game.Arrows.FieldManager.CountedFieldArrowCount);
            for (int i = 0; i < embeddedToAdd; i++)
            {
                float x = -14f + (i % 20) * 0.4f;
                float z = 47f + (i / 20) * 0.8f;
                session.Game.Arrows.SpawnEmbeddedArrowForTest(new Vector3(x, 0.25f, z), Quaternion.identity);
            }

            // 2) 남은 유휴 풀 전량을 위쪽 개방 공간으로 발사(비행 중 화살은 60발 상한 제외, ~7초간 공중 체류)
            EnsureZeroPoolAvailable(session);
            if (!isManual)
            {
                yield return null;
            }
        }

        private static void EnsureZeroPoolAvailable(D5SceneSession session)
        {
            int safety = 0;
            while (session.Game.Arrows.PooledAvailableCount > 0 && safety < 200)
            {
                float x = -15f + (safety % 20) * 0.4f;
                session.Game.Arrows.FireArrowForTest(
                    new ArrowLaunchParams(new Vector3(x, 3.0f, 48.0f), Vector3.up, 35.0f));
                safety++;
            }

            Assert.AreEqual(0, session.Game.Arrows.PooledAvailableCount, "강제 확장 사전 조건(유휴 풀 0) 구성 실패");
        }

        private static void VerifyPoolStateExpectation(
            D5PoolState poolState,
            int capBefore,
            int capAfter,
            int availBefore,
            int rentCount,
            bool hasReturnedBefore,
            string context)
        {
            switch (poolState)
            {
                case D5PoolState.FirstRent:
                    Assert.AreEqual(capBefore, capAfter, $"FirstRent에서 풀 확장 발생: {context}");
                    Assert.AreEqual(1, rentCount, $"FirstRent에서 재사용 화살 대여됨: {context}");
                    break;
                case D5PoolState.Reuse:
                    Assert.AreEqual(capBefore, capAfter, $"Reuse에서 풀 확장 발생: {context}");
                    Assert.IsTrue(hasReturnedBefore && rentCount >= 2, $"Reuse 화살 재사용 검증 실패: {context} rent={rentCount}");
                    break;
                case D5PoolState.ForcedExpansion:
                    Assert.AreEqual(0, availBefore, $"ForcedExpansion 전 유휴 풀 != 0: {context}");
                    Assert.AreEqual(capBefore + 1, capAfter, $"ForcedExpansion 풀 용량 +1 미발생: {context}");
                    break;
            }
        }

        private static void ComputeStationaryComparisons(List<D5ShotRecord> blockShots)
        {
            // 동일 (Group, TargetHz, PoolState)의 정지 5발 평균 속도·방향 기준
            float sumSpeed = 0f;
            Vector3 sumDir = Vector3.zero;
            int stationaryCount = 0;

            for (int i = 0; i < blockShots.Count; i++)
            {
                if (blockShots[i].MotionState == D5MotionState.Stationary)
                {
                    sumSpeed += blockShots[i].ShotSpeedMps;
                    sumDir += blockShots[i].ShotDirection;
                    stationaryCount++;
                }
            }

            if (stationaryCount == 0)
            {
                return;
            }

            float avgSpeed = sumSpeed / stationaryCount;
            Vector3 avgDir = sumDir.normalized;

            for (int i = 0; i < blockShots.Count; i++)
            {
                D5ShotRecord s = blockShots[i];
                s.SpeedDiffVsStationaryMps = s.ShotSpeedMps - avgSpeed;
                s.DirectionAngleDiffVsStationaryDeg = s.ShotDirection.sqrMagnitude > 1e-8f
                    ? Vector3.Angle(s.ShotDirection.normalized, avgDir)
                    : 0f;
            }
        }

        private static void ComputeCrossGroupComparisons(
            int targetHz,
            List<D5ShotRecord> autoShots,
            List<D5ShotRecord> manualFixedShots,
            List<D5ShotRecord> manualRepairedShots)
        {
            float fixedMs = 1000f / targetHz;
            int count = Mathf.Min(autoShots.Count, Mathf.Min(manualFixedShots.Count, manualRepairedShots.Count));

            for (int i = 0; i < count; i++)
            {
                D5ShotRecord a = autoShots[i];
                D5ShotRecord mf = manualFixedShots[i];
                D5ShotRecord mr = manualRepairedShots[i];

                a.DeltaTimeMismatchVsFixedMs = (a.ActualUnscaledDeltaTimeOnF * 1000f) - fixedMs;
                a.FirstPhysicsFrameDiffVsManualFixed = a.FirstPhysicsMoveFrameOffset - mf.FirstPhysicsMoveFrameOffset;
                a.FirstPhysicsFrameDiffVsManualRepaired = a.FirstPhysicsMoveFrameOffset - mr.FirstPhysicsMoveFrameOffset;
                a.FirstDisplayFrameDiffVsManualFixed = a.FirstRenderSubmissionMoveFrameOffset - mf.FirstRenderSubmissionMoveFrameOffset;
                a.FirstDisplayFrameDiffVsManualRepaired = a.FirstRenderSubmissionMoveFrameOffset - mr.FirstRenderSubmissionMoveFrameOffset;

                a.SpeedDiffVsManualFixedMps = a.ShotSpeedMps - mf.ShotSpeedMps;
                a.SpeedDiffVsManualRepairedMps = a.ShotSpeedMps - mr.ShotSpeedMps;
                a.DirectionDiffVsManualFixedDeg = Vector3.Angle(a.ShotDirection, mf.ShotDirection);
                a.DirectionDiffVsManualRepairedDeg = Vector3.Angle(a.ShotDirection, mr.ShotDirection);
                a.TipDiffVsManualFixedMeters = Vector3.Distance(a.ShotTipPosition, mf.ShotTipPosition);
                a.TipDiffVsManualRepairedMeters = Vector3.Distance(a.ShotTipPosition, mr.ShotTipPosition);
            }
        }

        private static void EvaluateBaselineJudgments(List<D5ShotRecord> shots)
        {
            var notes = new List<string>(8);
            for (int i = 0; i < shots.Count; i++)
            {
                D5ShotRecord s = shots[i];
                notes.Clear();

                s.HasExceeded1mmVsIndependentRef =
                    (!float.IsNaN(s.ShotTipVsIndependentRefMeters) && s.ShotTipVsIndependentRefMeters > OneMillimeterMeters) ||
                    (!float.IsNaN(s.PostLaunchTipVsIndependentRefMeters) && s.PostLaunchTipVsIndependentRefMeters > OneMillimeterMeters);

                s.HasUnverifiedItem =
                    !s.HasValidLongbowAnchors ||
                    !s.HasValidArrowAnchors ||
                    !s.HasValidNockedFMinus1Sample ||
                    !s.IsRigMotionValidBeforeRelease ||
                    !s.IsRigMotionValidOnF ||
                    s.DisplayStatus != "Observed" ||
                    s.InterpolationStatus != "Observed" ||
                    s.FirstPhysicsMoveFrameOffset < 0 ||
                    s.FirstInterpolatedMoveFrameOffset < 0 ||
                    s.FirstRenderSubmissionMoveFrameOffset < 0;

                if (s.HasExceeded1mmVsIndependentRef)
                {
                    notes.Add($"REF_TIP_EXCEEDS_1MM(shot={s.ShotTipVsIndependentRefMeters * 1000f:F4}mm,post={s.PostLaunchTipVsIndependentRefMeters * 1000f:F4}mm)");
                }
                if (s.HasUnverifiedItem)
                {
                    notes.Add($"UNVERIFIED(display={s.DisplayStatus},interp={s.InterpolationStatus},physOff={s.FirstPhysicsMoveFrameOffset},interpOff={s.FirstInterpolatedMoveFrameOffset},renderOff={s.FirstRenderSubmissionMoveFrameOffset},impacts={s.ImpactCountDuringCapture},bowAnchors={s.HasValidLongbowAnchors},arrowAnchors={s.HasValidArrowAnchors},nockedFMinus1={s.HasValidNockedFMinus1Sample},rigFMinus1={s.IsRigMotionValidBeforeRelease},rigF={s.IsRigMotionValidOnF})");
                }
                if (s.ImpactCountDuringCapture > 0 || s.HasEndedBeforeInterpolation)
                {
                    notes.Add($"EARLY_IMPACT_INTERFERENCE(impacts={s.ImpactCountDuringCapture},endedBeforeInterp={s.HasEndedBeforeInterpolation})");
                }
                if (!s.HasLongbowSetDrawCalledOnF)
                {
                    notes.Add($"SETDRAW_OMITTED_ON_F(residualDelta={s.DrawResidualDeltaMeters * 1000f:F4}mm)");
                }
                if (!s.IsNockedArrowUpdatedOnF)
                {
                    notes.Add("NOCKED_ARROW_UNOBSERVED_ON_F");
                }
                if (s.Group == D5RunGroup.Auto && s.FirstPhysicsMoveFrameOffset == 0)
                {
                    notes.Add($"SAME_FRAME_F_FLIGHT_STEP(steps={s.PhysicsStepsOnF},physDisp={s.FirstPhysicsMoveMeters * 1000f:F3}mm,renderDisp={s.FirstRenderSubmissionMoveMeters * 1000f:F3}mm)");
                }
                if (Mathf.Abs(s.SpeedDiffVsStationaryMps) > 0.01f || s.DirectionAngleDiffVsStationaryDeg > 0.05f)
                {
                    notes.Add($"MOVING_VS_STATIONARY_DIFF(dv={s.SpeedDiffVsStationaryMps:F4},dang={s.DirectionAngleDiffVsStationaryDeg:F4})");
                }

                s.ViolationNotes = string.Join("; ", notes);
                if (s.HasExceeded1mmVsIndependentRef || s.HasUnverifiedItem)
                {
                    s.BaselineJudgment = "BASELINE_VIOLATION";
                }
                else if (notes.Count > 0)
                {
                    s.BaselineJudgment = "OBSERVED_WITH_BASELINE_NOTES";
                }
                else
                {
                    s.BaselineJudgment = "PASS";
                }
            }
        }

        private static D5FrameReplaySample CreateIdleBundle(
            Vector3 leftLocalPos,
            Vector3 rightLocalPos,
            float leftGrip,
            float rightGrip,
            Vector2 leftStick,
            bool isReleaseFrame = false,
            int shotNum = 0)
        {
            var leftPose = new Pose(leftLocalPos, Quaternion.identity);
            var rightPose = new Pose(rightLocalPos, Quaternion.identity);
            return new D5FrameReplaySample
            {
                HeadLocalPose = HeadLocalPose,
                LeftHand = new HandSample(true, true, true, true, true, leftPose, leftGrip, leftStick, false, false, false),
                RightHand = new HandSample(true, true, true, true, true, rightPose, rightGrip, Vector2.zero, false, false, false),
                CanOperateHeadset = true,
                IsReleaseFrame = isReleaseFrame,
                ShotNumberInBlock = shotNum
            };
        }

        private static Vector2 MotionToStick(D5MotionState motion)
        {
            switch (motion)
            {
                case D5MotionState.Forward: return Vector2.up;
                case D5MotionState.Backward: return Vector2.down;
                case D5MotionState.Left: return Vector2.left;
                case D5MotionState.Right: return Vector2.right;
                default: return Vector2.zero;
            }
        }
    }
}

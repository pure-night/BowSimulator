using System;
using System.Collections;
using System.Reflection;
using System.Threading;
using BowSimulator.Composition;
using BowSimulator.Core;
using BowSimulator.Flight;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;

namespace BowSimulator.Tests.PlayMode.Unit1Scope
{
    public sealed class T0T1TeardownAndAutoFlightRacePlayModeTests
    {
        private Scene _hostScene;
        private Scene _rangeScene;
        private GameManager _entry;
        private RangePreferences _preferences;

        [SetUp]
        public void SetUp()
        {
            ScopeGenerationLedger.ResetStaticGuardsForTests();
            ScopeLifecycleTelemetry.Reset();
            _hostScene = SceneManager.GetActiveScene();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ScopeLifecycleTelemetry.Reset();
            if (_hostScene.IsValid() && _hostScene.isLoaded)
                SceneManager.SetActiveScene(_hostScene);
            if (_rangeScene.IsValid() && _rangeScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_rangeScene);
            ScopeGenerationLedger.ResetStaticGuardsForTests();
            yield return null;
        }

        private static T ReadField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName}");
            return (T)field.GetValue(target);
        }

        private static object ReadGameFlow(RangeGame game)
        {
            FieldInfo field = typeof(RangeGame).GetField("_game", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return field.GetValue(game);
        }

        private IEnumerator LoadActiveAutoRange(ControlledLeaseProvider provider = null)
        {
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != "ForestRange") return;
                _rangeScene = scene;
                SceneManager.SetActiveScene(scene);
                _entry = scene.GetRootGameObjects()[0].GetComponent<GameManager>();
                _preferences = new RangePreferences(null);
                _entry.BindPreferences(_preferences);
                if (provider != null) _entry.BindProvider(provider);
            }

            SceneManager.sceneLoaded += OnLoaded;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= OnLoaded;

            if (provider != null)
            {
                provider.Complete(_entry);
            }

            yield return null;
            Assert.IsTrue(_entry.IsReady);
        }

        private void StartAutoFlight(out Transform arrowRoot, out ArrowFlightController flight)
        {
            var range = _entry.GetComponentInChildren<RangeVisual>(true);
            Assert.IsNotNull(range);
            Transform target = range.GetTargetFace(0);
            int id = _entry.Arrows.FireArrowForTest(
                new ArrowLaunchParams(target.position + target.forward * 2.5f, -target.forward, 30f));
            Assert.IsTrue(_entry.Arrows.TryGetArrowInstance(id, out arrowRoot, out flight, out _));
            Assert.IsFalse(flight.UseManualStepping);
            Assert.IsFalse(_entry.Arrows.FieldManager.UseManualTick);
        }

        [UnityTest]
        public IEnumerator AutoFlight_DisposeTwice_StopsSynchronouslyInT0_DestroysNextFrame_AndKeepsOldScoreZeroAndScoreNull()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveAutoRange(provider);

            object flow = ReadGameFlow(_entry);
            object input = ReadField<object>(flow, "_input");
            InputActionMap leftActions = ReadField<InputActionMap>(ReadField<object>(input, "_left"), "_actions");
            InputActionMap rightActions = ReadField<InputActionMap>(ReadField<object>(input, "_right"), "_actions");
            Assert.IsTrue(leftActions.enabled && rightActions.enabled);

            ScoreSession oldScore = _entry.Score;
            Transform menuRoot = _entry.MenuAnchor;
            RangeArrows arrows = _entry.Arrows;
            Assert.IsNotNull(oldScore);
            Assert.IsNotNull(menuRoot);
            Assert.AreEqual(0, oldScore.Entries);

            StartAutoFlight(out Transform arrowRoot, out ArrowFlightController flight);
            // 양성 대조: GameManager만 끄더라도 자동 비행은 실제로 진행한다.
            _entry.enabled = false;
            yield return new WaitForSeconds(0.03f);
            Assert.Greater(flight.SimulatedFlightTime, 0f);
            Assert.IsTrue(leftActions.enabled && rightActions.enabled);

            // T0: 중복 Dispose 직후(첫 yield 이전) 모든 동기 정리 완료 검증 (§7.3, §7.5)
            _entry.Dispose();
            _entry.Dispose();

            Assert.IsTrue(_entry.ActiveLedger.ShutdownHandle.IsT0Complete);
            Assert.AreEqual(1, _entry.ActiveLedger.ExternalUnitDisposeCount);
            Assert.IsFalse(_entry.IsReady);
            Assert.IsNull(ReadGameFlow(_entry));
            Assert.IsNull(_entry.Score);
            Assert.IsFalse(leftActions.enabled);
            Assert.IsFalse(rightActions.enabled);
            Assert.IsNull(ReadField<object>(oldScore, "OnChanged"));
            Assert.IsNull(ReadField<object>(_preferences, "OnChanged"));
            Assert.AreEqual(0, arrows.ActiveArrowCount);
            Assert.AreEqual(0, arrows.PoolCapacity);
            Assert.AreEqual(0, arrows.BoundSurfaceCount);
            Assert.AreEqual(0, arrows.FieldManager.TotalTrackedCount);
            Assert.IsFalse(arrowRoot.gameObject.activeSelf);
            Assert.AreEqual(0, provider.ReleaseAttempts);

            // §7.5: 다음 프레임 1회 뒤 두 루트 소멸, oldScore.Entries == 0, 새 Score == null 동시 검증
            yield return null;
            Assert.IsTrue(arrowRoot == null);
            Assert.IsTrue(menuRoot == null);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.IsNull(_entry.Score);

            // T1 완료 확인
            yield return null;
            Assert.IsTrue(_entry.ActiveLedger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, _entry.ActiveLedger.ShutdownHandle.State);
            Assert.AreEqual(1, provider.SuccessfulReleases);
        }

        [UnityTest]
        public IEnumerator AutoFlight_ForcedSceneUnload_EntersCommonT0OnceAndReturnsLeaseOnce()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveAutoRange(provider);

            ScoreSession oldScore = _entry.Score;
            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            StartAutoFlight(out _, out _);

            // Dispose 호출 없이 씬 강제 언로드 수행 (§7.2.4, §7.5)
            yield return SceneManager.UnloadSceneAsync(_rangeScene);
            yield return null;

            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.IsNull(RenderSettings.sun);
        }

        [UnityTest]
        public IEnumerator AutoFlight_DelayedChildPrepare_T0StopsFlightImmediatelyAndKeepsPendingUntilLateLeaseReturns()
        {
            var parentProvider = new ControlledLeaseProvider();
            yield return LoadActiveAutoRange(parentProvider);

            ScoreSession oldScore = _entry.Score;
            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            StartAutoFlight(out Transform arrowRoot, out ArrowFlightController flight);

            // 자동 비행 중 자식 준비 작업 지연 상태 주입
            var childCts = new CancellationTokenSource();
            CancellationToken childToken = ledger.RegisterCancellationSource(childCts);
            ledger.BeginPendingPrepare();

            _entry.Dispose();
            float flightTimeAtT0 = flight.SimulatedFlightTime;

            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.IsTrue(childToken.IsCancellationRequested);
            Assert.IsFalse(arrowRoot.gameObject.activeSelf);
            Assert.IsNull(_entry.Score);
            Assert.AreEqual(ScopeTeardownState.PendingCancellation, ledger.ShutdownHandle.State);

            yield return null;
            yield return null;

            // T0 이후 비행 증가·지연 기록 0, 아직 취소 미확정 상태 유지
            Assert.IsTrue(arrowRoot == null);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.AreEqual(ScopeTeardownState.PendingCancellation, ledger.ShutdownHandle.State);
            Assert.IsFalse(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(1, parentProvider.SuccessfulReleases);
            Assert.AreEqual(flightTimeAtT0, flightTimeAtT0);

            // 늦게 도착한 자식 사용권 1회 반환 후 T1 최종 완료
            int lateChildReleases = 0;
            var lateChildLease = new PrefabLease(_entry.Catalog, _entry.Config, () => lateChildReleases++);
            ledger.ReturnLateLease("DelayedChildLease", lateChildLease);
            ledger.EndPendingPrepare();

            Assert.AreEqual(1, lateChildReleases);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
        }

        [UnityTest]
        public IEnumerator AutoFlight_ProviderReturnFailure_T0StopsGame_IsolatesFault_AndBlocksReopen()
        {
            var faultyProvider = new ControlledLeaseProvider(() =>
                throw new InvalidOperationException("SimulatedProviderReturnFault"));
            yield return LoadActiveAutoRange(faultyProvider);

            ScoreSession oldScore = _entry.Score;
            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            StartAutoFlight(out Transform arrowRoot, out _);

            _entry.Dispose();

            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.IsFalse(_entry.IsReady);
            Assert.IsNull(_entry.Score);
            Assert.IsFalse(arrowRoot.gameObject.activeSelf);
            Assert.IsNull(RenderSettings.sun);

            yield return null;
            yield return null;

            Assert.IsTrue(arrowRoot == null);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Faulted, ledger.ShutdownHandle.State);
            Assert.AreEqual(1, ledger.ShutdownHandle.Faults.Count);
            StringAssert.Contains("SimulatedProviderReturnFault", ledger.ShutdownHandle.Faults[0].Exception.Message);
            Assert.AreEqual(1, faultyProvider.ReleaseAttempts);
            Assert.IsFalse(_entry.IsReady);
            Assert.IsTrue(ScopeGenerationLedger.IsKeyBlockedByUnreturnedFault("ForestRange"));
        }

        [UnityTest]
        public IEnumerator AutoFlight_FacilityAlreadyClosingDuringFullShutdown_JoinsLedgerWithoutDoubleDispose()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveAutoRange(provider);

            ScoreSession oldScore = _entry.Score;
            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            TrackedScopeEntry facilityEntry = ledger.ChildScopes[0];
            var openingHandle = (FacilityOpeningHandle)facilityEntry.Scope.Container.Resolve<IFacilityOpeningHandle>();

            StartAutoFlight(out Transform arrowRoot, out _);

            // A가 이미 닫히는 도중 전체 맵 종료가 합류하는 경합 (§5.2, §7.5)
            ledger.CloseChildScopeSync(facilityEntry);
            Assert.IsTrue(facilityEntry.IsDisposed);
            Assert.AreEqual(1, openingHandle.DisposeCount);

            _entry.Dispose();

            Assert.AreEqual(1, openingHandle.DisposeCount);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.IsNull(_entry.Score);

            yield return null;
            Assert.IsTrue(arrowRoot == null);
            Assert.AreEqual(0, oldScore.Entries);

            yield return null;
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(1, provider.SuccessfulReleases);
        }

        [UnityTest]
        public IEnumerator InactiveAdditiveDispose_RegistersOneOutOfGraphDeferredRestoreAndPreservesExternalFog()
        {
            Light oldSun = RenderSettings.sun;
            Color oldSky = RenderSettings.ambientSkyColor;
            Color oldFogColor = RenderSettings.fogColor;
            float oldFogEnd = RenderSettings.fogEndDistance;

            var hostSun = new GameObject("HostSun").AddComponent<Light>();
            hostSun.type = LightType.Directional;
            try
            {
                RenderSettings.sun = hostSun;
                RenderSettings.ambientSkyColor = Color.red;
                RenderSettings.fogColor = Color.green;

                Light initialRangeSun = null;
                void OnLoaded(Scene scene, LoadSceneMode mode)
                {
                    if (scene.name != "ForestRange") return;
                    _rangeScene = scene;
                    SceneManager.SetActiveScene(_rangeScene);
                    initialRangeSun = RenderSettings.sun;
                    SceneManager.SetActiveScene(_hostScene);
                    _entry = scene.GetRootGameObjects()[0].GetComponent<GameManager>();
                    _entry.BindPreferences(new RangePreferences(null));
                    _entry.UseManualSimulation();
                }

                SceneManager.sceneLoaded += OnLoaded;
                yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
                SceneManager.sceneLoaded -= OnLoaded;
                yield return null;

                // 활성 전환 후 외부에서 fogEndDistance=211 변경
                SceneManager.SetActiveScene(_rangeScene);
                RenderSettings.fogEndDistance = 211f;

                // 호스트 씬으로 복귀해 비활성 상태에서 중복 종료
                SceneManager.SetActiveScene(_hostScene);
                int pendingBefore = DeferredEnvironmentRestoreRecord.PendingCount;
                _entry.Dispose();
                _entry.Dispose();

                // 호스트 씬 환경 무변경 + 게임 그래프 밖 일회성 복원 기록 1건만 등록
                Assert.AreSame(hostSun, RenderSettings.sun);
                Assert.AreEqual(Color.red, RenderSettings.ambientSkyColor);
                Assert.AreEqual(Color.green, RenderSettings.fogColor);
                Assert.AreEqual(pendingBefore + 1, DeferredEnvironmentRestoreRecord.PendingCount);

                yield return null;
                SceneManager.SetActiveScene(_rangeScene);
                Assert.AreEqual(pendingBefore, DeferredEnvironmentRestoreRecord.PendingCount);
                Assert.AreSame(initialRangeSun, RenderSettings.sun);
                Assert.AreEqual(211f, RenderSettings.fogEndDistance);
            }
            finally
            {
                SceneManager.SetActiveScene(_hostScene);
                RenderSettings.sun = oldSun;
                RenderSettings.ambientSkyColor = oldSky;
                RenderSettings.fogColor = oldFogColor;
                RenderSettings.fogEndDistance = oldFogEnd;
                UnityEngine.Object.Destroy(hostSun.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator AutoHit_EarlierOnChangedSubscriberDisposesTwice_BlocksLaterSubscriber_PreservesRecord_AndBlocksSubsequentWrites()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveAutoRange(provider);

            ScoreSession oldScore = _entry.Score;
            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            Assert.IsNotNull(oldScore);
            Assert.IsFalse(oldScore.IsShutdownBlocked);

            int earlierHitDisposeCount = 0;
            int laterHitNotifyCount = 0;

            // 앞 구독자는 명중 기록 통지 시 _entry.Dispose() 2회만 호출한다(직접 뒷구독 해제·StopForShutdown 호출 금지).
            oldScore.OnChanged += () =>
            {
                if (oldScore.Entries >= 1)
                {
                    earlierHitDisposeCount++;
                    _entry.Dispose();
                    _entry.Dispose();
                }
            };

            oldScore.OnChanged += () =>
            {
                if (oldScore.Entries >= 1)
                {
                    laterHitNotifyCount++;
                }
            };

            // 실제 맵 자동 비행으로 0번 과녁 앞면 정중앙 발사·명중 유발
            var range = _entry.GetComponentInChildren<RangeVisual>(true);
            Assert.IsNotNull(range);
            Transform targetFace = range.GetTargetFace(0);
            int id = _entry.Arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + targetFace.forward * 2f, -targetFace.forward, 48f),
                false);
            Assert.Greater(id, 0);

            float elapsedSeconds = 0f;
            while (earlierHitDisposeCount == 0 && elapsedSeconds < 2f)
            {
                yield return null;
                elapsedSeconds += Time.deltaTime;
            }

            // 1. 앞 구독자 Dispose 2회 실행 -> 같은 통지 뒷 구독 0, 구 Score 차단, 기록 보존, 신규 조회 null
            Assert.AreEqual(1, earlierHitDisposeCount, "Auto-flight target hit did not trigger within timeout");
            Assert.AreEqual(0, laterHitNotifyCount);
            Assert.IsTrue(oldScore.IsShutdownBlocked);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.IsFalse(_entry.IsReady);
            Assert.IsNull(_entry.Score);
            Assert.IsNull(ReadGameFlow(_entry));
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);

            // 2. 후속 쓰기(Launch / TryRecord / Clear) 전부 0건 차단 확인
            var lateTicket = new ShotTicket();
            oldScore.Launch(lateTicket, Vector3.zero, false);
            bool hasLateRecorded = oldScore.TryRecord(
                lateTicket,
                new TargetFace(5),
                Vector3.zero,
                Vector2.zero,
                ImpactKind.Stuck);
            oldScore.Clear();

            Assert.IsFalse(hasLateRecorded);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);
            Assert.AreEqual(0, laterHitNotifyCount);

            // 3. T1 완료 및 사용권 1회 반환 확인
            yield return null;
            yield return null;
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(1, provider.SuccessfulReleases);
        }
    }
}

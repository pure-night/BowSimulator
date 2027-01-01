using System;
using System.Collections;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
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
        // 표적 2(20 m)의 14 m 앞에서 쏜 화살은 약 0.47초에 맞는다. 그보다 긴 같은 시간 동안 정상 대조와 경합을 모두 관찰한다.
        private const float ShotDistance = 14f;
        private const float ShotSpeed = 30f;
        private const float ObservedSeconds = 1f;
        private const float TimeoutSeconds = 10f;
        private FlightRaceProbe _probe;
        private GameObject _delayedRoot;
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
            _probe?.Dispose();
            _probe = null;
            if (_delayedRoot) UnityEngine.Object.Destroy(_delayedRoot);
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

        private static IEnumerator WaitFor(Func<bool> isDone, string subject)
        {
            float limit = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!isDone())
            {
                Assert.Less(Time.realtimeSinceStartup, limit, "대기 상한 초과: " + subject);
                yield return null;
            }
        }

        /// <summary>과녁으로 가는 자동 비행을 시작하고, 실제 프레임마다 시각이 느는 것을 두 번 확인한다.</summary>
        private IEnumerator StartProgressingFlight()
        {
            // 로드 직후의 긴 프레임이 비행을 통째로 건너뛰지 않게 한다.
            for (int i = 0; i < 3; i++) yield return null;
            Transform face = _entry.GetComponentInChildren<RangeVisual>(true).GetTargetFace(2);
            float seconds = ShotDistance / ShotSpeed;
            Vector3 velocity = -face.forward * ShotSpeed - Physics.gravity * (0.5f * seconds);
            _probe = new FlightRaceProbe(_entry.ActiveLedger, _entry.Score, _entry.Arrows);
            _probe.Fire(new ArrowLaunchParams(face.position + face.forward * ShotDistance, velocity.normalized, ShotSpeed));
            Assert.IsTrue(_entry.enabled);
            yield return AssertFlightProgresses();
            yield return AssertFlightProgresses();
        }

        private IEnumerator AssertFlightProgresses()
        {
            FlightRaceSample earlier = _probe.Read();
            yield return WaitFor(() => _probe.Flight.SimulatedFlightTime > earlier.FlightSeconds, "자동 비행 진행");
            FlightRaceSample later = _probe.Read();
            Assert.IsTrue(_probe.Flight.IsFlying, later.ToString());
            Assert.AreNotEqual(earlier.TipPosition, later.TipPosition);
            Assert.AreEqual(0, later.ImpactCount, later.ToString());
            Assert.AreEqual(0, later.Entries, later.ToString());
        }

        /// <summary>T0 시작·완료·반환 직후의 값이 종료 직전 값과 모두 같은지 확인한다.</summary>
        private FlightRaceSample DisposeAndAssertBoundary()
        {
            FlightRaceSample before = _probe.Read();
            Assert.IsTrue(_probe.Flight.IsFlying, "비행 중에 종료해야 합니다.");
            _entry.Dispose();
            Assert.AreEqual(before, _probe.AtT0Start, "T0 시작 경계");
            AssertStoppedSinceT0Start();
            return before;
        }

        /// <summary>T0 시작 순간의 값이 T0 완료와 종료 반환 뒤까지 그대로인지 확인한다.</summary>
        private void AssertStoppedSinceT0Start()
        {
            TestContext.WriteLine($"T0 시작 {_probe.AtT0Start}\nT0 완료 {_probe.AtT0Complete}\n이후 {_probe.Read()}");
            Assert.AreEqual(1, _probe.T0StartCount);
            Assert.AreEqual(1, _probe.T0CompleteCount);
            Assert.AreEqual(_probe.AtT0Start, _probe.AtT0Complete, "T0 완료 경계");
            Assert.AreEqual(_probe.AtT0Start, _probe.Read(), "종료 반환 직후");
            Assert.IsFalse(_probe.Flight.IsFlying);
            Assert.IsNull(_entry.Score);
        }

        /// <summary>정상 비행이라면 맞고 기록될 시간 동안 프레임마다 값이 그대로인지 확인한다.</summary>
        private IEnumerator AssertNothingProgresses(FlightRaceSample expected)
        {
            float start = Time.time;
            int frames = 0;
            yield return WaitFor(() =>
            {
                Assert.AreEqual(expected, _probe.Read(), $"T0 뒤 {frames}프레임 {Time.time - start:F3}초");
                frames++;
                return Time.time - start >= ObservedSeconds;
            }, "종료 뒤 관찰");
            Assert.Greater(frames, 2);
            // 보관한 참조로 직접 진행을 요구해도 시각과 통지가 늘지 않는다.
            _probe.Flight.StepFlight(0.05f);
            Assert.AreEqual(expected, _probe.Read(), "종료 뒤 직접 진행 요청");
            Assert.IsTrue(_probe.ArrowRoot == null);
            TestContext.WriteLine($"종료 뒤 {frames}프레임 {Time.time - start:F3}초 불변: {_probe.Read()}");
        }

        /// <summary>GameManager.Start와 같은 규약으로 자식 사용권을 기다리고, 닫힌 뒤 오면 늦은 반환으로 처리한다.</summary>
        private static async Task PrepareChildAsync(ScopeGenerationLedger ledger, Task<PrefabLease> preparing)
        {
            ledger.BeginPendingPrepare();
            try
            {
                PrefabLease lease = await preparing;
                Assert.IsTrue(ledger.IsClosingOrClosed, "이 시험의 자식 준비는 종료 뒤에만 끝납니다.");
                ledger.ReturnLateLease("DelayedChildLease", lease);
            }
            catch (OperationCanceledException) { }
            finally { ledger.EndPendingPrepare(); }
        }

        private static void AssertPendingCancellation(ScopeGenerationLedger ledger)
        {
            ShutdownCompletionHandle handle = ledger.ShutdownHandle;
            Assert.IsTrue(handle.IsT0Complete);
            Assert.IsFalse(handle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.PendingCancellation, handle.State);
            Assert.AreEqual(1, ledger.PendingPrepareCount, "미종결 사유: 끝나지 않은 자식 준비");
            Assert.IsFalse(handle.HasFaults);
        }

        [UnityTest]
        public IEnumerator AutoFlight_WithoutTeardown_ReachesContactNotificationAndScoreWithinObservedTime()
        {
            yield return LoadActiveAutoRange(new ControlledLeaseProvider());
            ScoreSession score = _entry.Score;
            yield return StartProgressingFlight();
            FlightRaceSample before = _probe.Read();

            float start = Time.time;
            yield return WaitFor(() => Time.time - start >= ObservedSeconds, "정상 비행 관찰");

            FlightRaceSample after = _probe.Read();
            TestContext.WriteLine($"정상 {before}\n이후 {after}");
            Assert.AreNotEqual(before, after, "표본 비교가 정상 진행을 구분해야 합니다.");
            Assert.Greater(after.FlightSeconds, before.FlightSeconds);
            Assert.AreEqual(1, after.ImpactCount);
            Assert.AreEqual(2, after.FlightNotices, "충돌과 비행 종료");
            Assert.AreEqual(2, after.ArrowNotices, "발사와 착탄");
            Assert.Greater(after.ScoreNotices, before.ScoreNotices);
            Assert.AreEqual(1, after.Records);
            Assert.AreEqual(1, after.Entries);
            Assert.Greater(after.Total, 0);
            Assert.AreSame(score, _entry.Score);
            Assert.AreEqual(0, _probe.T0StartCount);
        }

        [UnityTest]
        public IEnumerator AutoFlight_ForcedSceneUnload_EntersCommonT0OnceAndReturnsLeaseOnce()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveAutoRange(provider);
            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            yield return StartProgressingFlight();
            FlightRaceSample beforeUnload = _probe.Read();

            // Dispose 호출 없이 씬 강제 언로드 수행 (§7.2.4, §7.5). 경계 값은 원장의 T0 기록 순간에 잡는다.
            AsyncOperation unloading = SceneManager.UnloadSceneAsync(_rangeScene);
            yield return WaitFor(() => unloading.isDone, "씬 언로드");

            FlightRaceSample atT0 = _probe.AtT0Start;
            TestContext.WriteLine("언로드 요청 직전 " + beforeUnload);
            // 언로드 요청부터 파괴까지의 정상 진행만 허용하고, 경계 전에 맞은 경우는 이 경합의 증거가 아니다.
            Assert.GreaterOrEqual(atT0.FlightSeconds, beforeUnload.FlightSeconds);
            Assert.AreEqual(0, atT0.ImpactCount);
            Assert.AreEqual(0, atT0.Entries);
            AssertStoppedSinceT0Start();
            yield return AssertNothingProgresses(atT0);

            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(0, ledger.ShutdownHandle.UnreturnedLeaseCount);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            Assert.AreEqual(1, provider.ReleaseAttempts);
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.IsNull(RenderSettings.sun);
        }

        [UnityTest]
        public IEnumerator AutoFlight_DelayedChildPrepare_StopsFlightInT0AndStaysPendingUntilPrepareEnds()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveAutoRange(provider);
            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            yield return StartProgressingFlight();

            var childSource = new TaskCompletionSource<PrefabLease>();
            CancellationToken childToken = ledger.RegisterCancellationSource(new CancellationTokenSource());
            Task preparing = PrepareChildAsync(ledger, childSource.Task);
            // 양성 대조: 자식 준비가 지연되는 것만으로는 비행이 멈추지 않는다.
            yield return AssertFlightProgresses();

            FlightRaceSample atT0 = DisposeAndAssertBoundary();
            Assert.IsTrue(childToken.IsCancellationRequested);
            AssertPendingCancellation(ledger);
            yield return AssertNothingProgresses(atT0);

            // 준비가 끝나지 않은 사유가 그대로 남고, 공용 사용권은 이미 한 번만 돌아왔다.
            AssertPendingCancellation(ledger);
            Assert.AreEqual(0, ledger.ShutdownHandle.UnreturnedLeaseCount);
            Assert.AreEqual(1, provider.SuccessfulReleases);

            childSource.SetCanceled();
            yield return WaitFor(() => preparing.IsCompleted, "자식 준비 취소");
            Assert.IsNull(preparing.Exception);
            Assert.AreEqual(1, ledger.Leases.Count, "취소된 자식은 사용권을 얻지 않는다.");
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(1, provider.ReleaseAttempts);
            Assert.AreEqual(atT0, _probe.Read());
        }

        [UnityTest]
        public IEnumerator AutoFlight_LateChildSuccess_ReturnsOnlyItsLeaseOnceWithoutResumingFlight()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveAutoRange(provider);
            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            RangePrefabCatalog catalog = _entry.Catalog;
            RangeGameConfig config = _entry.Config;
            yield return StartProgressingFlight();

            var childSource = new TaskCompletionSource<PrefabLease>();
            CancellationToken childToken = ledger.RegisterCancellationSource(new CancellationTokenSource());
            Task preparing = PrepareChildAsync(ledger, childSource.Task);
            yield return AssertFlightProgresses();

            FlightRaceSample atT0 = DisposeAndAssertBoundary();
            Assert.IsTrue(childToken.IsCancellationRequested);
            yield return null;
            yield return null;
            AssertPendingCancellation(ledger);
            Assert.AreEqual(1, provider.SuccessfulReleases);

            // 정상 비행이라면 아직 날고 있을 때 자식 준비가 뒤늦게 성공한다.
            int childReleases = 0;
            childSource.SetResult(new PrefabLease(catalog, config, () => childReleases++));
            yield return WaitFor(() => preparing.IsCompleted, "자식 준비의 늦은 성공");
            Assert.IsNull(preparing.Exception);
            Assert.AreEqual(1, childReleases);
            Assert.AreEqual(2, ledger.Leases.Count);
            Assert.AreEqual("DelayedChildLease", ledger.Leases[1].ResourceId);
            Assert.AreEqual(1, ledger.Leases[1].ReturnAttemptCount);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(0, ledger.ShutdownHandle.UnreturnedLeaseCount);

            yield return AssertNothingProgresses(atT0);
            Assert.AreEqual(1, childReleases);
            Assert.AreEqual(1, provider.ReleaseAttempts);
        }

        [UnityTest]
        public IEnumerator AutoFlight_DelayedProviderReturn_KeepsUnreturnedReasonAndFlightStopped()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveAutoRange(provider);
            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            yield return StartProgressingFlight();

            // 같은 사용권에 의존하는 실물 하나의 소멸이 늦어 공급자 반환이 미뤄지는 상황이다.
            _delayedRoot = new GameObject("DelayedReturnRoot");
            SceneManager.MoveGameObjectToScene(_delayedRoot, _hostScene);
            ledger.TrackRuntimeRoot(_delayedRoot.transform);

            FlightRaceSample atT0 = DisposeAndAssertBoundary();
            Assert.AreEqual(0, provider.ReleaseAttempts);
            yield return AssertNothingProgresses(atT0);

            ShutdownCompletionHandle handle = ledger.ShutdownHandle;
            TrackedLeaseEntry lease = ledger.Leases[0];
            Assert.IsFalse(handle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.PendingDeferredDestroy, handle.State, "미반환 사유: 소멸 대기");
            Assert.AreEqual(1, handle.UnreturnedLeaseCount);
            Assert.AreEqual("MapLease", lease.ResourceId);
            Assert.IsFalse(lease.HasAttemptedReturn);
            Assert.IsFalse(handle.HasFaults);
            Assert.AreEqual(0, provider.ReleaseAttempts);
            Assert.IsTrue(ledger.ParentScope.Host == null, "남은 실물은 지연시킨 하나뿐이어야 합니다.");
            Assert.IsTrue(ledger.ChildScopes[0].Host == null, "남은 실물은 지연시킨 하나뿐이어야 합니다.");

            UnityEngine.Object.Destroy(_delayedRoot);
            yield return WaitFor(() => handle.IsT1Complete, "지연된 공급자 반환");
            Assert.AreEqual(ScopeTeardownState.Completed, handle.State);
            Assert.AreEqual(0, handle.UnreturnedLeaseCount);
            Assert.AreEqual(1, provider.ReleaseAttempts);
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.AreEqual(atT0, _probe.Read());
        }

        [UnityTest]
        public IEnumerator AutoFlight_ProviderReturnFailure_T0StopsGame_IsolatesFault_AndBlocksReopen()
        {
            var failure = new InvalidOperationException("SimulatedProviderReturnFault");
            var faultyProvider = new ControlledLeaseProvider(() => throw failure);
            yield return LoadActiveAutoRange(faultyProvider);
            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            yield return StartProgressingFlight();

            FlightRaceSample atT0 = DisposeAndAssertBoundary();
            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.IsFalse(_entry.IsReady);
            Assert.IsFalse(_probe.ArrowRoot.gameObject.activeSelf);
            Assert.IsNull(RenderSettings.sun);
            Assert.AreEqual(0, faultyProvider.ReleaseAttempts);

            yield return AssertNothingProgresses(atT0);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);

            TrackedLeaseEntry lease = ledger.Leases[0];
            Assert.AreEqual(ScopeTeardownState.Faulted, ledger.ShutdownHandle.State);
            Assert.AreEqual(1, ledger.ShutdownHandle.UnreturnedLeaseCount);
            Assert.AreEqual(1, ledger.ShutdownHandle.Faults.Count);
            Assert.AreEqual("MapLease", ledger.ShutdownHandle.Faults[0].ResourceId);
            Assert.AreSame(failure, ledger.ShutdownHandle.Faults[0].Exception, "미반환 사유 원문");
            Assert.AreSame(failure, lease.FaultException);
            Assert.IsFalse(lease.HasReturned);
            Assert.AreEqual(1, faultyProvider.ReleaseAttempts);
            Assert.AreEqual(0, faultyProvider.SuccessfulReleases);
            Assert.IsFalse(_entry.IsReady);
            Assert.IsTrue(ScopeGenerationLedger.IsKeyBlockedByUnreturnedFault("ForestRange"));
        }

        [UnityTest]
        public IEnumerator AutoFlight_FacilityAlreadyClosingDuringFullShutdown_JoinsLedgerWithoutDoubleDispose()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveAutoRange(provider);
            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            TrackedScopeEntry facilityEntry = ledger.ChildScopes[0];
            var openingHandle = (FacilityOpeningHandle)facilityEntry.Scope.Container.Resolve<IFacilityOpeningHandle>();
            yield return StartProgressingFlight();

            // A가 이미 닫히는 도중 전체 맵 종료가 합류하는 경합 (§5.2, §7.5)
            FlightRaceSample beforeClosing = _probe.Read();
            ledger.CloseChildScopeSync(facilityEntry);
            Assert.IsTrue(facilityEntry.IsDisposed);
            Assert.IsTrue(facilityEntry.Host, "A의 실물 소멸이 끝나기 전에 합류해야 합니다.");
            Assert.AreEqual(1, openingHandle.DisposeCount);
            Assert.IsTrue(_probe.Flight.IsFlying, "A만 닫을 때 공용 비행은 계속됩니다.");
            Assert.AreEqual(0, _probe.T0StartCount);

            FlightRaceSample atT0 = DisposeAndAssertBoundary();
            Assert.AreEqual(beforeClosing, atT0);
            Assert.AreEqual(1, openingHandle.DisposeCount);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.AreEqual(ScopeTeardownState.PendingDeferredDestroy, ledger.ShutdownHandle.State);
            Assert.AreEqual(1, ledger.ShutdownHandle.UnreturnedLeaseCount);
            Assert.AreEqual(0, provider.ReleaseAttempts);

            yield return AssertNothingProgresses(atT0);
            Assert.IsTrue(facilityEntry.Host == null);
            Assert.AreEqual(1, openingHandle.DisposeCount);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(1, provider.ReleaseAttempts);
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

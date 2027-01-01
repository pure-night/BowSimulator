using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using BowSimulator.Composition;
using BowSimulator.Core;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Unit1Flight
{
    public sealed class Unit1FlightCancellationBoundaryPlayModeTests
    {
        private const int MaxReadyFrames = 60;
        private const int MaxTeardownFrames = 60;
        private const float MaxFlightWaitSeconds = 2.0f;

        private Scene _previousScene;
        private Scene _loadedScene;
        private GameManager _manager;
        private RangePreferences _preferences;
        private Unit1FlightCallbackLeaseProvider _provider;
        private string _prefsPrefix;

        private readonly List<ScoreSession> _createdScoreSessions = new List<ScoreSession>();
        private readonly List<ScoreSession> _launchedScoreSessions = new List<ScoreSession>();
        private readonly List<ScoreSession> _insertedScoreSessions = new List<ScoreSession>();
        private readonly List<ArrowFlightController> _startedFlights = new List<ArrowFlightController>();
        private readonly List<ArrowSurfaceRegistry> _createdRegistries = new List<ArrowSurfaceRegistry>();
        private readonly List<WeaponExecutionSession> _createdWeaponSessions = new List<WeaponExecutionSession>();
        private readonly List<WeaponExecutionSession> _releasedWeaponSessions = new List<WeaponExecutionSession>();

        private InputActionMap _leftInputMap;
        private InputActionMap _rightInputMap;
        private bool _isSubscribed;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _previousScene = SceneManager.GetActiveScene();
            _loadedScene = default;
            _manager = null;
            _provider = null;
            _leftInputMap = null;
            _rightInputMap = null;
            _prefsPrefix = "Unit1Cancel." + Guid.NewGuid().ToString("N") + ".";
            _preferences = new RangePreferences(_prefsPrefix);

            _createdScoreSessions.Clear();
            _launchedScoreSessions.Clear();
            _insertedScoreSessions.Clear();
            _startedFlights.Clear();
            _createdRegistries.Clear();
            _createdWeaponSessions.Clear();
            _releasedWeaponSessions.Clear();

            SubscribeStaticContracts();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeStaticContracts();

            if (_provider != null)
            {
                _provider.DisposeRegistration();
            }

            if (_manager != null)
            {
                _manager.Dispose();
                _manager = null;
            }

            _provider = null;
            _leftInputMap = null;
            _rightInputMap = null;

            _createdScoreSessions.Clear();
            _launchedScoreSessions.Clear();
            _insertedScoreSessions.Clear();
            _startedFlights.Clear();
            _createdRegistries.Clear();
            _createdWeaponSessions.Clear();
            _releasedWeaponSessions.Clear();

            if (_previousScene.IsValid() && _previousScene.isLoaded)
            {
                SceneManager.SetActiveScene(_previousScene);
            }

            if (_loadedScene.IsValid() && _loadedScene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_loadedScene);
            }

            if (!string.IsNullOrEmpty(_prefsPrefix))
            {
                PlayerPrefs.DeleteKey(_prefsPrefix + RangePreferences.GuideKey);
                for (int i = 0; i < RangePreferences.Count; i++)
                {
                    PlayerPrefs.DeleteKey(_prefsPrefix + RangePreferences.Key((RangeOption)i));
                }

                PlayerPrefs.Save();
            }

            _preferences = null;
        }

        [UnityTest]
        public IEnumerator PositiveControl_BindProviderAutoFlight_BeforeShutdown_FlightRegistrationAndInputAreAlive()
        {
            Assert.IsTrue(_preferences.Set(RangeOption.DrawCentimeters, 57));
            yield return LoadActiveAutoRangeWithCallbackProvider();

            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            FieldArrowManager field = arrows.FieldManager;
            ArrowSurfaceRegistry registry = _createdRegistries[0];

            Assert.IsNotNull(range);
            Assert.IsNotNull(oldScore);
            Assert.IsTrue(_provider.HasReceivedToken);
            Assert.AreEqual(1, _createdWeaponSessions.Count);
            Assert.AreEqual(57, _createdWeaponSessions[0].PersonalDrawSettings.ActiveMaxDrawCm);
            Assert.IsNotNull(_leftInputMap);
            Assert.IsNotNull(_rightInputMap);
            Assert.IsTrue(_leftInputMap.enabled);
            Assert.IsTrue(_rightInputMap.enabled);
            Assert.Greater(registry.SurfaceCount, 0);
            Assert.Greater(registry.IgnoredCount, 0);
            Assert.Greater(arrows.BoundSurfaceCount, 0);
            Assert.Greater(arrows.PoolCapacity, 0);

            int launchedEventCount = 0;
            int impactedEventCount = 0;
            arrows.OnArrowLaunched += (_, _) => launchedEventCount++;
            arrows.OnArrowImpacted += (_, _) => impactedEventCount++;

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 1.5f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.Greater(arrowId, 0);
            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));
            Assert.IsTrue(flight.IsFlying);
            Assert.IsFalse(flight.UseManualStepping);
            Assert.IsFalse(field.UseManualTick);
            Assert.IsTrue(arrowRoot.gameObject.activeSelf);

            int droppedId = arrows.SpawnDroppedArrowForTest(new Vector3(0.5f, 1.0f, 1.5f), Quaternion.identity);
            Assert.Greater(droppedId, 0);
            Assert.GreaterOrEqual(field.TotalTrackedCount, 2);

            float waitedSeconds = 0f;
            while (oldScore.Entries == 0 && waitedSeconds < MaxFlightWaitSeconds)
            {
                waitedSeconds += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.Greater(flight.SimulatedFlightTime, 0f);
            Assert.GreaterOrEqual(flight.ImpactCount, 1);
            Assert.AreEqual(1, launchedEventCount);
            Assert.GreaterOrEqual(impactedEventCount, 1);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);
            Assert.IsTrue(field.TryGetArrowSnapshot(arrowId, out FieldArrowSnapshot snapshot));
            Assert.AreEqual(FieldArrowState.Embedded, snapshot.State);

            Task<ScopeTeardownState> closeTask = _manager.CloseAsync();
            yield return WaitForTaskCompletionFinite(closeTask);

            Assert.AreEqual(ScopeTeardownState.Completed, closeTask.Result);
            Assert.AreEqual(1, _provider.CancellationCallbackCount);
            Assert.AreEqual(1, _provider.ReleaseAttempts);
            Assert.AreEqual(1, _provider.SuccessfulReleases);
            Assert.IsTrue(arrowRoot == null);
            Assert.IsFalse(_leftInputMap.enabled);
            Assert.IsFalse(_rightInputMap.enabled);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);

            oldScore = null;
            registry = null;
        }

        [UnityTest]
        public IEnumerator ProviderCancellationCallback_BlocksFlightStepSimulationLaunchRegistrationInputAndNotificationsBeforeDispose()
        {
            yield return LoadActiveAutoRangeWithCallbackProvider();

            ScopeGenerationLedger ledger = _manager.ActiveLedger;
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            FieldArrowManager field = arrows.FieldManager;
            ArrowSurfaceRegistry registry = _createdRegistries[0];

            Transform targetFace = range.GetTargetFace(0);
            ArrowSurfaceCollider targetSurface = range.GetComponentInChildren<ArrowSurfaceCollider>(true);
            Assert.IsNotNull(targetSurface);
            Collider targetCollider = targetSurface.GetComponent<Collider>();
            Assert.IsNotNull(targetCollider);

            ArrowLaunchParams shotParams = new ArrowLaunchParams(
                targetFace.position + (targetFace.forward * 1.2f),
                -targetFace.forward,
                48f);

            int arrowId = arrows.FireArrowForTest(shotParams, overrideHasAssist: false);
            Assert.Greater(arrowId, 0);
            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));
            Assert.IsTrue(flight.IsFlying);
            Assert.IsFalse(flight.UseManualStepping);
            Assert.IsFalse(field.UseManualTick);
            Assert.IsTrue(arrowRoot.gameObject.activeSelf);
            Assert.IsTrue(_leftInputMap.enabled);
            Assert.IsTrue(_rightInputMap.enabled);

            TrailRenderer trail = arrowRoot.GetComponentInChildren<TrailRenderer>(true);
            Assert.IsNotNull(trail);
            Assert.IsTrue(trail.emitting);

            int postT0FirstImpacts = 0;
            int postT0AnyImpacts = 0;
            int postT0FlightEnds = 0;
            int postT0ArrowLaunched = 0;
            int postT0ArrowImpacted = 0;
            int postT0FieldStateChanged = 0;
            int postT0FieldRemoved = 0;
            int postT0ScoreChanged = 0;
            bool isShutdownTriggered = false;

            flight.OnFirstImpact += _ => { if (isShutdownTriggered) postT0FirstImpacts++; };
            flight.OnAnyImpact += _ => { if (isShutdownTriggered) postT0AnyImpacts++; };
            flight.OnFlightEnded += _ => { if (isShutdownTriggered) postT0FlightEnds++; };
            arrows.OnArrowLaunched += (_, _) => { if (isShutdownTriggered) postT0ArrowLaunched++; };
            arrows.OnArrowImpacted += (_, _) => { if (isShutdownTriggered) postT0ArrowImpacted++; };
            field.OnArrowStateChanged += (_, _) => { if (isShutdownTriggered) postT0FieldStateChanged++; };
            field.OnArrowRemoved += _ => { if (isShutdownTriggered) postT0FieldRemoved++; };
            oldScore.OnChanged += () => { if (isShutdownTriggered) postT0ScoreChanged++; };

            int launchedAtT0 = _launchedScoreSessions.Count;
            int startedFlightsAtT0 = _startedFlights.Count;
            int insertedAtT0 = _insertedScoreSessions.Count;

            bool isFlightBlockedInCallback = false;
            bool isFlightFlyingInCallback = true;
            bool isFlightEnabledInCallback = true;
            bool isFieldBlockedInCallback = false;
            bool isFieldEnabledInCallback = true;
            bool isArrowRootActiveInCallback = true;
            bool isArrowRootAliveBeforeDispose = false;
            bool isTrailEmittingInCallback = true;
            bool isTrailEnabledInCallback = true;
            bool isLeftInputEnabledInCallback = true;
            bool isRightInputEnabledInCallback = true;
            bool isDropKinematicInCallback = false;
            bool isDropGravityInCallback = true;
            int surfaceCountInCallback = -1;
            int ignoredCountInCallback = -1;
            int boundSurfaceCountInCallback = -1;
            int activeArrowCountInCallback = -1;
            int poolCapacityInCallback = -1;
            int trackedCountInCallback = -1;

            float timeBeforeCallbackCalls = -1f;
            float timeAfterCallbackCalls = -1f;
            int impactsBeforeCallbackCalls = -1;
            int impactsAfterCallbackCalls = -1;
            Vector3 rootPosBeforeCallbackCalls = Vector3.zero;
            Vector3 rootPosAfterCallbackCalls = Vector3.zero;
            int firedIdInCallback = -1;
            int droppedIdInCallback = -1;
            int embeddedIdInCallback = -1;
            int fieldHeldIdInCallback = -1;
            int surfaceCountAfterCallback = -1;
            int ignoredCountAfterCallback = -1;
            int trackedCountAfterCallback = -1;
            int activeArrowCountAfterCallback = -1;
            int poolCapacityAfterCallback = -1;
            bool isDropKinematicAfterCallback = false;
            bool isDropGravityAfterCallback = true;

            _provider.OnTokenCancelled += () =>
            {
                // CancelAllSources 시점: HandleBeforeT0 직후, GameFlow.Dispose 이전
                isFlightBlockedInCallback = flight.IsShutdownBlocked;
                isFlightFlyingInCallback = flight.IsFlying;
                isFlightEnabledInCallback = flight.enabled;
                isFieldBlockedInCallback = field.IsShutdownBlocked;
                isFieldEnabledInCallback = field.enabled;
                isArrowRootAliveBeforeDispose = arrowRoot != null;
                isArrowRootActiveInCallback = arrowRoot != null && arrowRoot.gameObject.activeSelf;
                isTrailEmittingInCallback = trail != null && trail.emitting;
                isTrailEnabledInCallback = trail != null && trail.enabled;
                isLeftInputEnabledInCallback = _leftInputMap != null && _leftInputMap.enabled;
                isRightInputEnabledInCallback = _rightInputMap != null && _rightInputMap.enabled;
                isDropKinematicInCallback = flight.DropRigidbody == null || flight.DropRigidbody.isKinematic;
                isDropGravityInCallback = flight.DropRigidbody != null && flight.DropRigidbody.useGravity;
                surfaceCountInCallback = registry.SurfaceCount;
                ignoredCountInCallback = registry.IgnoredCount;
                boundSurfaceCountInCallback = arrows.BoundSurfaceCount;
                activeArrowCountInCallback = arrows.ActiveArrowCount;
                poolCapacityInCallback = arrows.PoolCapacity;
                trackedCountInCallback = field.TotalTrackedCount;

                timeBeforeCallbackCalls = flight.SimulatedFlightTime;
                impactsBeforeCallbackCalls = flight.ImpactCount;
                rootPosBeforeCallbackCalls = arrowRoot != null ? arrowRoot.position : Vector3.zero;

                // 보관 참조로 비행·현장·발사·등록·물리·표면/무시 재등록 시도
                flight.StepFlight(0.05f);
                flight.Launch(shotParams);
                flight.SetDropPhysicsActive(true, Vector3.one);
                arrows.StepSimulation(0.05f);
                firedIdInCallback = arrows.FireArrowForTest(shotParams, overrideHasAssist: false);
                droppedIdInCallback = arrows.SpawnDroppedArrowForTest(new Vector3(0.5f, 1.0f, 1.5f), Quaternion.identity);
                embeddedIdInCallback = arrows.SpawnEmbeddedArrowForTest(new Vector3(0.5f, 1.0f, 1.5f), Quaternion.identity);
                fieldHeldIdInCallback = field.RegisterHeldArrow(flight, arrowRoot);
                field.Tick(0.05f);
                registry.RegisterIgnored(targetCollider);
                registry.RegisterSurface(targetCollider, targetSurface);

                timeAfterCallbackCalls = flight.SimulatedFlightTime;
                impactsAfterCallbackCalls = flight.ImpactCount;
                rootPosAfterCallbackCalls = arrowRoot != null ? arrowRoot.position : Vector3.zero;
                surfaceCountAfterCallback = registry.SurfaceCount;
                ignoredCountAfterCallback = registry.IgnoredCount;
                trackedCountAfterCallback = field.TotalTrackedCount;
                activeArrowCountAfterCallback = arrows.ActiveArrowCount;
                poolCapacityAfterCallback = arrows.PoolCapacity;
                isDropKinematicAfterCallback = flight.DropRigidbody == null || flight.DropRigidbody.isKinematic;
                isDropGravityAfterCallback = flight.DropRigidbody != null && flight.DropRigidbody.useGravity;

                // 취소 콜백 내 재진입 Dispose 중복 호출
                _manager.Dispose();
            };

            isShutdownTriggered = true;
            Task<ScopeTeardownState> closeTask = _manager.CloseAsync();

            Assert.AreEqual(1, _provider.CancellationCallbackCount);

            // 1) 취소 콜백 진입 시점에 이미 차단 완료, 단 실물 파괴는 Dispose 단일 소유 유지
            Assert.IsTrue(isArrowRootAliveBeforeDispose, "실물 화살은 Dispose 이전 취소 콜백 시점에 선행 파괴되지 않아야 합니다.");
            Assert.IsTrue(isFlightBlockedInCallback, "CancelAllSources 이전에 flight.IsShutdownBlocked가 true여야 합니다.");
            Assert.IsFalse(isFlightFlyingInCallback, "CancelAllSources 이전에 flight.IsFlying이 false여야 합니다.");
            Assert.IsFalse(isFlightEnabledInCallback, "CancelAllSources 이전에 flight.enabled가 false여야 합니다.");
            Assert.IsTrue(isFieldBlockedInCallback, "CancelAllSources 이전에 field.IsShutdownBlocked가 true여야 합니다.");
            Assert.IsFalse(isFieldEnabledInCallback, "CancelAllSources 이전에 field.enabled가 false여야 합니다.");
            Assert.IsFalse(isArrowRootActiveInCallback, "CancelAllSources 이전에 화살 루트가 비활성화되어야 합니다.");
            Assert.IsFalse(isTrailEmittingInCallback, "CancelAllSources 이전에 잔상 방출이 중지되어야 합니다.");
            Assert.IsFalse(isTrailEnabledInCallback, "CancelAllSources 이전에 잔상 렌더러가 비활성화되어야 합니다.");
            Assert.IsFalse(isLeftInputEnabledInCallback, "CancelAllSources 이전에 왼손 입력 맵이 비활성화되어야 합니다.");
            Assert.IsFalse(isRightInputEnabledInCallback, "CancelAllSources 이전에 오른손 입력 맵이 비활성화되어야 합니다.");
            Assert.IsTrue(isDropKinematicInCallback);
            Assert.IsFalse(isDropGravityInCallback);
            Assert.AreEqual(0, surfaceCountInCallback, "CancelAllSources 이전에 표면 등록이 0이어야 합니다.");
            Assert.AreEqual(0, ignoredCountInCallback, "CancelAllSources 이전에 무시 충돌체 등록이 0이어야 합니다.");
            Assert.AreEqual(0, boundSurfaceCountInCallback, "CancelAllSources 이전에 바인더 표면 수가 0이어야 합니다.");
            Assert.AreEqual(0, activeArrowCountInCallback, "CancelAllSources 이전에 활성 화살 수가 0이어야 합니다.");
            Assert.AreEqual(0, poolCapacityInCallback, "CancelAllSources 이전에 풀 노출 용량이 0이어야 합니다.");
            Assert.AreEqual(0, trackedCountInCallback, "CancelAllSources 이전에 현장 추적 수가 0이어야 합니다.");

            // 2) 취소 콜백 내부 호출 시도 결과 전부 차단(시간·위치·접촉·등록·통지·점수 증가 0)
            Assert.AreEqual(0, firedIdInCallback, "취소 콜백 내 FireArrowForTest는 0을 반환해야 합니다.");
            Assert.AreEqual(0, droppedIdInCallback, "취소 콜백 내 SpawnDroppedArrowForTest는 0을 반환해야 합니다.");
            Assert.AreEqual(0, embeddedIdInCallback, "취소 콜백 내 SpawnEmbeddedArrowForTest는 0을 반환해야 합니다.");
            Assert.AreEqual(0, fieldHeldIdInCallback, "취소 콜백 내 RegisterHeldArrow는 0을 반환해야 합니다.");
            Assert.AreEqual(timeBeforeCallbackCalls, timeAfterCallbackCalls, "취소 콜백 내 비행 시각이 증가하지 않아야 합니다.");
            Assert.AreEqual(impactsBeforeCallbackCalls, impactsAfterCallbackCalls, "취소 콜백 내 충돌 수가 증가하지 않아야 합니다.");
            Assert.AreEqual(rootPosBeforeCallbackCalls, rootPosAfterCallbackCalls, "취소 콜백 내 화살 위치가 이동하지 않아야 합니다.");
            Assert.AreEqual(0, surfaceCountAfterCallback, "취소 콜백 내 표면 재등록이 차단되어야 합니다.");
            Assert.AreEqual(0, ignoredCountAfterCallback, "취소 콜백 내 무시 충돌체 재등록이 차단되어야 합니다.");
            Assert.AreEqual(0, trackedCountAfterCallback);
            Assert.AreEqual(0, activeArrowCountAfterCallback);
            Assert.AreEqual(0, poolCapacityAfterCallback);
            Assert.IsTrue(isDropKinematicAfterCallback);
            Assert.IsFalse(isDropGravityAfterCallback);

            Assert.AreEqual(0, postT0FirstImpacts);
            Assert.AreEqual(0, postT0AnyImpacts);
            Assert.AreEqual(0, postT0FlightEnds);
            Assert.AreEqual(0, postT0ArrowLaunched);
            Assert.AreEqual(0, postT0ArrowImpacted);
            Assert.AreEqual(0, postT0FieldStateChanged);
            Assert.AreEqual(0, postT0FieldRemoved);
            Assert.AreEqual(0, postT0ScoreChanged);
            Assert.AreEqual(launchedAtT0, _launchedScoreSessions.Count);
            Assert.AreEqual(startedFlightsAtT0, _startedFlights.Count);
            Assert.AreEqual(insertedAtT0, _insertedScoreSessions.Count);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.AreEqual(0, oldScore.Total);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);

            // 3) 기존 Dispose 단일 소유 파괴 및 T1 유한 완료 확인
            yield return WaitForTaskCompletionFinite(closeTask);

            Assert.AreEqual(ScopeTeardownState.Completed, closeTask.Result);
            Assert.IsTrue(arrowRoot == null, "Dispose 이후 화살 실물이 누락 없이 파괴되어야 합니다.");
            Assert.AreEqual(1, _provider.ReleaseAttempts);
            Assert.AreEqual(1, _provider.SuccessfulReleases);
            Assert.AreEqual(0, ledger.ShutdownHandle.UnreturnedLeaseCount);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(0, postT0AnyImpacts);
            Assert.AreEqual(0, postT0FlightEnds);
            Assert.AreEqual(0, postT0ArrowImpacted);
            Assert.AreEqual(0, postT0ScoreChanged);

            oldScore = null;
            registry = null;
        }

        [UnityTest]
        public IEnumerator ProviderCancellationCallback_DuringActiveStepFlightImpactStack_BlocksReenteredCallsAndRemainingStack()
        {
            yield return LoadActiveAutoRangeWithCallbackProvider();

            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            FieldArrowManager field = arrows.FieldManager;
            ArrowSurfaceRegistry registry = _createdRegistries[0];

            Transform targetFace = range.GetTargetFace(0);
            ArrowLaunchParams shotParams = new ArrowLaunchParams(
                targetFace.position + (targetFace.forward * 1.5f),
                -targetFace.forward,
                48f);

            int arrowId = arrows.FireArrowForTest(shotParams, overrideHasAssist: false);
            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));

            bool hasTriggeredImpactDispose = false;
            float timeAtImpactT0 = -1f;
            float timeAfterCallback = -1f;
            int firedIdInCallback = -1;
            int droppedIdInCallback = -1;
            int anyImpactAfterDispose = 0;
            int flightEndAfterDispose = 0;
            int arrowImpactedAfterDispose = 0;
            int fieldRemovedAfterDispose = 0;
            Task<ScopeTeardownState> closeTask = null;

            _provider.OnTokenCancelled += () =>
            {
                timeAtImpactT0 = flight.SimulatedFlightTime;
                flight.StepFlight(0.05f);
                arrows.StepSimulation(0.05f);
                firedIdInCallback = arrows.FireArrowForTest(shotParams, overrideHasAssist: false);
                droppedIdInCallback = arrows.SpawnDroppedArrowForTest(new Vector3(0.5f, 1.0f, 1.5f), Quaternion.identity);
                timeAfterCallback = flight.SimulatedFlightTime;
            };

            flight.OnFirstImpact += _ =>
            {
                hasTriggeredImpactDispose = true;
                closeTask = _manager.CloseAsync();
            };
            flight.OnAnyImpact += _ => { if (hasTriggeredImpactDispose) anyImpactAfterDispose++; };
            flight.OnFlightEnded += _ => { if (hasTriggeredImpactDispose) flightEndAfterDispose++; };
            arrows.OnArrowImpacted += (_, _) => { if (hasTriggeredImpactDispose) arrowImpactedAfterDispose++; };
            field.OnArrowRemoved += _ => { if (hasTriggeredImpactDispose) fieldRemovedAfterDispose++; };

            float waitedSeconds = 0f;
            while (!hasTriggeredImpactDispose && waitedSeconds < MaxFlightWaitSeconds)
            {
                waitedSeconds += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredImpactDispose);
            Assert.IsNotNull(closeTask);
            Assert.AreEqual(1, _provider.CancellationCallbackCount);
            Assert.AreEqual(timeAtImpactT0, timeAfterCallback);
            Assert.AreEqual(0, firedIdInCallback);
            Assert.AreEqual(0, droppedIdInCallback);
            Assert.AreEqual(0, anyImpactAfterDispose);
            Assert.AreEqual(0, flightEndAfterDispose);
            Assert.AreEqual(0, arrowImpactedAfterDispose);
            Assert.AreEqual(0, fieldRemovedAfterDispose);
            Assert.AreEqual(0, _insertedScoreSessions.Count);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(0, registry.SurfaceCount);
            Assert.AreEqual(0, registry.IgnoredCount);

            yield return WaitForTaskCompletionFinite(closeTask);

            Assert.AreEqual(ScopeTeardownState.Completed, closeTask.Result);
            Assert.IsTrue(arrowRoot == null);
            Assert.AreEqual(1, _provider.SuccessfulReleases);
            Assert.AreEqual(0, oldScore.Entries);

            oldScore = null;
            registry = null;
        }

        [UnityTest]
        public IEnumerator ProviderCancellationCallback_DuringScoreChanged_PreservesRecordedShotAndBlocksSubsequentWork()
        {
            yield return LoadActiveAutoRangeWithCallbackProvider();

            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            FieldArrowManager field = arrows.FieldManager;

            Transform targetFace = range.GetTargetFace(0);
            ArrowLaunchParams shotParams = new ArrowLaunchParams(
                targetFace.position + (targetFace.forward * 1.5f),
                -targetFace.forward,
                48f);

            int arrowId = arrows.FireArrowForTest(shotParams, overrideHasAssist: false);
            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));

            bool hasTriggeredScoreDispose = false;
            int firedIdInCallback = -1;
            int arrowImpactedAfterDispose = 0;
            int flightEndAfterDispose = 0;
            int fieldStateAfterDispose = 0;
            Task<ScopeTeardownState> closeTask = null;

            _provider.OnTokenCancelled += () =>
            {
                oldScore.Clear();
                flight.StepFlight(0.05f);
                arrows.StepSimulation(0.05f);
                firedIdInCallback = arrows.FireArrowForTest(shotParams, overrideHasAssist: false);
            };

            oldScore.OnChanged += () =>
            {
                if (oldScore.Entries == 1 && !hasTriggeredScoreDispose)
                {
                    hasTriggeredScoreDispose = true;
                    closeTask = _manager.CloseAsync();
                }
            };
            arrows.OnArrowImpacted += (_, _) => { if (hasTriggeredScoreDispose) arrowImpactedAfterDispose++; };
            flight.OnFlightEnded += _ => { if (hasTriggeredScoreDispose) flightEndAfterDispose++; };
            field.OnArrowStateChanged += (_, _) => { if (hasTriggeredScoreDispose) fieldStateAfterDispose++; };

            float waitedSeconds = 0f;
            while (!hasTriggeredScoreDispose && waitedSeconds < MaxFlightWaitSeconds)
            {
                waitedSeconds += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredScoreDispose);
            Assert.IsNotNull(closeTask);
            Assert.AreEqual(1, _provider.CancellationCallbackCount);
            Assert.AreEqual(0, firedIdInCallback);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);
            Assert.AreEqual(0, arrowImpactedAfterDispose);
            Assert.AreEqual(0, flightEndAfterDispose);
            Assert.AreEqual(0, fieldStateAfterDispose);

            yield return WaitForTaskCompletionFinite(closeTask);

            Assert.AreEqual(ScopeTeardownState.Completed, closeTask.Result);
            Assert.IsTrue(arrowRoot == null);
            Assert.AreEqual(1, _provider.SuccessfulReleases);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);

            oldScore = null;
        }

        [UnityTest]
        public IEnumerator GameFlow_PreferencesOnChangedFirstSubscriberDisposes_BlocksHandleOptionReinitAndPreservesInitial57()
        {
            Assert.IsTrue(_preferences.Set(RangeOption.DrawCentimeters, 57));

            bool isFrontDisposeArmed = false;
            bool hasTriggeredFrontDispose = false;
            Task<ScopeTeardownState> closeTask = null;

            // BindPreferences 이전에 첫 구독자를 연결해 P1-1 진행 중 통지 종료 경로를 재현한다.
            _preferences.OnChanged += option =>
            {
                if (!isFrontDisposeArmed || option != RangeOption.DrawCentimeters)
                {
                    return;
                }

                isFrontDisposeArmed = false;
                hasTriggeredFrontDispose = true;
                closeTask = _manager.CloseAsync();
            };

            yield return LoadActiveAutoRangeWithCallbackProvider();

            // 양성 대조: 초기 설정 57cm가 동일 최초 세션에 정상 적용되었는지 확인
            Assert.AreEqual(1, _createdWeaponSessions.Count);
            Assert.AreEqual(0, _releasedWeaponSessions.Count);
            Assert.AreEqual(57, _createdWeaponSessions[0].PersonalDrawSettings.ActiveMaxDrawCm);

            // 첫 구독자가 종료한 뒤 같은 호출 목록의 GameFlow.HandleOption이 무기 세션을 재생성하지 않아야 한다.
            isFrontDisposeArmed = true;
            Assert.IsTrue(_preferences.Set(RangeOption.DrawCentimeters, 60));

            Assert.IsTrue(hasTriggeredFrontDispose);
            Assert.IsNotNull(closeTask);
            Assert.AreEqual(1, _createdWeaponSessions.Count, "종료 뒤 GameFlow.HandleOption이 무기 세션을 재생성하면 안 됩니다.");
            Assert.AreEqual(1, _releasedWeaponSessions.Count);

            bool hasThrownAfterDispose = false;
            try
            {
                _manager.Tick(
                    HandSample.Disconnected,
                    HandSample.Disconnected,
                    Pose.identity,
                    Pose.identity,
                    canPlay: false,
                    now: 0.0,
                    dt: 0.016f);
            }
            catch (InvalidOperationException)
            {
                hasThrownAfterDispose = true;
            }

            Assert.IsTrue(hasThrownAfterDispose);

            yield return WaitForTaskCompletionFinite(closeTask);

            Assert.AreEqual(ScopeTeardownState.Completed, closeTask.Result);
            Assert.AreEqual(1, _provider.SuccessfulReleases);
        }

        private IEnumerator LoadActiveAutoRangeWithCallbackProvider()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= HandleSceneLoaded;

            int waitedFrames = 0;
            while (_manager != null && !_manager.IsReady && waitedFrames < MaxReadyFrames)
            {
                waitedFrames++;
                yield return null;
            }

            Assert.IsNotNull(_manager);
            Assert.IsNotNull(_provider);
            Assert.IsTrue(_manager.IsReady);
        }

        private IEnumerator WaitForTaskCompletionFinite(Task<ScopeTeardownState> task)
        {
            int waitedFrames = 0;
            while (!task.IsCompleted && waitedFrames < MaxTeardownFrames)
            {
                waitedFrames++;
                yield return null;
            }

            Assert.IsTrue(task.IsCompleted, "종료 작업이 유한 프레임 내에 완료되어야 합니다.");
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "ForestRange")
            {
                return;
            }

            _loadedScene = scene;
            SceneManager.SetActiveScene(scene);

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameManager candidate = roots[i].GetComponentInChildren<GameManager>(true);
                if (candidate == null)
                {
                    continue;
                }

                _manager = candidate;
                _provider = new Unit1FlightCallbackLeaseProvider(_manager);
                _manager.BindPreferences(_preferences);
                _manager.BindProvider(_provider);
                return;
            }
        }

        private RangeVisual FindRangeVisualInLoadedScene()
        {
            GameObject[] roots = _loadedScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                RangeVisual found = roots[i].GetComponentInChildren<RangeVisual>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private void SubscribeStaticContracts()
        {
            if (_isSubscribed)
            {
                return;
            }

            _isSubscribed = true;
            ScoreSession.OnSessionCreated += HandleScoreSessionCreated;
            ScoreSession.OnShotLaunched += HandleShotLaunched;
            ScoreSession.OnRecordInserted += HandleRecordInserted;
            ArrowFlightController.OnFlightStarted += HandleFlightStarted;
            ArrowSurfaceRegistry.OnRegistryCreated += HandleRegistryCreated;
            HandActions.OnMapCreated += HandleInputMapCreated;
            WeaponControllerBehaviour.OnSessionCreated += HandleWeaponSessionCreated;
            WeaponControllerBehaviour.OnSessionReleased += HandleWeaponSessionReleased;
        }

        private void UnsubscribeStaticContracts()
        {
            if (!_isSubscribed)
            {
                return;
            }

            _isSubscribed = false;
            ScoreSession.OnSessionCreated -= HandleScoreSessionCreated;
            ScoreSession.OnShotLaunched -= HandleShotLaunched;
            ScoreSession.OnRecordInserted -= HandleRecordInserted;
            ArrowFlightController.OnFlightStarted -= HandleFlightStarted;
            ArrowSurfaceRegistry.OnRegistryCreated -= HandleRegistryCreated;
            HandActions.OnMapCreated -= HandleInputMapCreated;
            WeaponControllerBehaviour.OnSessionCreated -= HandleWeaponSessionCreated;
            WeaponControllerBehaviour.OnSessionReleased -= HandleWeaponSessionReleased;
        }

        private void HandleScoreSessionCreated(ScoreSession session) => _createdScoreSessions.Add(session);
        private void HandleShotLaunched(ScoreSession session) => _launchedScoreSessions.Add(session);
        private void HandleRecordInserted(ScoreSession session) => _insertedScoreSessions.Add(session);
        private void HandleFlightStarted(ArrowFlightController controller) => _startedFlights.Add(controller);
        private void HandleRegistryCreated(ArrowSurfaceRegistry registry) => _createdRegistries.Add(registry);

        private void HandleInputMapCreated(InputActionMap map, bool isLeft)
        {
            if (isLeft)
            {
                _leftInputMap = map;
            }
            else
            {
                _rightInputMap = map;
            }
        }

        private void HandleWeaponSessionCreated(WeaponExecutionSession session) => _createdWeaponSessions.Add(session);
        private void HandleWeaponSessionReleased(WeaponExecutionSession session) => _releasedWeaponSessions.Add(session);
    }
}

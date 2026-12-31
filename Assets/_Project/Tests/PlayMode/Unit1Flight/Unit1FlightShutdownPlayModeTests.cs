using System;
using System.Collections;
using System.Collections.Generic;
using BowSimulator.Core;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Unit1Flight
{
    public sealed class Unit1FlightShutdownPlayModeTests
    {
        private Scene _previousScene;
        private Scene _loadedScene;
        private GameManager _manager;
        private RangePreferences _preferences;
        private string _prefsPrefix;

        private readonly List<ScoreSession> _createdSessions = new List<ScoreSession>();
        private readonly List<ScoreSession> _launchedSessions = new List<ScoreSession>();
        private readonly List<ScoreSession> _insertedSessions = new List<ScoreSession>();
        private readonly List<ArrowFlightController> _startedFlights = new List<ArrowFlightController>();
        private readonly List<ArrowSurfaceRegistry> _createdRegistries = new List<ArrowSurfaceRegistry>();

        private bool _isSubscribed;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _previousScene = SceneManager.GetActiveScene();
            _loadedScene = default;
            _manager = null;
            _prefsPrefix = "Unit1Flight." + Guid.NewGuid().ToString("N") + ".";
            _preferences = new RangePreferences(_prefsPrefix);

            _createdSessions.Clear();
            _launchedSessions.Clear();
            _insertedSessions.Clear();
            _startedFlights.Clear();
            _createdRegistries.Clear();

            SubscribeStaticContracts();

            SceneManager.sceneLoaded += HandleSceneLoaded;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= HandleSceneLoaded;

            int waitedFrames = 0;
            while (_manager != null && !_manager.IsReady && waitedFrames < 60)
            {
                waitedFrames++;
                yield return null;
            }

            Assert.IsNotNull(_manager);
            Assert.IsTrue(_manager.IsReady);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeStaticContracts();

            if (_manager != null)
            {
                _manager.Dispose();
                _manager = null;
            }

            _createdSessions.Clear();
            _launchedSessions.Clear();
            _insertedSessions.Clear();
            _startedFlights.Clear();
            _createdRegistries.Clear();

            if (_previousScene.IsValid() && _previousScene.isLoaded)
            {
                SceneManager.SetActiveScene(_previousScene);
            }

            if (_loadedScene.IsValid() && _loadedScene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_loadedScene);
            }

            PlayerPrefs.DeleteKey(_prefsPrefix + RangePreferences.GuideKey);
            for (int i = 0; i < RangePreferences.Count; i++)
            {
                PlayerPrefs.DeleteKey(_prefsPrefix + RangePreferences.Key((RangeOption)i));
            }

            PlayerPrefs.Save();
            _preferences = null;
        }

        [UnityTest]
        public IEnumerator PositiveControl_AutoFlightNormalStartupSingleShotHitAndRecord_ObservedThroughContracts()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            FieldArrowManager field = arrows.FieldManager;

            Assert.IsNotNull(range);
            Assert.IsNotNull(oldScore);
            Assert.AreEqual(1, _createdRegistries.Count);
            ArrowSurfaceRegistry registry = _createdRegistries[0];
            Assert.Greater(registry.SurfaceCount, 0);
            Assert.Greater(registry.IgnoredCount, 0);
            Assert.AreEqual(1, _createdSessions.Count);
            Assert.AreSame(oldScore, _createdSessions[0]);

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.Greater(arrowId, 0);
            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));
            Assert.IsFalse(flight.UseManualStepping);
            Assert.IsFalse(field.UseManualTick);
            Assert.AreEqual(1, _launchedSessions.Count);
            Assert.AreSame(oldScore, _launchedSessions[0]);
            Assert.AreEqual(1, _startedFlights.Count);
            Assert.AreSame(flight, _startedFlights[0]);

            float waitedSeconds = 0f;
            while (oldScore.Entries == 0 && waitedSeconds < 2.0f)
            {
                waitedSeconds += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);
            Assert.AreEqual(1, _insertedSessions.Count);
            Assert.AreSame(oldScore, _insertedSessions[0]);
            Assert.IsTrue(field.TryGetArrowSnapshot(arrowId, out FieldArrowSnapshot snapshot));
            Assert.AreEqual(FieldArrowState.Embedded, snapshot.State);

            _manager.Dispose();
            _manager.Dispose();

            // 종료 시 기존 기록을 초기화하지 않아야 한다.
            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);
            Assert.AreEqual(0, arrows.ActiveArrowCount);
            Assert.AreEqual(0, arrows.PoolCapacity);
            Assert.AreEqual(0, arrows.BoundSurfaceCount);
            Assert.AreEqual(0, field.TotalTrackedCount);
            Assert.AreEqual(0, registry.SurfaceCount);
            Assert.AreEqual(0, registry.IgnoredCount);
            Assert.IsTrue(flight.IsShutdownBlocked);
            Assert.IsFalse(flight.IsFlying);
            Assert.IsFalse(arrowRoot.gameObject.activeSelf);

            yield return null;
            Assert.IsTrue(arrowRoot == null);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);

            oldScore = null;
            registry = null;
        }

        [UnityTest]
        public IEnumerator AutoFlight_DuplicateDisposeAtT0_ImmediatelyBlocksProgressionAndZeroDelayedScoreNextFrame()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            FieldArrowManager field = arrows.FieldManager;
            ArrowSurfaceRegistry registry = _createdRegistries[0];

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));
            Assert.IsTrue(flight.IsFlying);
            Assert.IsFalse(flight.UseManualStepping);
            Assert.IsFalse(field.UseManualTick);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(0, oldScore.Entries);

            TrailRenderer trail = arrowRoot.GetComponentInChildren<TrailRenderer>(true);
            Assert.IsNotNull(trail);
            Assert.IsTrue(trail.emitting);

            int postT0FirstImpacts = 0;
            int postT0AnyImpacts = 0;
            int postT0FlightEnds = 0;
            int postT0ArrowImpacts = 0;
            int postT0FieldRemovals = 0;
            int postT0ScoreChanges = 0;
            bool isDisposedMarked = false;

            flight.OnFirstImpact += _ => { if (isDisposedMarked) postT0FirstImpacts++; };
            flight.OnAnyImpact += _ => { if (isDisposedMarked) postT0AnyImpacts++; };
            flight.OnFlightEnded += _ => { if (isDisposedMarked) postT0FlightEnds++; };
            arrows.OnArrowImpacted += (_, _) => { if (isDisposedMarked) postT0ArrowImpacts++; };
            field.OnArrowRemoved += _ => { if (isDisposedMarked) postT0FieldRemovals++; };
            oldScore.OnChanged += () => { if (isDisposedMarked) postT0ScoreChanges++; };

            float timeAtT0 = flight.SimulatedFlightTime;
            int impactsAtT0 = flight.ImpactCount;
            int launchedAtT0 = _launchedSessions.Count;
            int startedAtT0 = _startedFlights.Count;
            int insertedAtT0 = _insertedSessions.Count;

            isDisposedMarked = true;
            _manager.Dispose();
            _manager.Dispose();

            // T0 즉시 차단 검증
            Assert.IsTrue(flight.IsShutdownBlocked);
            Assert.IsFalse(flight.IsFlying);
            Assert.IsFalse(flight.enabled);
            Assert.IsTrue(field.IsShutdownBlocked);
            Assert.IsFalse(field.enabled);
            Assert.AreEqual(0, field.TotalTrackedCount);
            Assert.AreEqual(0, arrows.ActiveArrowCount);
            Assert.AreEqual(0, arrows.PoolCapacity);
            Assert.AreEqual(0, arrows.PooledAvailableCount);
            Assert.AreEqual(0, arrows.BoundSurfaceCount);
            Assert.AreEqual(0, registry.SurfaceCount);
            Assert.AreEqual(0, registry.IgnoredCount);
            Assert.IsFalse(arrowRoot.gameObject.activeSelf);
            Assert.IsFalse(trail.emitting);
            Assert.IsFalse(trail.enabled);
            if (flight.DropRigidbody != null)
            {
                Assert.IsTrue(flight.DropRigidbody.isKinematic);
                Assert.IsFalse(flight.DropRigidbody.useGravity);
            }

            // T0 직후(파괴 지연 전) 수동 호출·발사·낙하 물리 전환 시도도 전부 차단
            flight.StepFlight(0.2f);
            flight.CancelFlight();
            flight.SetDropPhysicsActive(true, Vector3.one);
            arrows.StepSimulation(0.2f);
            field.Tick(0.2f);
            int blockedShotId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.AreEqual(0, blockedShotId);
            Assert.AreEqual(timeAtT0, flight.SimulatedFlightTime);
            Assert.AreEqual(impactsAtT0, flight.ImpactCount);
            if (flight.DropRigidbody != null)
            {
                Assert.IsTrue(flight.DropRigidbody.isKinematic);
                Assert.IsFalse(flight.DropRigidbody.useGravity);
            }

            // 다음 프레임 및 착탄 예상 시점(0.08s) 이후 지연 진행/통지/득점 0 확인
            yield return null;
            Assert.IsTrue(arrowRoot == null);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(0, oldScore.Total);

            yield return new WaitForSeconds(0.08f);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(0, postT0FirstImpacts);
            Assert.AreEqual(0, postT0AnyImpacts);
            Assert.AreEqual(0, postT0FlightEnds);
            Assert.AreEqual(0, postT0ArrowImpacts);
            Assert.AreEqual(0, postT0FieldRemovals);
            Assert.AreEqual(0, postT0ScoreChanges);
            Assert.AreEqual(launchedAtT0, _launchedSessions.Count);
            Assert.AreEqual(startedAtT0, _startedFlights.Count);
            Assert.AreEqual(insertedAtT0, _insertedSessions.Count);

            oldScore = null;
            registry = null;
        }

        [UnityTest]
        public IEnumerator AutoFlight_DisposeAfterAutoStepAdvanced_FreezesFlightTimeAndHasZeroDelayedEvents()
        {
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            ArrowSurfaceRegistry registry = _createdRegistries[0];

            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(new Vector3(0f, 3.0f, 2.0f), Vector3.forward, 24f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));
            Assert.IsFalse(flight.UseManualStepping);

            float waited = 0f;
            while (flight.SimulatedFlightTime <= 0f && waited < 0.5f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.Greater(flight.SimulatedFlightTime, 0f);
            Assert.IsTrue(flight.IsFlying);
            float timeAtT0 = flight.SimulatedFlightTime;

            _manager.Dispose();
            _manager.Dispose();

            Assert.IsFalse(flight.IsFlying);
            Assert.IsTrue(flight.IsShutdownBlocked);
            Assert.AreEqual(timeAtT0, flight.SimulatedFlightTime);
            Assert.AreEqual(0, arrows.ActiveArrowCount);
            Assert.AreEqual(0, registry.SurfaceCount);
            Assert.AreEqual(0, registry.IgnoredCount);
            Assert.IsFalse(arrowRoot.gameObject.activeSelf);

            yield return null;
            Assert.IsTrue(arrowRoot == null);
            yield return new WaitForSeconds(0.06f);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.AreEqual(1, oldScore.Shots);

            oldScore = null;
            registry = null;
        }

        [UnityTest]
        public IEnumerator AutoFlight_ReentrantDisposeInsideOnFirstImpactStack_HasZeroSubsequentWritesOrScore()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            FieldArrowManager field = arrows.FieldManager;
            ArrowSurfaceRegistry registry = _createdRegistries[0];

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));

            bool hasTriggeredReentrantDispose = false;
            bool isRootActiveAtT0 = true;
            bool isShutdownBlockedAtT0 = false;
            int activeAtT0 = -1;
            int poolAtT0 = -1;
            int boundAtT0 = -1;
            int trackedAtT0 = -1;
            int surfacesAtT0 = -1;
            int ignoredAtT0 = -1;
            int anyImpactAfterDispose = 0;
            int flightEndAfterDispose = 0;
            int arrowImpactedAfterDispose = 0;
            int fieldRemovedAfterDispose = 0;

            flight.OnFirstImpact += _ =>
            {
                hasTriggeredReentrantDispose = true;
                _manager.Dispose();
                _manager.Dispose();
                isRootActiveAtT0 = arrowRoot.gameObject.activeSelf;
                isShutdownBlockedAtT0 = flight.IsShutdownBlocked;
                activeAtT0 = arrows.ActiveArrowCount;
                poolAtT0 = arrows.PoolCapacity;
                boundAtT0 = arrows.BoundSurfaceCount;
                trackedAtT0 = field.TotalTrackedCount;
                surfacesAtT0 = registry.SurfaceCount;
                ignoredAtT0 = registry.IgnoredCount;
            };
            flight.OnAnyImpact += _ => { if (hasTriggeredReentrantDispose) anyImpactAfterDispose++; };
            flight.OnFlightEnded += _ => { if (hasTriggeredReentrantDispose) flightEndAfterDispose++; };
            arrows.OnArrowImpacted += (_, _) => { if (hasTriggeredReentrantDispose) arrowImpactedAfterDispose++; };
            field.OnArrowRemoved += _ => { if (hasTriggeredReentrantDispose) fieldRemovedAfterDispose++; };

            float waited = 0f;
            while (!hasTriggeredReentrantDispose && waited < 2.0f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredReentrantDispose);
            Assert.IsFalse(isRootActiveAtT0);
            Assert.IsTrue(isShutdownBlockedAtT0);
            Assert.AreEqual(0, activeAtT0);
            Assert.AreEqual(0, poolAtT0);
            Assert.AreEqual(0, boundAtT0);
            Assert.AreEqual(0, trackedAtT0);
            Assert.AreEqual(0, surfacesAtT0);
            Assert.AreEqual(0, ignoredAtT0);
            Assert.AreEqual(0, anyImpactAfterDispose);
            Assert.AreEqual(0, flightEndAfterDispose);
            Assert.AreEqual(0, arrowImpactedAfterDispose);
            Assert.AreEqual(0, fieldRemovedAfterDispose);
            Assert.AreEqual(0, _insertedSessions.Count);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.IsTrue(arrowRoot == null);

            yield return null;
            Assert.IsTrue(arrowRoot == null);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.AreEqual(0, anyImpactAfterDispose);
            Assert.AreEqual(0, flightEndAfterDispose);

            oldScore = null;
            registry = null;
        }

        [UnityTest]
        public IEnumerator AutoFlight_ReentrantDisposeInsideScoreChanged_PreservesRecordAndBlocksSubsequentCallbacks()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            FieldArrowManager field = arrows.FieldManager;
            ArrowSurfaceRegistry registry = _createdRegistries[0];

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));

            bool hasTriggeredReentrantDispose = false;
            bool isRootActiveAtT0 = true;
            int activeAtT0 = -1;
            int poolAtT0 = -1;
            int trackedAtT0 = -1;
            int surfacesAtT0 = -1;
            int ignoredAtT0 = -1;
            int arrowImpactedAfterDispose = 0;
            int flightEndAfterDispose = 0;
            int fieldStateAfterDispose = 0;

            oldScore.OnChanged += () =>
            {
                if (oldScore.Entries == 1 && !hasTriggeredReentrantDispose)
                {
                    hasTriggeredReentrantDispose = true;
                    _manager.Dispose();
                    _manager.Dispose();
                    isRootActiveAtT0 = arrowRoot.gameObject.activeSelf;
                    activeAtT0 = arrows.ActiveArrowCount;
                    poolAtT0 = arrows.PoolCapacity;
                    trackedAtT0 = field.TotalTrackedCount;
                    surfacesAtT0 = registry.SurfaceCount;
                    ignoredAtT0 = registry.IgnoredCount;
                }
            };
            arrows.OnArrowImpacted += (_, _) => { if (hasTriggeredReentrantDispose) arrowImpactedAfterDispose++; };
            flight.OnFlightEnded += _ => { if (hasTriggeredReentrantDispose) flightEndAfterDispose++; };
            field.OnArrowStateChanged += (_, _) => { if (hasTriggeredReentrantDispose) fieldStateAfterDispose++; };

            float waited = 0f;
            while (!hasTriggeredReentrantDispose && waited < 2.0f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredReentrantDispose);
            Assert.IsFalse(isRootActiveAtT0);
            Assert.AreEqual(0, activeAtT0);
            Assert.AreEqual(0, poolAtT0);
            Assert.AreEqual(0, trackedAtT0);
            Assert.AreEqual(0, surfacesAtT0);
            Assert.AreEqual(0, ignoredAtT0);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);
            Assert.AreEqual(0, arrowImpactedAfterDispose);
            Assert.AreEqual(0, flightEndAfterDispose);
            Assert.AreEqual(0, fieldStateAfterDispose);
            Assert.IsTrue(arrowRoot == null);

            yield return null;
            Assert.IsTrue(arrowRoot == null);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);

            oldScore = null;
            registry = null;
        }

        [UnityTest]
        public IEnumerator AutoFlight_DropImpactReentrantDispose_BlocksDropRigidbodyAndTrail()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            ArrowSurfaceRegistry registry = _createdRegistries[0];

            // 5 m/s, 0.03 kg -> 0.375 J (< 1 J -> Drop outcome)
            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 0.45f), -targetFace.forward, 5f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));
            TrailRenderer trail = arrowRoot.GetComponentInChildren<TrailRenderer>(true);

            bool hasTriggeredDropDispose = false;
            bool isRootActiveAtT0 = true;
            bool isTrailEmittingAtT0 = true;
            bool isTrailEnabledAtT0 = true;
            bool isDropKinematicAtT0 = false;
            bool isDropGravityAtT0 = true;
            int surfacesAtT0 = -1;
            int ignoredAtT0 = -1;
            int flightEndedAfterDispose = 0;

            flight.OnFirstImpact += info =>
            {
                Assert.AreEqual(ArrowImpactOutcome.Drop, info.Outcome);
                hasTriggeredDropDispose = true;
                _manager.Dispose();
                _manager.Dispose();
                isRootActiveAtT0 = arrowRoot.gameObject.activeSelf;
                isTrailEmittingAtT0 = trail.emitting;
                isTrailEnabledAtT0 = trail.enabled;
                isDropKinematicAtT0 = flight.DropRigidbody == null || flight.DropRigidbody.isKinematic;
                isDropGravityAtT0 = flight.DropRigidbody != null && flight.DropRigidbody.useGravity;
                surfacesAtT0 = registry.SurfaceCount;
                ignoredAtT0 = registry.IgnoredCount;
            };
            flight.OnFlightEnded += _ => { if (hasTriggeredDropDispose) flightEndedAfterDispose++; };

            float waited = 0f;
            while (!hasTriggeredDropDispose && waited < 2.0f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredDropDispose);
            Assert.IsFalse(isRootActiveAtT0);
            Assert.IsFalse(isTrailEmittingAtT0);
            Assert.IsFalse(isTrailEnabledAtT0);
            Assert.IsTrue(isDropKinematicAtT0);
            Assert.IsFalse(isDropGravityAtT0);
            Assert.AreEqual(0, surfacesAtT0);
            Assert.AreEqual(0, ignoredAtT0);
            Assert.AreEqual(0, flightEndedAfterDispose);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.IsTrue(arrowRoot == null);

            yield return null;
            Assert.IsTrue(arrowRoot == null);
            Assert.AreEqual(0, oldScore.Entries);

            oldScore = null;
            registry = null;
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
                _manager.BindPreferences(_preferences);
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
            ScoreSession.OnSessionCreated += HandleSessionCreated;
            ScoreSession.OnShotLaunched += HandleShotLaunched;
            ScoreSession.OnRecordInserted += HandleRecordInserted;
            ArrowFlightController.OnFlightStarted += HandleFlightStarted;
            ArrowSurfaceRegistry.OnRegistryCreated += HandleRegistryCreated;
        }

        private void UnsubscribeStaticContracts()
        {
            if (!_isSubscribed)
            {
                return;
            }

            _isSubscribed = false;
            ScoreSession.OnSessionCreated -= HandleSessionCreated;
            ScoreSession.OnShotLaunched -= HandleShotLaunched;
            ScoreSession.OnRecordInserted -= HandleRecordInserted;
            ArrowFlightController.OnFlightStarted -= HandleFlightStarted;
            ArrowSurfaceRegistry.OnRegistryCreated -= HandleRegistryCreated;
        }

        private void HandleSessionCreated(ScoreSession session) => _createdSessions.Add(session);
        private void HandleShotLaunched(ScoreSession session) => _launchedSessions.Add(session);
        private void HandleRecordInserted(ScoreSession session) => _insertedSessions.Add(session);
        private void HandleFlightStarted(ArrowFlightController controller) => _startedFlights.Add(controller);
        private void HandleRegistryCreated(ArrowSurfaceRegistry registry) => _createdRegistries.Add(registry);
    }
}

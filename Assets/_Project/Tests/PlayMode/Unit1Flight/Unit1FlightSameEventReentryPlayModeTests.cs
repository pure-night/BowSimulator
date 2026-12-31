using System;
using System.Collections;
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
    public sealed class Unit1FlightSameEventReentryPlayModeTests
    {
        private Scene _previousScene;
        private Scene _loadedScene;
        private GameManager _manager;
        private RangePreferences _preferences;
        private string _prefsPrefix;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _previousScene = SceneManager.GetActiveScene();
            _loadedScene = default;
            _manager = null;
            _prefsPrefix = "Unit1Reentry." + Guid.NewGuid().ToString("N") + ".";
            _preferences = new RangePreferences(_prefsPrefix);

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

            if (_manager != null)
            {
                _manager.Dispose();
                _manager = null;
            }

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
        public IEnumerator PositiveControl_AutoFlightSameEventBackSubscribers_AllFireWhenNotDisposed()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession score = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            FieldArrowManager field = arrows.FieldManager;

            int launchFront = 0;
            int launchBack = 0;
            int arrowImpactFront = 0;
            int arrowImpactBack = 0;
            int fieldStateFront = 0;
            int fieldStateBack = 0;
            int scoreFront = 0;
            int scoreBack = 0;

            arrows.OnArrowLaunched += (_, _) => launchFront++;
            arrows.OnArrowLaunched += (_, _) => launchBack++;
            arrows.OnArrowImpacted += (_, _) => arrowImpactFront++;
            arrows.OnArrowImpacted += (_, _) => arrowImpactBack++;
            field.OnArrowStateChanged += (_, state) => { if (state == FieldArrowState.Embedded) fieldStateFront++; };
            field.OnArrowStateChanged += (_, state) => { if (state == FieldArrowState.Embedded) fieldStateBack++; };
            score.OnChanged += () => scoreFront++;
            score.OnChanged += () => scoreBack++;

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out _, out ArrowFlightController flight, out _));

            int firstImpactFront = 0;
            int firstImpactBack = 0;
            int anyImpactFront = 0;
            int anyImpactBack = 0;
            int flightEndedFront = 0;
            int flightEndedBack = 0;

            flight.OnFirstImpact += _ => firstImpactFront++;
            flight.OnFirstImpact += _ => firstImpactBack++;
            flight.OnAnyImpact += _ => anyImpactFront++;
            flight.OnAnyImpact += _ => anyImpactBack++;
            flight.OnFlightEnded += _ => flightEndedFront++;
            flight.OnFlightEnded += _ => flightEndedBack++;

            float waited = 0f;
            while (flightEndedBack == 0 && waited < 2.0f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(1, launchFront);
            Assert.AreEqual(1, launchBack);
            Assert.AreEqual(1, firstImpactFront);
            Assert.AreEqual(1, firstImpactBack);
            Assert.AreEqual(1, anyImpactFront);
            Assert.AreEqual(1, anyImpactBack);
            Assert.AreEqual(1, arrowImpactFront);
            Assert.AreEqual(1, arrowImpactBack);
            Assert.AreEqual(1, flightEndedFront);
            Assert.AreEqual(1, flightEndedBack);
            Assert.AreEqual(1, fieldStateFront);
            Assert.AreEqual(1, fieldStateBack);
            Assert.AreEqual(2, scoreFront);
            Assert.AreEqual(2, scoreBack);
            Assert.AreEqual(1, score.Shots);
            Assert.AreEqual(1, score.Entries);
            Assert.AreEqual(10, score.Total);
        }

        [UnityTest]
        public IEnumerator AutoFlight_SameEventFrontDisposesTwice_OnFirstImpact_BlocksBackSubscriber()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));

            bool hasTriggeredDispose = false;
            int backCalls = 0;
            flight.OnFirstImpact += _ =>
            {
                hasTriggeredDispose = true;
                _manager.Dispose();
                _manager.Dispose();
            };
            flight.OnFirstImpact += _ => backCalls++;

            float waited = 0f;
            while (!hasTriggeredDispose && waited < 2.0f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredDispose);
            Assert.AreEqual(0, backCalls);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.IsTrue(arrowRoot == null);
            yield return null;
            Assert.AreEqual(0, backCalls);
            Assert.AreEqual(0, oldScore.Entries);
        }

        [UnityTest]
        public IEnumerator AutoFlight_SameEventFrontDisposesTwice_OnAnyImpact_BlocksBackSubscriber()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));

            bool hasTriggeredDispose = false;
            int backCalls = 0;
            flight.OnAnyImpact += _ =>
            {
                hasTriggeredDispose = true;
                _manager.Dispose();
                _manager.Dispose();
            };
            flight.OnAnyImpact += _ => backCalls++;

            float waited = 0f;
            while (!hasTriggeredDispose && waited < 2.0f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredDispose);
            Assert.AreEqual(0, backCalls);
            Assert.IsTrue(arrowRoot == null);
            yield return null;
            Assert.AreEqual(0, backCalls);
            Assert.AreEqual(1, oldScore.Entries);
        }

        [UnityTest]
        public IEnumerator AutoFlight_SameEventFrontDisposesTwice_OnFlightEnded_BlocksBackSubscriber()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out ArrowFlightController flight, out _));

            bool hasTriggeredDispose = false;
            int backCalls = 0;
            flight.OnFlightEnded += _ =>
            {
                hasTriggeredDispose = true;
                _manager.Dispose();
                _manager.Dispose();
            };
            flight.OnFlightEnded += _ => backCalls++;

            float waited = 0f;
            while (!hasTriggeredDispose && waited < 2.0f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredDispose);
            Assert.AreEqual(0, backCalls);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);
            Assert.IsTrue(arrowRoot == null);
            yield return null;
            Assert.AreEqual(0, backCalls);
        }

        [UnityTest]
        public IEnumerator AutoFlight_SameEventFrontDisposesTwice_OnArrowImpacted_BlocksBackSubscriber()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;

            bool hasTriggeredDispose = false;
            int backCalls = 0;
            arrows.OnArrowImpacted += (_, _) =>
            {
                hasTriggeredDispose = true;
                _manager.Dispose();
                _manager.Dispose();
            };
            arrows.OnArrowImpacted += (_, _) => backCalls++;

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out _, out _));

            float waited = 0f;
            while (!hasTriggeredDispose && waited < 2.0f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredDispose);
            Assert.AreEqual(0, backCalls);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.IsTrue(arrowRoot == null);
            yield return null;
            Assert.AreEqual(0, backCalls);
        }

        [UnityTest]
        public IEnumerator AutoFlight_SameEventFrontDisposesTwice_OnArrowLaunched_BlocksBackSubscriber()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;

            bool hasTriggeredDispose = false;
            int backCalls = 0;
            arrows.OnArrowLaunched += (_, _) =>
            {
                hasTriggeredDispose = true;
                _manager.Dispose();
                _manager.Dispose();
            };
            arrows.OnArrowLaunched += (_, _) => backCalls++;

            Transform targetFace = range.GetTargetFace(0);
            arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(hasTriggeredDispose);
            Assert.AreEqual(0, backCalls);
            Assert.AreEqual(1, oldScore.Shots);
            Assert.AreEqual(0, oldScore.Entries);
            Assert.AreEqual(0, arrows.ActiveArrowCount);
            Assert.AreEqual(0, arrows.PoolCapacity);

            yield return null;
            yield return new WaitForSeconds(0.08f);
            Assert.AreEqual(0, backCalls);
            Assert.AreEqual(0, oldScore.Entries);
        }

        [UnityTest]
        public IEnumerator AutoFlight_SameEventFrontDisposesTwice_OnFieldArrowStateChanged_BlocksBackSubscriber()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;
            FieldArrowManager field = arrows.FieldManager;

            bool hasTriggeredDispose = false;
            int backCallsAfterDispose = 0;
            field.OnArrowStateChanged += (_, state) =>
            {
                if (state == FieldArrowState.Embedded)
                {
                    hasTriggeredDispose = true;
                    _manager.Dispose();
                    _manager.Dispose();
                }
            };
            field.OnArrowStateChanged += (_, _) =>
            {
                if (hasTriggeredDispose)
                {
                    backCallsAfterDispose++;
                }
            };

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out _, out _));

            float waited = 0f;
            while (!hasTriggeredDispose && waited < 2.0f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredDispose);
            Assert.AreEqual(0, backCallsAfterDispose);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.IsTrue(arrowRoot == null);
            yield return null;
            Assert.AreEqual(0, backCallsAfterDispose);
        }

        [UnityTest]
        public IEnumerator AutoFlight_SameEventFrontUnsubscribesBackOnDispose_ScoreSessionOnChanged_SkipsBackSubscriber()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;

            bool hasTriggeredDispose = false;
            int backCallsAfterDispose = 0;

            void HandleBack()
            {
                if (hasTriggeredDispose)
                {
                    backCallsAfterDispose++;
                }
            }

            oldScore.OnChanged += () =>
            {
                if (oldScore.Entries == 1 && !hasTriggeredDispose)
                {
                    hasTriggeredDispose = true;
                    oldScore.OnChanged -= HandleBack;
                    _manager.Dispose();
                    _manager.Dispose();
                }
            };
            oldScore.OnChanged += HandleBack;

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out _, out _));

            float waited = 0f;
            while (!hasTriggeredDispose && waited < 2.0f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredDispose);
            Assert.AreEqual(0, backCallsAfterDispose);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);
            Assert.IsTrue(arrowRoot == null);
            yield return null;
            Assert.AreEqual(0, backCallsAfterDispose);
        }

        [UnityTest]
        public IEnumerator AutoFlight_ScoreSessionStopForShutdownInsideOnChanged_BlocksExternalBackAndPreservesRecord()
        {
            RangeVisual range = FindRangeVisualInLoadedScene();
            ScoreSession oldScore = _manager.Score;
            RangeArrows arrows = _manager.Arrows;

            bool hasTriggeredShutdown = false;
            int externalBackCallsAfterShutdown = 0;

            oldScore.OnChanged += () =>
            {
                if (oldScore.Entries == 1 && !hasTriggeredShutdown)
                {
                    hasTriggeredShutdown = true;
                    oldScore.StopForShutdown();
                    oldScore.StopForShutdown();
                    _manager.Dispose();
                    _manager.Dispose();
                }
            };
            oldScore.OnChanged += () =>
            {
                if (hasTriggeredShutdown)
                {
                    externalBackCallsAfterShutdown++;
                }
            };

            Transform targetFace = range.GetTargetFace(0);
            int arrowId = arrows.FireArrowForTest(
                new ArrowLaunchParams(targetFace.position + (targetFace.forward * 2.0f), -targetFace.forward, 48f),
                overrideHasAssist: false);

            Assert.IsTrue(arrows.TryGetArrowInstance(arrowId, out Transform arrowRoot, out _, out _));

            float waited = 0f;
            while (!hasTriggeredShutdown && waited < 2.0f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(hasTriggeredShutdown);
            Assert.IsTrue(oldScore.IsShutdownBlocked);
            Assert.AreEqual(0, externalBackCallsAfterShutdown);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);
            Assert.IsTrue(arrowRoot == null);
            yield return null;
            Assert.AreEqual(0, externalBackCallsAfterShutdown);
            Assert.AreEqual(1, oldScore.Entries);
            Assert.AreEqual(10, oldScore.Total);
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
    }
}

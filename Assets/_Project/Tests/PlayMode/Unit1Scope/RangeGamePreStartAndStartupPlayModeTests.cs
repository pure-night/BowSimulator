using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BowSimulator.Composition;
using BowSimulator.Core;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Tests.PlayMode.Unit1Scope
{
    public sealed class RangeGamePreStartAndStartupPlayModeTests
    {
        private Scene _hostScene;
        private Scene _rangeScene;
        private GameManager _entry;
        private RangePreferences _preferences;
        private string _prefsPrefix;
        private GameObject _brokenSource;
        private RangePrefabCatalog _brokenCatalog;

        [SetUp]
        public void SetUp()
        {
            ScopeGenerationLedger.ResetStaticGuardsForTests();
            ScopeLifecycleTelemetry.Reset();
            MapScopeLoader.TestMapInstallerTransform = null;
            _hostScene = SceneManager.GetActiveScene();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            MapScopeLoader.TestMapInstallerTransform = null;
            ScopeLifecycleTelemetry.Reset();
            if (_hostScene.IsValid() && _hostScene.isLoaded)
                SceneManager.SetActiveScene(_hostScene);
            if (_rangeScene.IsValid() && _rangeScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_rangeScene);
            if (_brokenSource) UnityEngine.Object.Destroy(_brokenSource);
            if (_brokenCatalog) UnityEngine.Object.Destroy(_brokenCatalog);
            if (!string.IsNullOrEmpty(_prefsPrefix))
            {
                for (int i = 0; i < RangePreferences.Count; i++)
                    PlayerPrefs.DeleteKey(_prefsPrefix + RangePreferences.Key((RangeOption)i));
                PlayerPrefs.Save();
                _prefsPrefix = null;
            }
            ScopeGenerationLedger.ResetStaticGuardsForTests();
            yield return null;
        }

        private static object ReadGameFlowField(RangeGame game)
        {
            FieldInfo field = typeof(RangeGame).GetField("_game", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return field.GetValue(game);
        }

        [UnityTest]
        public IEnumerator PreStartStorage_NoEarlyGameFlowOrSession_FirstSession57Cm_AndPostDisposeNull()
        {
            _prefsPrefix = "Unit1PreStart." + Guid.NewGuid().ToString("N") + ".";
            _preferences = new RangePreferences(_prefsPrefix);
            _preferences.Set(RangeOption.DrawCentimeters, 57);

            bool hasGameBeforeStart = true;
            bool hasScoreBeforeStart = true;
            bool hasWeaponBeforeStart = true;
            bool hasTickThrownBeforeStart = false;
            WeaponFrameOutput frameBeforeStart = default;

            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != "ForestRange") return;
                _rangeScene = scene;
                SceneManager.SetActiveScene(scene);
                _entry = scene.GetRootGameObjects()[0].GetComponent<GameManager>();
                Assert.IsNotNull(_entry);

                hasGameBeforeStart = ReadGameFlowField(_entry) != null;
                hasScoreBeforeStart = _entry.Score != null;
                hasWeaponBeforeStart = _entry.GetComponent<WeaponControllerBehaviour>() != null;
                frameBeforeStart = _entry.LastFrame;

                try
                {
                    var idle = HandSample.Disconnected;
                    _entry.Tick(in idle, in idle, Pose.identity, Pose.identity, true, 0.0, 1f / 80f);
                }
                catch (InvalidOperationException)
                {
                    hasTickThrownBeforeStart = true;
                }

                _entry.BindPreferences(_preferences);
            }

            SceneManager.sceneLoaded += OnLoaded;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= OnLoaded;
            yield return null;

            Assert.IsFalse(hasGameBeforeStart);
            Assert.IsFalse(hasScoreBeforeStart);
            Assert.IsFalse(hasWeaponBeforeStart);
            Assert.IsTrue(hasTickThrownBeforeStart);
            Assert.AreEqual(default(WeaponFrameOutput), frameBeforeStart);

            Assert.IsTrue(_entry.IsReady);
            Assert.IsNotNull(ReadGameFlowField(_entry));
            Assert.IsNotNull(_entry.Score);
            Assert.AreEqual(1, _rangeScene.rootCount);

            // 최초 실제 세션이 57cm를 직접 사용해야 한다 (§2.8).
            WeaponControllerBehaviour weapon = _entry.GetComponent<WeaponControllerBehaviour>();
            Assert.IsNotNull(weapon);
            Assert.AreEqual(57, weapon.Session.PersonalDrawSettings.ActiveMaxDrawCm);

            // 기동 후 재바인딩 거절
            Assert.Throws<InvalidOperationException>(() => _entry.BindPreferences(_preferences));
            Assert.Throws<InvalidOperationException>(() => _entry.UseManualSimulation());

            // 전용 스코프 호스트 구조 확인
            Assert.IsNotNull(_entry.ActiveLedger.ParentScope);
            Assert.AreEqual(0, _entry.ActiveLedger.ParentScope.Host.transform.childCount);
            Assert.AreEqual(1, _entry.ActiveLedger.ChildScopes.Count);
            Assert.AreEqual(0, _entry.ActiveLedger.ChildScopes[0].Host.transform.childCount);

            // 종료 직후 _game 및 Score는 null, Tick 예외
            _entry.Dispose();
            Assert.IsFalse(_entry.IsReady);
            Assert.IsNull(ReadGameFlowField(_entry));
            Assert.IsNull(_entry.Score);
            Assert.Throws<InvalidOperationException>(() =>
            {
                var idle = HandSample.Disconnected;
                _entry.Tick(in idle, in idle, Pose.identity, Pose.identity, true, 1.0, 1f / 80f);
            });
        }

        [UnityTest]
        public IEnumerator StartupFault_MissingRange_KeepsScoreNullAndRestoresEnvironment()
        {
            yield return VerifyStartupFault("Range");
        }

        [UnityTest]
        public IEnumerator StartupFault_BrokenBowSocket_KeepsScoreNullAndRestoresEnvironment()
        {
            yield return VerifyStartupFault("BowSocket");
        }

        [UnityTest]
        public IEnumerator StartupFault_InterruptedSurfaceBinding_KeepsScoreNullAndRestoresEnvironment()
        {
            yield return VerifyStartupFault("Range.SurfaceCount");
        }

        private IEnumerator VerifyStartupFault(string fault)
        {
            LogAssert.Expect(LogType.Error, new Regex("ForestRange initialization: .*" + fault));
            Color initialSky = default;
            Material initialSkybox = null;

            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != "ForestRange") return;
                _rangeScene = scene;
                SceneManager.SetActiveScene(scene);
                initialSky = RenderSettings.ambientSkyColor;
                initialSkybox = RenderSettings.skybox;

                _entry = scene.GetRootGameObjects()[0].GetComponent<GameManager>();
                _entry.BindPreferences(new RangePreferences(null));

                _brokenCatalog = UnityEngine.Object.Instantiate(_entry.Catalog);
                RangeVisual brokenMap = null;
                if (fault != "Range")
                {
                    _brokenSource = new GameObject("BrokenFixture_" + fault);
                    _brokenSource.SetActive(false);
                    brokenMap = UnityEngine.Object.Instantiate(_brokenCatalog.Range, _brokenSource.transform);
                    if (fault == "BowSocket")
                    {
                        typeof(RackVisual)
                            .GetField("_bowSocket", BindingFlags.NonPublic | BindingFlags.Instance)
                            .SetValue(brokenMap.Rack, null);
                    }
                    else
                    {
                        brokenMap.gameObject.AddComponent<BoxCollider>();
                    }
                }

                typeof(RangePrefabCatalog)
                    .GetField("_range", BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(_brokenCatalog, brokenMap);
                _entry.BindProvider(new CatalogPrefabProvider(_brokenCatalog, _entry.Config));
            }

            SceneManager.sceneLoaded += OnLoaded;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= OnLoaded;
            yield return null;
            yield return null;

            Assert.IsFalse(_entry.IsReady);
            Assert.IsNull(ReadGameFlowField(_entry));
            Assert.IsNull(_entry.Score);
            Assert.AreEqual(initialSky, RenderSettings.ambientSkyColor);
            Assert.AreSame(initialSkybox, RenderSettings.skybox);
            Assert.IsNull(RenderSettings.sun);
            Assert.IsFalse(RenderSettings.fog);
            Assert.AreEqual(0, _entry.transform.childCount);
            Assert.IsNull(_entry.GetComponent<WeaponControllerBehaviour>());
            Assert.AreEqual(0, DeferredEnvironmentRestoreRecord.PendingCount);
            Assert.IsTrue(_entry.ActiveLedger.ShutdownHandle.IsT0Complete);
            Assert.IsTrue(_entry.ActiveLedger.ShutdownHandle.IsT1Complete);
        }

        [UnityTest]
        public IEnumerator TelemetryHooks_RecordAllLifecyclePhasesAndEmitZeroEventsPerFrame()
        {
            var records = new List<ScopeLifecycleRecord>();
            ScoreSession observedPublishedScore = null;
            bool hasFirstActivationEvent = false;

            ScopeLifecycleTelemetry.OnRecord += record => records.Add(record);
            ScopeLifecycleTelemetry.OnPublished += (_, _, score, _, _) => observedPublishedScore = score;
            ScopeLifecycleTelemetry.OnFirstActivation += (_, _) => hasFirstActivationEvent = true;

            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != "ForestRange") return;
                _rangeScene = scene;
                SceneManager.SetActiveScene(scene);
                _entry = scene.GetRootGameObjects()[0].GetComponent<GameManager>();
                _entry.BindPreferences(new RangePreferences(null));
                _entry.UseManualSimulation();
            }

            SceneManager.sceneLoaded += OnLoaded;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= OnLoaded;
            yield return null;

            Assert.IsTrue(_entry.IsReady);
            Assert.IsNotNull(observedPublishedScore);
            Assert.AreSame(_entry.Score, observedPublishedScore);
            Assert.IsTrue(hasFirstActivationEvent);

            int countBeforeSteadyFrames = records.Count;
            for (int i = 0; i < 10; i++)
            {
                yield return null;
            }
            // 정상 반복 프레임 중 Resolve·등록·생명주기 이벤트 0건 (§10)
            Assert.AreEqual(countBeforeSteadyFrames, records.Count);

            _entry.Dispose();
            yield return null;
            yield return null;

            ScopeLifecycleEventKind[] requiredKinds =
            {
                ScopeLifecycleEventKind.PrepareStart,
                ScopeLifecycleEventKind.PrepareComplete,
                ScopeLifecycleEventKind.RegisterStart,
                ScopeLifecycleEventKind.RegisterComplete,
                ScopeLifecycleEventKind.RootBuildStart,
                ScopeLifecycleEventKind.RootBuildComplete,
                ScopeLifecycleEventKind.ChildOpenStart,
                ScopeLifecycleEventKind.ChildOpenComplete,
                ScopeLifecycleEventKind.FirstActivation,
                ScopeLifecycleEventKind.Publish,
                ScopeLifecycleEventKind.T0Start,
                ScopeLifecycleEventKind.T0Complete,
                ScopeLifecycleEventKind.T1Start,
                ScopeLifecycleEventKind.T1Complete,
                ScopeLifecycleEventKind.LeaseReleased
            };

            foreach (ScopeLifecycleEventKind kind in requiredKinds)
            {
                Assert.IsTrue(records.Exists(r => r.Kind == kind), "Missing telemetry event: " + kind);
            }
        }

        [UnityTest]
        public IEnumerator ProductionStartup_ReversedInstallers_CreatesAndDisposesSingleFlowOnce()
        {
            MapScopeLoader.TestMapInstallerTransform = list =>
            {
                IInstaller[] reversed = list.ToArray();
                Array.Reverse(reversed);
                return reversed;
            };

            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != "ForestRange") return;
                _rangeScene = scene;
                SceneManager.SetActiveScene(scene);
                _entry = scene.GetRootGameObjects()[0].GetComponent<GameManager>();
                _entry.BindPreferences(new RangePreferences(null));
                _entry.UseManualSimulation();
            }

            SceneManager.sceneLoaded += OnLoaded;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= OnLoaded;
            yield return null;

            Assert.IsTrue(_entry.IsReady);
            ScoreSession liveScore = _entry.Score;
            Assert.IsNotNull(liveScore);
            object liveFlow = ReadGameFlowField(_entry);
            Assert.IsNotNull(liveFlow);

            IMapGameFlowFactory factory = _entry.ActiveLedger.ParentScope.Scope.Container.Resolve<IMapGameFlowFactory>();
            Assert.IsTrue(factory.HasCreatedFlow);
            Assert.AreEqual(1, factory.CreatedCount);
            Assert.AreEqual(6, factory.ValidationPassCount);

            _entry.Dispose();
            _entry.Dispose();

            PropertyInfo disposeCountProp = liveFlow.GetType().GetProperty("DisposeCount", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(disposeCountProp);
            Assert.AreEqual(1, (int)disposeCountProp.GetValue(liveFlow));
            Assert.AreEqual(1, _entry.ActiveLedger.ExternalUnitDisposeCount);
            Assert.IsTrue(liveScore.IsShutdownBlocked);
            Assert.IsNull(_entry.Score);
            Assert.IsNull(ReadGameFlowField(_entry));
        }

        [UnityTest]
        public IEnumerator ProductionStartup_MissingAnySingleInstaller_FailsWithZeroPublishedAndNullScore()
        {
            string[] moduleNames =
            {
                "MapInstaller",
                "SaveInstaller",
                "InputInstaller",
                "WeaponInstaller",
                "GearInstaller",
                "ProjectileInstaller",
                "UIInstaller"
            };

            for (int omitIndex = 0; omitIndex < moduleNames.Length; omitIndex++)
            {
                int currentOmit = omitIndex;
                int publishCount = 0;
                ScopeLifecycleTelemetry.Reset();
                ScopeLifecycleTelemetry.OnPublished += (_, _, _, _, _) => publishCount++;
                MapScopeLoader.TestMapInstallerTransform = list => list.Where((_, idx) => idx != currentOmit).ToArray();

                LogAssert.Expect(LogType.Error, new Regex("ForestRange initialization: .*VContainerException"));

                void OnLoaded(Scene scene, LoadSceneMode mode)
                {
                    if (scene.name != "ForestRange") return;
                    _rangeScene = scene;
                    SceneManager.SetActiveScene(scene);
                    _entry = scene.GetRootGameObjects()[0].GetComponent<GameManager>();
                    _entry.BindPreferences(new RangePreferences(null));
                    _entry.UseManualSimulation();
                }

                SceneManager.sceneLoaded += OnLoaded;
                yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
                SceneManager.sceneLoaded -= OnLoaded;
                yield return null;
                yield return null;

                Assert.IsFalse(_entry.IsReady, moduleNames[currentOmit]);
                Assert.IsNull(ReadGameFlowField(_entry), moduleNames[currentOmit]);
                Assert.IsNull(_entry.Score, moduleNames[currentOmit]);
                Assert.AreEqual(0, publishCount, moduleNames[currentOmit]);
                Assert.AreEqual(0, _entry.transform.childCount, moduleNames[currentOmit]);
                Assert.IsTrue(_entry.ActiveLedger.ShutdownHandle.IsT0Complete, moduleNames[currentOmit]);
                Assert.IsTrue(_entry.ActiveLedger.ShutdownHandle.IsT1Complete, moduleNames[currentOmit]);

                SceneManager.SetActiveScene(_hostScene);
                yield return SceneManager.UnloadSceneAsync(_rangeScene);
                _rangeScene = default;
                _entry = null;
            }
        }
    }
}

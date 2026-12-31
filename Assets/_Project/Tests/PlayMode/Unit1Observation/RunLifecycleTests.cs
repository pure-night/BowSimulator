using System;
using System.Collections;
using BowSimulator.Core;
using BowSimulator.Flight;
using BowSimulator.RangeArt;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Core;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Unit1Observation
{
    /// <summary>04 §2.6: 기동 전 보관, 한 번 고정, 조회와 Tick, 종료 뒤 부재를 실제 씬의 실물로 확인합니다.</summary>
    public sealed class RunLifecycleTests
    {
        private const float FrameSeconds = 1f / 80f;
        private Scene _host;
        private Scene _scene;
        private GameManager _entry;
        private RangePreferences _preferences;
        private RunObserver _observer;
        private Action _bind;

        [SetUp]
        public void SetUp()
        {
            _host = SceneManager.GetActiveScene();
            _observer = new RunObserver();
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            SceneManager.sceneLoaded -= HandleLoad;
            SceneManager.SetActiveScene(_host);
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            _observer.Dispose();
            _bind = null;
        }

        private void HandleLoad(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "ForestRange") return;
            _scene = scene;
            SceneManager.SetActiveScene(scene);
            _entry = scene.GetRootGameObjects()[0].GetComponent<GameManager>();
            _bind();
        }

        private IEnumerator Load(Action bind)
        {
            _bind = bind;
            SceneManager.sceneLoaded += HandleLoad;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= HandleLoad;
            yield return null;
        }

        private IEnumerator Load(bool isManual) => Load(() =>
        {
            _preferences = new RangePreferences(null);
            _entry.BindPreferences(_preferences);
            if (isManual) _entry.UseManualSimulation();
        });

        private WeaponFrameOutput Tick()
        {
            var hand = HandSample.Disconnected;
            return _entry.Tick(in hand, in hand, Pose.identity, Pose.identity, true,
                Time.unscaledTimeAsDouble, FrameSeconds);
        }

        private void AssertNothingPublished()
        {
            Assert.IsNull(_entry.Score);
            Assert.IsNull(_entry.Arrows);
            Assert.IsNull(_entry.Gear);
            Assert.IsNull(_entry.Slots);
            Assert.IsNull(_entry.MenuAnchor);
            Assert.IsFalse(_entry.IsSettingsOpen);
            Assert.Throws<InvalidOperationException>(() => Tick());
        }

        [UnityTest]
        public IEnumerator QueriesAndBindingBeforeStartCreateNothing([Values] bool isManual)
        {
            Exception failure = null;
            yield return Load(() =>
            {
                // 콜백의 예외는 로그로만 남으므로 받아서 아래에서 다시 던진다.
                try
                {
                    AssertNothingCreated();
                    AssertNothingPublished();
                    Assert.AreEqual(default(WeaponFrameOutput), _entry.LastFrame);
                    _preferences = new RangePreferences(null);
                    _entry.BindPreferences(_preferences);
                    if (isManual) _entry.UseManualSimulation();
                    AssertNothingPublished();
                    Assert.AreEqual(default(WeaponFrameOutput), _entry.LastFrame);
                    AssertNothingCreated();
                    Assert.IsNull(FlowProbe.Read<object>(_preferences, "OnChanged"));
                }
                catch (Exception error) { failure = error; }
            });
            if (failure != null) Assert.Fail(failure.ToString());
            Assert.IsTrue(_entry.IsReady);
            _observer.AssertSingleRun(isManual ? 0 : 2);
            Assert.AreSame(_observer.Score, _entry.Score);
            Assert.AreSame(_observer.Session, _entry.GetComponent<WeaponControllerBehaviour>().Session);
            Assert.IsNotNull(FlowProbe.Read<object>(_preferences, "OnChanged"));
        }

        private void AssertNothingCreated()
        {
            Assert.AreEqual(0, _observer.Sessions.Count, "무기 세션");
            Assert.AreEqual(0, _observer.Scores.Count, "점수 세션");
            Assert.AreEqual(0, _observer.Registries.Count, "표면 등록부");
            Assert.AreEqual(0, _observer.MapCount, "손 입력 맵");
            Assert.IsNull(_entry.GetComponent<WeaponControllerBehaviour>());
            Assert.AreEqual(0, _entry.transform.childCount);
        }

        [UnityTest]
        public IEnumerator RebindingAfterStartIsRejectedWithoutReplacingTheRun([Values] bool isManual)
        {
            yield return Load(isManual);
            var other = new RangePreferences(null);
            other.Set(RangeOption.DrawCentimeters, 60);
            void AssertRejected()
            {
                Assert.Catch<InvalidOperationException>(() => _entry.BindPreferences(other));
                Assert.Catch<InvalidOperationException>(() => _entry.UseManualSimulation());
                Assert.Catch<InvalidOperationException>(() => _entry.BindProvider(new SwitchProvider()));
                Assert.IsNull(FlowProbe.Read<object>(other, "OnChanged"));
            }

            AssertRejected();
            var score = _entry.Score;
            yield return null;
            Assert.IsTrue(_entry.IsReady);
            Assert.AreSame(score, _entry.Score);
            _observer.AssertSingleRun(isManual ? 0 : 2);
            // 원래 설정이 여전히 실제 세션에 연결되어 있다.
            Assert.AreEqual(_preferences[RangeOption.DrawCentimeters],
                _observer.Session.PersonalDrawSettings.ActiveMaxDrawCm);
            _preferences.Set(RangeOption.LeftGrip, (int)GripMode.Toggle);
            Assert.AreEqual(GripMode.Toggle, _observer.Session.GetConfiguredGripMode(HandSide.Left));
            _entry.Dispose();
            AssertRejected();
            yield return null;
            _observer.AssertSingleRun(isManual ? 0 : 2);
        }

        [UnityTest]
        public IEnumerator ManualModeConsumesOnlyExplicitTicks()
        {
            yield return Load(true);
            var arrows = _entry.Arrows;
            int id = arrows.FireArrowForTest(new ArrowLaunchParams(new Vector3(0, 3, 0), Vector3.forward, 30));
            Assert.IsTrue(arrows.TryGetArrowInstance(id, out _, out var flight, out _));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(_entry.enabled);
            Assert.AreEqual(0, _observer.ConsumedFrames);
            Assert.AreEqual(default(WeaponFrameOutput), _entry.LastFrame);
            Assert.AreEqual(0f, flight.SimulatedFlightTime);
            Assert.IsTrue(flight.UseManualStepping && arrows.FieldManager.UseManualTick);
            var output = Tick();
            Assert.AreEqual(1, _observer.ConsumedFrames);
            Assert.AreEqual(output, _entry.LastFrame);
            Assert.AreEqual(0f, flight.SimulatedFlightTime);
            yield return null;
            Assert.AreEqual(1, _observer.ConsumedFrames);
            arrows.StepSimulation(FrameSeconds);
            Assert.Greater(flight.SimulatedFlightTime, 0f);
            _observer.AssertSingleRun(0);
        }

        [UnityTest]
        public IEnumerator AutomaticModeConsumesOncePerFrameAndStopsForGood()
        {
            yield return Load(false);
            int before = _observer.ConsumedFrames;
            Assert.Greater(before, 0);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.AreEqual(before + 3, _observer.ConsumedFrames);
            var target = _entry.GetComponentInChildren<RangeVisual>(true).GetTargetFace(0);
            _entry.Arrows.FireArrowForTest(new ArrowLaunchParams(
                target.position + target.forward * 2f, -target.forward, 48f));
            var score = _entry.Score;
            for (float time = 0; time < 2f && score.Entries == 0; time += Time.deltaTime) yield return null;
            Assert.AreEqual(1, _observer.Flights.Count);
            Assert.AreEqual(1, _observer.LaunchesOf(score));
            Assert.AreEqual(1, _observer.RecordsOf(score));
            Assert.AreEqual(1, score.Entries);
            Assert.AreEqual(0, _observer.Released.Count);

            _entry.Dispose();
            _entry.Dispose();
            int consumed = _observer.ConsumedFrames;
            CollectionAssert.AreEqual(new[] { _observer.Session }, _observer.Released);
            Assert.IsNull(FlowProbe.Read<object>(score, "OnChanged"));
            Assert.IsNull(FlowProbe.Read<object>(_preferences, "OnChanged"));
            Assert.IsFalse(_observer.LeftMap.enabled || _observer.RightMap.enabled);
            AssertNothingPublished();
            for (int i = 0; i < 3; i++) yield return null;
            AssertNothingPublished();
            Assert.AreEqual(consumed, _observer.ConsumedFrames);
            _observer.AssertSingleRun(2);
        }

        [UnityTest]
        public IEnumerator DisposedObserverHoldsNoRunObjects()
        {
            var early = new RunObserver();
            early.Dispose();
            yield return Load(false);
            _observer.AssertSingleRun(2);
            Assert.AreEqual(0, early.Sessions.Count + early.Scores.Count + early.Registries.Count + early.MapCount);
            _observer.Dispose();
            yield return null;
            Assert.AreEqual(0, _observer.Sessions.Count + _observer.Scores.Count + _observer.Registries.Count +
                _observer.MapCount + _observer.ConsumedFrames);
        }
    }
}

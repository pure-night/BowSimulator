using System.Collections;
using BowSimulator.Core;
using BowSimulator.Flight;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Unit1Observation;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Core
{
    public sealed class AutomaticFlowTests
    {
        private Scene _scene;
        private Scene _previous;
        private RangeGame _game;
        private RangePreferences _preferences;
        private string _prefix;
        private RunObserver _observer;
        private bool _hasEarlySession;

        private void Configure(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "ForestRange") return;
            _scene = scene;
            SceneManager.SetActiveScene(scene);
            foreach (var root in scene.GetRootGameObjects())
            {
                _game = root.GetComponentInChildren<RangeGame>(true);
                if (!_game) continue;
                _hasEarlySession = _observer.Sessions.Count > 0;
                _game.BindPreferences(_preferences);
                return;
            }
        }

        [UnitySetUp]
        public IEnumerator Open()
        {
            _previous = SceneManager.GetActiveScene();
            _prefix = "Flow." + System.Guid.NewGuid().ToString("N") + ".";
            _preferences = new RangePreferences(_prefix);
            _preferences.Set(RangeOption.DrawCentimeters, 57);
            _observer = new RunObserver();
            SceneManager.sceneLoaded += Configure;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= Configure;
            yield return null;
            Assert.IsFalse(_hasEarlySession);
            var session = _observer.Session;
            Assert.AreEqual(57, session.PersonalDrawSettings.ActiveMaxDrawCm);
            Assert.AreEqual(57, _observer.FirstDrawOf(session));
            Assert.AreSame(session, _game.GetComponent<WeaponControllerBehaviour>().Session);
            _observer.AssertSingleRun(2);
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            SceneManager.sceneLoaded -= Configure;
            if (_previous.isLoaded) SceneManager.SetActiveScene(_previous);
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            _observer.Dispose();
            for (int i = 0; i < RangePreferences.Count; i++)
                PlayerPrefs.DeleteKey(_prefix + RangePreferences.Key((RangeOption)i));
            PlayerPrefs.Save();
        }

        private double Due => FlowProbe.Read<double>(_preferences, "_saveAt");

        [UnityTest]
        public IEnumerator ScheduledSaveAndPauseAndShutdownFlush()
        {
            _preferences.Save();
            double before = Time.realtimeSinceStartupAsDouble;
            _preferences.Set(RangeOption.Haptics, 75);
            double due = Due;
            Assert.That(due, Is.InRange(before + 0.75, Time.realtimeSinceStartupAsDouble + 0.75));
            _preferences.Set(RangeOption.MoveMode, 1);
            Assert.AreEqual(due, Due);
            Assert.AreEqual(75, new RangePreferences(_prefix)[RangeOption.Haptics]);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return null;
            Assert.IsTrue(double.IsPositiveInfinity(Due));
            _preferences.Set(RangeOption.Haptics, 25);
            _game.SendMessage("OnApplicationPause", true);
            Assert.IsTrue(double.IsPositiveInfinity(Due));
            _game.SendMessage("OnApplicationPause", false);
            _preferences.Set(RangeOption.Haptics, 50);
            _game.Dispose();
            Assert.IsTrue(double.IsPositiveInfinity(Due));
        }

        [UnityTest]
        public IEnumerator DeviceActionsAndAutoFlightStopOnDispose()
        {
            var left = _observer.LeftMap;
            var right = _observer.RightMap;
            Assert.IsTrue(left.enabled && right.enabled);
            var arrows = _game.Arrows;
            int id = arrows.FireArrowForTest(new ArrowLaunchParams(new Vector3(0, 3, 0), Vector3.forward, 30));
            Assert.IsTrue(arrows.TryGetArrowInstance(id, out _, out var flight, out _));
            Assert.IsFalse(flight.UseManualStepping);
            Assert.IsFalse(arrows.FieldManager.UseManualTick);
            _game.enabled = false;
            yield return new WaitForSeconds(0.03f);
            Assert.Greater(flight.SimulatedFlightTime, 0f);
            Assert.IsTrue(left.enabled && right.enabled);
            _game.Dispose();
            _game.Dispose();
            Assert.IsFalse(left.enabled);
            Assert.IsFalse(right.enabled);
            Assert.AreEqual(0, arrows.ActiveArrowCount);
            Assert.IsNull(FlowProbe.Read<object>(_preferences, "OnChanged"));
            CollectionAssert.AreEqual(new[] { _observer.Session }, _observer.Released);
            _observer.AssertSingleRun(2);
        }
    }
}

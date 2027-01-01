using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using BowSimulator.Composition;
using BowSimulator.Core;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Core;
using BowSimulator.Tests.PlayMode.Unit1Observation;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Unit1Scope
{
    /// <summary>
    /// §7.3.1: 게임에 연결하기 전부터 있던 외부 구독자가 설정 변경 통지 안에서 게임을 종료하는 경우입니다.
    /// 자동 진행하는 실제 씬을 쓰고, 같은 변경을 종료 없이 처리한 정상 대조와 비교합니다.
    /// </summary>
    public sealed class PreferenceNotificationTeardownPlayModeTests
    {
        private const int ObservedFrames = 5;
        private Scene _host;
        private Scene _scene;
        private GameManager _entry;
        private RangePreferences _preferences;
        private RunObserver _observer;
        private ControlledLeaseProvider _provider;
        private PresentationSnapshot _atNotification;
        private bool _isArmed;
        private bool _isDisposing;
        private int _firstCalls;
        private readonly List<RangeOption> _unrelated = new List<RangeOption>();

        [SetUp]
        public void SetUp()
        {
            ScopeGenerationLedger.ResetStaticGuardsForTests();
            _host = SceneManager.GetActiveScene();
            _observer = new RunObserver();
            _isArmed = _isDisposing = false;
            _firstCalls = 0;
            _unrelated.Clear();
            _atNotification = null;
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            SceneManager.sceneLoaded -= HandleLoad;
            SceneManager.SetActiveScene(_host);
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            _observer.Dispose();
            _atNotification = null;
            ScopeGenerationLedger.ResetStaticGuardsForTests();
        }

        private void HandleLoad(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "ForestRange") return;
            _scene = scene;
            SceneManager.SetActiveScene(scene);
            _entry = scene.GetRootGameObjects()[0].GetComponent<GameManager>();
            _preferences = new RangePreferences(null);
            // 연결 전 구독이므로 이후 게임이 더하는 모든 핸들러보다 먼저 불린다.
            _preferences.OnChanged += HandleFirst;
            _entry.BindPreferences(_preferences);
            _entry.BindProvider(_provider);
        }

        private void HandleFirst(RangeOption option)
        {
            if (!_isArmed) return;
            _firstCalls++;
            if (_isDisposing)
            {
                _entry.Dispose();
                _entry.Dispose();
            }
            _atNotification = new PresentationSnapshot(_scene);
        }

        private void HandleUnrelated(RangeOption option) => _unrelated.Add(option);

        private IEnumerator Load()
        {
            _provider = new ControlledLeaseProvider();
            SceneManager.sceneLoaded += HandleLoad;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= HandleLoad;
            _provider.Complete(_entry);
            yield return null;
            yield return null;
            Assert.IsTrue(_entry.IsReady);
            _observer.AssertSingleRun(2);
            _preferences.OnChanged += HandleUnrelated;

            // 양성 대조: 실제 Update가 세션을 프레임마다 한 번씩 진행한다.
            int before = _observer.ConsumedFrames;
            for (int i = 0; i < 3; i++) yield return null;
            Assert.AreEqual(before + 3, _observer.ConsumedFrames);
        }

        private static int NextValue(RangeOption option) => option switch
        {
            RangeOption.DrawCentimeters => 57,
            RangeOption.LeftGrip => (int)GripMode.Toggle,
            RangeOption.ControllerOpacity => 60,
            _ => throw new ArgumentOutOfRangeException(nameof(option))
        };

        private Exception Change(RangeOption option)
        {
            _isArmed = true;
            try
            {
                Assert.IsTrue(_preferences.Set(option, NextValue(option)));
                return null;
            }
            catch (Exception error) { return error; }
            finally { _isArmed = false; }
        }

        private Delegate[] Subscribers() =>
            FlowProbe.Read<Action<RangeOption>>(_preferences, "OnChanged").GetInvocationList();

        private string Describe(List<string> changes, Exception error) =>
            $"세션 생성 {_observer.Sessions.Count}, 해제 {_observer.Released.Count}, 진행 {_observer.ConsumedFrames}, " +
            $"무관 구독 호출 {_unrelated.Count}, 통지 뒤 화면 변화 [{string.Join(" | ", changes)}], 예외 {error}";

        [UnityTest]
        public IEnumerator ChangeWithoutShutdown_UpdatesSessionAndUiOnce(
            [Values(RangeOption.DrawCentimeters, RangeOption.LeftGrip, RangeOption.ControllerOpacity)] RangeOption option)
        {
            yield return Load();
            var session = _observer.Session;
            Exception error = Change(option);
            List<string> changes = _atNotification.FindChanges();
            string evidence = Describe(changes, error);
            TestContext.WriteLine(evidence);

            Assert.IsNull(error, evidence);
            Assert.AreEqual(1, _firstCalls);
            CollectionAssert.AreEqual(new[] { option }, _unrelated);
            Assert.IsTrue(changes.Any(change => change.StartsWith("글자")), evidence);
            Assert.AreEqual(option == RangeOption.ControllerOpacity,
                changes.Any(change => change.StartsWith("불투명도")), evidence);
            Assert.AreEqual(option == RangeOption.DrawCentimeters ? 57 : 55,
                session.PersonalDrawSettings.ActiveMaxDrawCm);
            Assert.AreEqual(option == RangeOption.LeftGrip ? GripMode.Toggle : GripMode.Hold,
                session.GetConfiguredGripMode(HandSide.Left));

            int before = _observer.ConsumedFrames;
            for (int i = 0; i < ObservedFrames; i++) yield return null;
            Assert.AreEqual(before + ObservedFrames, _observer.ConsumedFrames);
            _observer.AssertSingleRun(2);
            Assert.AreEqual(0, _observer.Released.Count);
            Assert.Greater(Subscribers().Length, 2);
        }

        [UnityTest]
        public IEnumerator FirstSubscriberDisposes_LaterGameHandlersStop_AndUnrelatedSubscriberRemains(
            [Values(RangeOption.DrawCentimeters, RangeOption.LeftGrip, RangeOption.ControllerOpacity)] RangeOption option)
        {
            yield return Load();
            var session = _observer.Session;
            var score = _observer.Score;
            var ledger = _entry.ActiveLedger;
            int consumed = _observer.ConsumedFrames;
            _isDisposing = true;
            Exception error = Change(option);
            List<string> changes = _atNotification.FindChanges();
            string evidence = Describe(changes, error);
            TestContext.WriteLine(evidence);

            Assert.IsNull(error, evidence);
            Assert.AreEqual(1, _firstCalls, evidence);
            Assert.Greater(_atNotification.TextCount, 0);
            Assert.AreEqual(1, _observer.Sessions.Count, "무기 세션 재생성: " + evidence);
            CollectionAssert.AreEqual(new[] { session }, _observer.Released, evidence);
            CollectionAssert.IsEmpty(changes, "해제된 화면에 쓰기: " + evidence);
            Assert.AreEqual(55, session.PersonalDrawSettings.ActiveMaxDrawCm, evidence);
            Assert.AreEqual(GripMode.Hold, session.GetConfiguredGripMode(HandSide.Left), evidence);

            // 외부 소유 설정과 무관한 구독자는 그대로 남고, 게임 구독만 사라진다.
            CollectionAssert.AreEqual(new[] { option }, _unrelated, evidence);
            CollectionAssert.AreEqual(
                new Delegate[] { (Action<RangeOption>)HandleFirst, (Action<RangeOption>)HandleUnrelated },
                Subscribers(), evidence);
            Assert.AreEqual(NextValue(option), _preferences[option]);

            for (int i = 0; i < ObservedFrames; i++) yield return null;
            Assert.IsTrue(_preferences.Set(RangeOption.Haptics, 75));
            CollectionAssert.AreEqual(new[] { option, RangeOption.Haptics }, _unrelated);
            Assert.AreEqual(consumed, _observer.ConsumedFrames, "종료 뒤 프레임 진행");
            Assert.AreEqual(1, _observer.Sessions.Count);
            Assert.AreEqual(1, _observer.Released.Count);
            Assert.AreEqual(0, _observer.LaunchesOf(score));
            Assert.AreEqual(0, _observer.RecordsOf(score));
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(1, _provider.SuccessfulReleases);
            _preferences.OnChanged -= HandleFirst;
            _preferences.OnChanged -= HandleUnrelated;
        }

        /// <summary>T0의 취소 단계는 UI 해제보다 앞선다. GameFlow가 UIManager.StopForShutdown을 연동해야 통과한다.</summary>
        [UnityTest]
        public IEnumerator ProviderCancellationChangesPreferences_UiStaysUnchangedAndUnrelatedSubscriberRuns(
            [Values(RangeOption.LeftGrip, RangeOption.ControllerOpacity)] RangeOption option)
        {
            yield return Load();
            var ledger = _entry.ActiveLedger;
            Transform menuRoot = _entry.MenuAnchor;
            int canceledCalls = 0;
            int disposedUnitsAtCancel = -1;
            bool isMenuAliveAtCancel = false;
            Exception error = null;
            List<string> changes = null;
            void HandleCanceled()
            {
                canceledCalls++;
                disposedUnitsAtCancel = ledger.ExternalUnitDisposeCount;
                isMenuAliveAtCancel = menuRoot;
                var before = new PresentationSnapshot(_scene);
                error = Change(option);
                changes = before.FindChanges();
            }

            using (CancellationTokenRegistration registration = _provider.Token.Register(HandleCanceled))
                _entry.Dispose();

            Assert.AreEqual(1, canceledCalls);
            string evidence = Describe(changes, error);
            TestContext.WriteLine(evidence);
            Assert.AreEqual(0, disposedUnitsAtCancel, "UI 해제 전의 취소 콜백이어야 합니다.");
            Assert.IsTrue(isMenuAliveAtCancel);
            Assert.IsNull(error, evidence);
            CollectionAssert.AreEqual(new[] { option }, _unrelated, evidence);
            CollectionAssert.IsEmpty(changes, "종료 시작 뒤 화면 쓰기: " + evidence);

            yield return null;
            yield return null;
            Assert.IsTrue(menuRoot == null);
            Assert.IsTrue(_preferences.Set(RangeOption.Haptics, 75));
            CollectionAssert.AreEqual(new[] { option, RangeOption.Haptics }, _unrelated);
            Assert.AreEqual(1, _observer.Sessions.Count);
            Assert.AreEqual(1, _observer.Released.Count);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
        }

        [UnityTest]
        public IEnumerator UiStopForShutdown_BlocksUiWritesOnly_AndDisposeStillReleasesObjects()
        {
            yield return Load();
            Transform menuRoot = _entry.MenuAnchor;
            FieldInfo gameField = typeof(RangeGame).GetField("_game", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(gameField);
            object ui = FlowProbe.Read<object>(gameField.GetValue(_entry), "_ui");
            MethodInfo stop = ui.GetType().GetMethod("StopForShutdown", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(stop, "UIManager.StopForShutdown");
            int subscribers = Subscribers().Length;
            stop.Invoke(ui, null);
            stop.Invoke(ui, null);
            Assert.AreEqual(subscribers - 1, Subscribers().Length, "설정 패널의 구독만 사라져야 합니다.");

            var before = new PresentationSnapshot(_scene);
            Assert.IsNull(Change(RangeOption.LeftGrip));
            Assert.IsNull(Change(RangeOption.ControllerOpacity));
            CollectionAssert.IsEmpty(before.FindChanges());
            CollectionAssert.AreEqual(new[] { RangeOption.LeftGrip, RangeOption.ControllerOpacity }, _unrelated);
            Assert.IsTrue(menuRoot, "조기 차단은 실물을 해제하지 않습니다.");

            _entry.Dispose();
            yield return null;
            yield return null;
            Assert.IsTrue(menuRoot == null);
            Assert.AreEqual(ScopeTeardownState.Completed, _entry.ActiveLedger.ShutdownHandle.State);
            Assert.AreEqual(0, _entry.ActiveLedger.ShutdownHandle.Faults.Count);
        }

        [Test]
        public void HandlerRemovedDuringNotificationIsSkippedAndNestedChangeReachesTheRest()
        {
            var preferences = new RangePreferences(null);
            var calls = new List<string>();
            void HandleRemoved(RangeOption option) => calls.Add("removed " + option);
            void HandleEarly(RangeOption option)
            {
                calls.Add("early " + option);
                if (option != RangeOption.DrawCentimeters) return;
                preferences.OnChanged -= HandleRemoved;
                preferences.Set(RangeOption.Haptics, 75);
            }
            void HandleLast(RangeOption option) => calls.Add("last " + option);

            preferences.OnChanged += HandleEarly;
            preferences.OnChanged += HandleRemoved;
            preferences.OnChanged += HandleLast;
            preferences.Set(RangeOption.LeftGrip, 1);
            preferences.Set(RangeOption.DrawCentimeters, 57);
            CollectionAssert.AreEqual(new[]
            {
                "early LeftGrip", "removed LeftGrip", "last LeftGrip",
                "early DrawCentimeters", "early Haptics", "last Haptics", "last DrawCentimeters"
            }, calls);
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BowSimulator.Composition;
using BowSimulator.Core;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Gate01Coverage;
using BowSimulator.Tests.PlayMode.Unit1Observation;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Unit1Scope
{
    /// <summary>
    /// §7.3.1: 한 프레임을 처리하는 도중의 통지(실제 발사, 메뉴의 설정 변경)에서 게임을 종료하는 경우입니다.
    /// 두 손 입력으로 실제 활을 쏘고, 같은 입력을 종료 없이 처리한 정상 대조와 비교합니다.
    /// </summary>
    public sealed class FrameNotificationTeardownPlayModeTests : RangeSceneTest
    {
        private const int ObservedFrames = 5;
        private static readonly Vector2 DrawPlusButton = new Vector2(-36f, -88f);
        private RunObserver _observer;
        private PresentationSnapshot _atNotification;
        private int _firstCalls;
        private int _laterCalls;
        private int _sessionLaterCalls;
        private int _consumedAtNotification;

        /// <summary>바탕 클래스가 연 씬을 닫고, 기동 순간부터 관찰하며 다시 엽니다.</summary>
        [UnitySetUp]
        public IEnumerator OpenObserved()
        {
            yield return CloseRange();
            _firstCalls = _laterCalls = _sessionLaterCalls = 0;
            _atNotification = null;
            _observer = new RunObserver();
            yield return OpenRange();
            _observer.AssertSingleRun(0);
        }

        [TearDown]
        public void StopObserving()
        {
            _observer.Dispose();
            _atNotification = null;
        }

        private void HandleFirst(bool isDisposing)
        {
            _firstCalls++;
            _consumedAtNotification = _observer.ConsumedFrames;
            if (isDisposing)
            {
                Game.Dispose();
                Game.Dispose();
            }
            _atNotification = new PresentationSnapshot(Game.gameObject.scene);
        }

        private Exception Fire(bool isSessionEvent, bool isDisposing)
        {
            DrawBow(out Vector3 bow, out Vector3 pull);
            var session = Session;
            var controller = Game.GetComponent<WeaponControllerBehaviour>();
            Action<ArrowShotResult> first = _ => HandleFirst(isDisposing);
            Action<ArrowShotResult> later = _ => _laterCalls++;
            if (isSessionEvent)
            {
                session.OnArrowFired += first;
                session.OnArrowFired += later;
            }
            else
            {
                controller.OnArrowFired += first;
                controller.OnArrowFired += later;
                session.OnArrowFired += _ => _sessionLaterCalls++;
            }
            return Capture(() => Step(bow, pull, 1f, 0f));
        }

        private static Exception Capture(Action action)
        {
            try
            {
                action();
                return null;
            }
            catch (Exception error) { return error; }
        }

        private string Describe(List<string> changes, Exception error) =>
            $"앞 {_firstCalls}, 뒤 {_laterCalls}, 세션 뒤 {_sessionLaterCalls}, 세션 생성 {_observer.Sessions.Count}, " +
            $"해제 {_observer.Released.Count}, 진행 {_observer.ConsumedFrames}, 비행 {_observer.Flights.Count}, " +
            $"발사 확정 {_observer.LaunchesOf(_observer.Score)}, 통지 뒤 화면 변화 {changes.Count}건 " +
            $"[{string.Join(" | ", changes.Take(8))}], 예외 {error}";

        private IEnumerator AssertStopped(WeaponExecutionSession session, int consumed, Exception error)
        {
            var ledger = ((GameManager)Game).ActiveLedger;
            var score = _observer.Score;
            List<string> changes = _atNotification.FindChanges();
            string evidence = Describe(changes, error);
            TestContext.WriteLine(evidence);

            Assert.AreEqual(1, _firstCalls, evidence);
            Assert.AreEqual(0, _laterCalls, "종료 뒤 뒷 구독자 호출: " + evidence);
            Assert.AreEqual(0, _sessionLaterCalls, "종료 뒤 세션 구독자 호출: " + evidence);
            Assert.AreEqual(1, _observer.Sessions.Count, "무기 세션 재생성: " + evidence);
            CollectionAssert.AreEqual(new[] { session }, _observer.Released, evidence);
            Assert.AreEqual(consumed, _observer.ConsumedFrames, "종료 뒤 세션 진행: " + evidence);
            Assert.AreEqual(0, _observer.Flights.Count, evidence);
            Assert.AreEqual(0, _observer.LaunchesOf(score), evidence);
            Assert.AreEqual(0, _observer.RecordsOf(score), evidence);
            Assert.IsNull(error, "종료한 프레임의 예외: " + evidence);
            CollectionAssert.IsEmpty(changes, "종료한 프레임의 후속 쓰기: " + evidence);

            for (int i = 0; i < ObservedFrames; i++) yield return null;
            Assert.AreEqual(0, _laterCalls);
            Assert.AreEqual(0, _sessionLaterCalls);
            Assert.AreEqual(1, _observer.Sessions.Count);
            Assert.AreEqual(1, _observer.Released.Count);
            Assert.AreEqual(consumed, _observer.ConsumedFrames);
            Assert.AreEqual(0, _observer.Flights.Count);
            Assert.AreEqual(0, score.Shots);
            Assert.AreEqual(0, score.Entries);
            Assert.IsNull(Game.Score);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
        }

        [UnityTest]
        public IEnumerator ShotWithoutShutdown_ReachesEverySubscriberAndLaunchesOnce([Values] bool isSessionEvent)
        {
            Exception error = Fire(isSessionEvent, isDisposing: false);
            List<string> changes = _atNotification.FindChanges();
            string evidence = Describe(changes, error);
            TestContext.WriteLine(evidence);
            Assert.IsNull(error, evidence);
            Assert.AreEqual(1, _firstCalls, evidence);
            Assert.AreEqual(1, _laterCalls, evidence);
            Assert.AreEqual(isSessionEvent ? 0 : 1, _sessionLaterCalls, evidence);
            Assert.AreEqual(1, _observer.Flights.Count, evidence);
            Assert.AreEqual(1, _observer.LaunchesOf(Game.Score), evidence);
            Assert.AreEqual(1, Game.Score.Shots, evidence);
            CollectionAssert.IsNotEmpty(changes, "화면 관찰이 정상 프레임 쓰기를 잡아야 합니다: " + evidence);
            _observer.AssertSingleRun(0);
            Assert.AreEqual(0, _observer.Released.Count);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ShotSubscriberDisposes_LaterSubscribersAndRestOfFrameStop([Values] bool isSessionEvent)
        {
            var session = Session;
            Exception error = Fire(isSessionEvent, isDisposing: true);
            // 발사 프레임은 이미 소비를 시작했으므로 그 수까지가 상한이다.
            yield return AssertStopped(session, _consumedAtNotification, error);
        }

        private bool PressDrawPlus(bool isDisposing, out Exception error)
        {
            void HandleChange(RangeOption option) => HandleFirst(isDisposing);
            StepMenu(true, false);
            Assert.IsTrue(Game.IsSettingsOpen);
            StepMenu(false, false);
            Options.OnChanged += HandleChange;
            error = Capture(() => StepMenu(false, true));
            Options.OnChanged -= HandleChange;
            return _firstCalls == 1;
        }

        private void StepMenu(bool isMenuHeld, bool isTriggerHeld)
        {
            var left = HandPlan.At(IdlePalm, Vector3.forward);
            left.IsMenuHeld = isMenuHeld;
            Vector3 direction = Game.IsSettingsOpen
                ? Game.MenuAnchor.TransformPoint(DrawPlusButton) - PickupOrigin
                : Vector3.forward;
            Step(left, HandPlan.At(PickupOrigin, direction, 0f, isTriggerHeld));
        }

        [UnityTest]
        public IEnumerator MenuChangeWithoutShutdown_AppliesOnceAndFinishesTheFrame()
        {
            Assert.IsTrue(PressDrawPlus(isDisposing: false, out Exception error));
            List<string> changes = _atNotification.FindChanges();
            string evidence = Describe(changes, error);
            TestContext.WriteLine(evidence);
            Assert.IsNull(error, evidence);
            Assert.AreEqual(56, Options[RangeOption.DrawCentimeters]);
            Assert.AreEqual(56, _observer.Session.PersonalDrawSettings.ActiveMaxDrawCm);
            Assert.AreEqual(_consumedAtNotification + 1, _observer.ConsumedFrames, evidence);
            _observer.AssertSingleRun(0);
            yield return null;
        }

        [UnityTest]
        public IEnumerator MenuChangeSubscriberDisposes_RestOfFrameStopsWithoutNewSession()
        {
            var session = Session;
            Assert.IsTrue(PressDrawPlus(isDisposing: true, out Exception error));
            yield return AssertStopped(session, _consumedAtNotification, error);
        }
    }
}

using System;
using BowSimulator.Flight;
using BowSimulator.Scoring;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Unit1Flight
{
    public sealed class Unit1FlightSameEventReentryEditModeTests
    {
        [Test]
        public void ArrowFlightController_SameEventFrontSubscriberStopsForShutdown_BlocksBackSubscriber()
        {
            GameObject go = new GameObject("Unit1SameEventFlightProbe");
            try
            {
                ArrowFlightController controller = go.AddComponent<ArrowFlightController>();
                var caster = new StubSegmentCaster(ArrowSurfaceMaterialSpec.CreatePreset(ArrowSurfaceKind.Target));
                controller.BindReferences(caster, body: null, colliders: Array.Empty<Collider>());
                controller.Configure(config: null, useManualStepping: true);

                int frontCalls = 0;
                int backCalls = 0;
                controller.OnFirstImpact += _ =>
                {
                    frontCalls++;
                    controller.StopForShutdown();
                    controller.StopForShutdown();
                };
                controller.OnFirstImpact += _ => backCalls++;

                controller.Launch(new ArrowLaunchParams(Vector3.zero, Vector3.forward, 48f));
                controller.StepFlight(0.02f);

                Assert.AreEqual(1, frontCalls);
                Assert.AreEqual(0, backCalls);
                Assert.IsTrue(controller.IsShutdownBlocked);
                Assert.IsFalse(controller.IsFlying);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ScoreSession_OnChanged_FrontSubscriberUnsubscribesBack_SkipsBackSubscriber()
        {
            var session = new ScoreSession();
            int frontCalls = 0;
            int backCalls = 0;

            void HandleBack() => backCalls++;
            void HandleFront()
            {
                frontCalls++;
                session.OnChanged -= HandleBack;
            }

            session.OnChanged += HandleFront;
            session.OnChanged += HandleBack;

            var ticket = new ShotTicket();
            session.Launch(ticket, Vector3.zero, hasAssist: false);

            Assert.AreEqual(1, frontCalls);
            Assert.AreEqual(0, backCalls);
            Assert.AreEqual(1, session.Shots);
        }

        [Test]
        public void ScoreSession_OnChanged_FrontCallsStopForShutdown_BlocksBackAndPreservesRecords()
        {
            var session = new ScoreSession();
            int frontCalls = 0;
            int backCalls = 0;
            int launchedEvents = 0;
            int insertedEvents = 0;

            void HandleLaunched(ScoreSession _) => launchedEvents++;
            void HandleInserted(ScoreSession _) => insertedEvents++;

            ScoreSession.OnShotLaunched += HandleLaunched;
            ScoreSession.OnRecordInserted += HandleInserted;
            try
            {
                var ticket = new ShotTicket();
                session.Launch(ticket, Vector3.zero, hasAssist: false);

                session.OnChanged += () =>
                {
                    frontCalls++;
                    session.StopForShutdown();
                    session.StopForShutdown();
                };
                session.OnChanged += () => backCalls++;

                bool isRecorded = session.TryRecord(
                    ticket,
                    new TargetFace(5),
                    new Vector3(0f, 0f, 5f),
                    Vector2.zero,
                    ImpactKind.Stuck);

                Assert.IsTrue(isRecorded);
                Assert.AreEqual(1, frontCalls);
                Assert.AreEqual(0, backCalls);
                Assert.IsTrue(session.IsShutdownBlocked);
                Assert.AreEqual(1, session.Shots);
                Assert.AreEqual(1, session.Entries);
                Assert.AreEqual(10, session.Total);

                // 종료 차단 뒤 후속 Launch/TryRecord/Clear 쓰기·정적 통지 0 확인 및 기록 보존
                var postTicket = new ShotTicket();
                session.Launch(postTicket, Vector3.zero, hasAssist: false);
                bool isPostRecorded = session.TryRecord(
                    postTicket,
                    new TargetFace(5),
                    new Vector3(0f, 0f, 5f),
                    Vector2.zero,
                    ImpactKind.Stuck);
                session.Clear();

                Assert.IsFalse(isPostRecorded);
                Assert.AreEqual(1, session.Shots);
                Assert.AreEqual(1, session.Entries);
                Assert.AreEqual(10, session.Total);
                Assert.AreEqual(1, launchedEvents);
                Assert.AreEqual(1, insertedEvents);
            }
            finally
            {
                ScoreSession.OnShotLaunched -= HandleLaunched;
                ScoreSession.OnRecordInserted -= HandleInserted;
            }
        }
    }
}

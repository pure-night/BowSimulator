using System;
using BowSimulator.Flight;
using BowSimulator.Scoring;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Unit1Flight
{
    public sealed class Unit1FlightObservationContractTests
    {
        [Test]
        public void ScoreSession_StaticEvents_FireOnceAtActualPointsAndUnsubscribeCleanly()
        {
            int createdCount = 0;
            int launchedCount = 0;
            int insertedCount = 0;
            ScoreSession observedCreated = null;
            ScoreSession observedLaunched = null;
            ScoreSession observedInserted = null;

            void HandleCreated(ScoreSession s)
            {
                createdCount++;
                observedCreated = s;
            }

            void HandleLaunched(ScoreSession s)
            {
                launchedCount++;
                observedLaunched = s;
            }

            void HandleInserted(ScoreSession s)
            {
                insertedCount++;
                observedInserted = s;
            }

            ScoreSession.OnSessionCreated += HandleCreated;
            ScoreSession.OnShotLaunched += HandleLaunched;
            ScoreSession.OnRecordInserted += HandleInserted;
            try
            {
                var session = new ScoreSession();
                Assert.AreEqual(1, createdCount);
                Assert.AreSame(session, observedCreated);
                Assert.AreEqual(0, launchedCount);
                Assert.AreEqual(0, insertedCount);

                var ticket = new ShotTicket();
                session.Launch(ticket, Vector3.zero, hasAssist: false);
                Assert.AreEqual(1, launchedCount);
                Assert.AreSame(session, observedLaunched);
                Assert.AreEqual(1, session.Shots);
                Assert.AreEqual(0, insertedCount);

                bool isRecorded = session.TryRecord(
                    ticket,
                    new TargetFace(5),
                    new Vector3(0f, 0f, 5f),
                    Vector2.zero,
                    ImpactKind.Stuck);
                Assert.IsTrue(isRecorded);
                Assert.AreEqual(1, insertedCount);
                Assert.AreSame(session, observedInserted);
                Assert.AreEqual(1, session.Entries);
                Assert.AreEqual(10, session.Total);

                bool isDuplicateRecorded = session.TryRecord(
                    ticket,
                    new TargetFace(5),
                    new Vector3(0f, 0f, 5f),
                    Vector2.zero,
                    ImpactKind.Stuck);
                Assert.IsFalse(isDuplicateRecorded);
                Assert.AreEqual(1, insertedCount);

                session.Clear();
                Assert.AreEqual(1, launchedCount);
                Assert.AreEqual(1, insertedCount);
            }
            finally
            {
                ScoreSession.OnSessionCreated -= HandleCreated;
                ScoreSession.OnShotLaunched -= HandleLaunched;
                ScoreSession.OnRecordInserted -= HandleInserted;
            }

            var afterSession = new ScoreSession();
            var afterTicket = new ShotTicket();
            afterSession.Launch(afterTicket, Vector3.zero, hasAssist: false);
            afterSession.TryRecord(afterTicket, new TargetFace(5), new Vector3(0f, 0f, 5f), Vector2.zero, ImpactKind.Stuck);
            Assert.AreEqual(1, createdCount);
            Assert.AreEqual(1, launchedCount);
            Assert.AreEqual(1, insertedCount);
        }

        [Test]
        public void ArrowSurfaceRegistry_RegistryCreated_ObservesActiveRegistrationAndWithdrawal()
        {
            int createdCount = 0;
            ArrowSurfaceRegistry observedRegistry = null;

            void HandleCreated(ArrowSurfaceRegistry r)
            {
                createdCount++;
                observedRegistry = r;
            }

            GameObject surfaceGo = null;
            GameObject ignoredGo = null;
            ArrowSurfaceRegistry.OnRegistryCreated += HandleCreated;
            try
            {
                var registry = new ArrowSurfaceRegistry();
                Assert.AreEqual(1, createdCount);
                Assert.AreSame(registry, observedRegistry);
                Assert.AreEqual(0, registry.SurfaceCount);
                Assert.AreEqual(0, registry.IgnoredCount);

                surfaceGo = new GameObject("Unit1SurfaceProbe");
                BoxCollider surfaceCollider = surfaceGo.AddComponent<BoxCollider>();
                ArrowSurfaceCollider surfaceMarker = surfaceGo.AddComponent<ArrowSurfaceCollider>();
                surfaceMarker.Initialize(registry, materialData: null, targetCollider: surfaceCollider);

                Assert.AreEqual(1, registry.SurfaceCount);
                Assert.IsTrue(registry.TryGetSurface(surfaceCollider, out ArrowSurfaceCollider resolved));
                Assert.AreSame(surfaceMarker, resolved);

                ignoredGo = new GameObject("Unit1IgnoreProbe");
                BoxCollider ignoredCollider = ignoredGo.AddComponent<BoxCollider>();
                ArrowFlightIgnoreMarker ignoreMarker = ignoredGo.AddComponent<ArrowFlightIgnoreMarker>();
                ignoreMarker.Initialize(registry, new Collider[] { ignoredCollider });

                Assert.AreEqual(1, registry.IgnoredCount);
                Assert.IsTrue(registry.IsIgnored(ignoredCollider));

                surfaceMarker.Unbind();
                Assert.AreEqual(0, registry.SurfaceCount);
                Assert.IsFalse(registry.TryGetSurface(surfaceCollider, out _));

                ignoreMarker.ShutdownForDispose();
                Assert.AreEqual(0, registry.IgnoredCount);
                Assert.IsFalse(registry.IsIgnored(ignoredCollider));

                // 종료 차단 후 재활성화해도 무시 목록 재등록이 차단되어야 한다.
                ignoredGo.SetActive(false);
                ignoredGo.SetActive(true);
                Assert.AreEqual(0, registry.IgnoredCount);
            }
            finally
            {
                ArrowSurfaceRegistry.OnRegistryCreated -= HandleCreated;
                if (surfaceGo != null) UnityEngine.Object.DestroyImmediate(surfaceGo);
                if (ignoredGo != null) UnityEngine.Object.DestroyImmediate(ignoredGo);
            }

            _ = new ArrowSurfaceRegistry();
            Assert.AreEqual(1, createdCount);
        }

        [Test]
        public void ArrowFlightController_FlightStarted_FiresOnceAndStopsAfterShutdown()
        {
            int startedCount = 0;
            ArrowFlightController observedController = null;

            void HandleFlightStarted(ArrowFlightController c)
            {
                startedCount++;
                observedController = c;
            }

            GameObject go = null;
            ArrowFlightController.OnFlightStarted += HandleFlightStarted;
            try
            {
                go = new GameObject("Unit1FlightControllerProbe");
                ArrowFlightController controller = go.AddComponent<ArrowFlightController>();
                var caster = new StubSegmentCaster(ArrowSurfaceMaterialSpec.CreatePreset(ArrowSurfaceKind.Target));
                controller.BindReferences(caster, body: null, colliders: Array.Empty<Collider>());
                controller.Configure(config: null, useManualStepping: true);

                var launch = new ArrowLaunchParams(Vector3.zero, Vector3.forward, 48f);
                controller.Launch(launch);

                Assert.AreEqual(1, startedCount);
                Assert.AreSame(controller, observedController);
                Assert.IsTrue(controller.IsFlying);

                controller.StopForShutdown();
                controller.StopForShutdown();
                Assert.IsTrue(controller.IsShutdownBlocked);
                Assert.IsFalse(controller.IsFlying);
                Assert.IsFalse(controller.enabled);

                controller.Launch(launch);
                Assert.AreEqual(1, startedCount);
                Assert.IsFalse(controller.IsFlying);
            }
            finally
            {
                ArrowFlightController.OnFlightStarted -= HandleFlightStarted;
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }

            GameObject afterGo = new GameObject("Unit1FlightControllerAfterUnsub");
            try
            {
                ArrowFlightController afterController = afterGo.AddComponent<ArrowFlightController>();
                var caster = new StubSegmentCaster(ArrowSurfaceMaterialSpec.CreatePreset(ArrowSurfaceKind.Target));
                afterController.BindReferences(caster, body: null, colliders: Array.Empty<Collider>());
                afterController.Configure(config: null, useManualStepping: true);
                afterController.Launch(new ArrowLaunchParams(Vector3.zero, Vector3.forward, 48f));
                Assert.AreEqual(1, startedCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(afterGo);
            }
        }

        [Test]
        public void ArrowFlightSimulation_HaltForShutdownInsideImpactCallback_HasZeroSubsequentWrites()
        {
            var sim = new ArrowFlightSimulation();
            var caster = new StubSegmentCaster(ArrowSurfaceMaterialSpec.CreatePreset(ArrowSurfaceKind.Target));
            var launch = new ArrowLaunchParams(Vector3.zero, Vector3.forward, 48f);
            sim.Launch(launch, config: null, caster);

            int impactCalls = 0;
            int endCalls = 0;
            float timeAtHalt = 0f;

            sim.Advance(
                0.02f,
                onImpact: info =>
                {
                    impactCalls++;
                    timeAtHalt = sim.SimulatedFlightTime;
                    sim.HaltForShutdown();
                    sim.HaltForShutdown();
                },
                onFlightEnded: _ => endCalls++);

            Assert.IsTrue(sim.IsHalted);
            Assert.IsFalse(sim.IsFlying);
            Assert.AreEqual(1, impactCalls);
            Assert.AreEqual(0, endCalls);
            Assert.AreEqual(0, sim.CompletedStepCount);
            Assert.AreEqual(1, sim.ImpactCount);
            Assert.AreEqual(timeAtHalt, sim.SimulatedFlightTime);

            int castsAtHalt = caster.CastCallCount;
            sim.Advance(0.05f, _ => impactCalls++, _ => endCalls++);
            sim.CancelFlight(_ => endCalls++);
            sim.Launch(launch, config: null, caster);

            Assert.AreEqual(castsAtHalt, caster.CastCallCount);
            Assert.AreEqual(1, impactCalls);
            Assert.AreEqual(0, endCalls);
            Assert.AreEqual(timeAtHalt, sim.SimulatedFlightTime);
            Assert.IsFalse(sim.IsFlying);
        }

        [Test]
        public void ArrowFlightSimulation_HaltForShutdownInsideSegmentCast_BlocksImpactStateWrites()
        {
            var sim = new ArrowFlightSimulation();
            var caster = new StubSegmentCaster(
                ArrowSurfaceMaterialSpec.CreatePreset(ArrowSurfaceKind.Target),
                hitFraction: 0.5f,
                onCast: () => sim.HaltForShutdown());
            var launch = new ArrowLaunchParams(Vector3.zero, Vector3.forward, 48f);
            sim.Launch(launch, config: null, caster);

            int impactCalls = 0;
            int endCalls = 0;
            sim.Advance(0.02f, _ => impactCalls++, _ => endCalls++);

            Assert.IsTrue(sim.IsHalted);
            Assert.IsFalse(sim.IsFlying);
            Assert.AreEqual(1, caster.CastCallCount);
            Assert.AreEqual(0, impactCalls);
            Assert.AreEqual(0, endCalls);
            Assert.AreEqual(0, sim.ImpactCount);
            Assert.IsFalse(sim.HasFirstImpact);
            Assert.IsFalse(sim.HasLastImpact);
            Assert.AreEqual(0, sim.CompletedStepCount);
            Assert.AreEqual(0f, sim.SimulatedFlightTime);
        }
    }
}

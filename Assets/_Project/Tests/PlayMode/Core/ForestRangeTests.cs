using System.Collections;
using BowSimulator.Core;
using BowSimulator.Equipment;
using BowSimulator.Settings;
using BowSimulator.Flight;
using BowSimulator.Gear;
using BowSimulator.RangeArt;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Core
{
    public sealed class ForestRangeTests
    {
        private Scene _scene;
        private RangeGame _game;
        private RangeVisual _range;
        private XROrigin _rig;
        private double _now;
        private RangePreferences _options;

        private void Configure(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "ForestRange") return;
            _scene = scene;
            _options = new RangePreferences(null);
            var game = FindInScene<RangeGame>();
            game.BindPreferences(_options);
            game.UseManualSimulation();
        }

        private T FindInScene<T>() where T : Component
        {
            foreach (var root in _scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found) return found;
            }
            Assert.Fail(typeof(T).Name);
            return null;
        }

        [UnitySetUp]
        public IEnumerator Open()
        {
            Assert.That(SceneUtility.GetScenePathByBuildIndex(0), Is.EqualTo("Assets/_Project/Scenes/ForestRange.unity"));
            SceneManager.sceneLoaded += Configure;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= Configure;
            yield return null;
            _game = FindInScene<RangeGame>();
            _game.enabled = false;
            _range = FindInScene<RangeVisual>();
            _rig = FindInScene<XROrigin>();
            _now = Time.unscaledTimeAsDouble;
            Physics.SyncTransforms();
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            SceneManager.sceneLoaded -= Configure;
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
        }

        private WeaponFrameOutput Step(Vector3 bow, Vector3 hand, float grip, float stringGrip,
            bool isMenu = false, bool isClick = false, Vector2? button = null, Vector2 stick = default)
        {
            var space = _rig.CameraFloorOffsetObject.transform;
            var leftPose = new Pose(space.InverseTransformPoint(bow), Quaternion.Inverse(space.rotation));
            var rightPose = new Pose(space.InverseTransformPoint(hand), Quaternion.Inverse(space.rotation));
            var left = new HandSample(true,true,true,true,true,leftPose,grip,stick,false,isMenu,false);
            var right = new HandSample(true,true,true,true,true,rightPose,stringGrip,default,false,false,isClick);
            if (button.HasValue)
            {
                var target = space.InverseTransformPoint(_game.MenuAnchor.TransformPoint(button.Value));
                rightPose.rotation = Quaternion.LookRotation(target - rightPose.position);
            }
            const float dt = 1f / 80f;
            _now += dt;
            return _game.Tick(in left,in right,leftPose,rightPose,true,_now,dt);
        }

        private Vector3 Equip(out Vector3 nock)
        {
            var bow = _range.Rack.BowSocket.position;
            var quiver = _range.Rack.QuiverSocket.position;
            for (int i = 0; i < 20; i++) Step(bow,quiver,0,0);
            var taken = Step(bow,quiver,1,1);
            Assert.That(taken.RightHand.State, Is.EqualTo(HandState.HoldingQuiver));
            Assert.That(taken.LeftHand.State, Is.EqualTo(HandState.HoldingBow));
            Vector3 hip = _game.Slots.Center(BodySlots.Right);
            for (int i = 0; i < 10; i++) Step(bow,hip,1,1);
            for (int i = 0; i < 12; i++) Step(bow,hip,1,0);
            Assert.That(_game.Gear.QuiverLocation, Is.EqualTo(GearLocation.Mounted));
            Assert.That(Step(bow,hip,1,1).RightHand.State, Is.EqualTo(HandState.HoldingArrow));
            var weapon = _game.GetComponent<WeaponControllerBehaviour>();
            bow = new Vector3(-4,1.3f,0.2f);
            nock = bow + weapon.Session.Profile.GetLocalRestingNockPosition();
            for (int i = 0; i < 12; i++) Step(bow,nock + Vector3.right * 0.3f,1,1);
            return bow;
        }

        [Test]
        public void MovingReleaseKeepsShotPoseAndTicketInTheSameFrame()
        {
            var bow = Equip(out var nock);
            int id = _game.Arrows.GetHeldArrowId(HandSide.Right);
            _options.Set(RangeOption.Impact, 1);
            Assert.IsTrue(Step(bow, nock, 1, 1).Events.HasArrowNocked);
            var pull = nock + new Vector3(0, -0.008f, -0.55f);
            for (int i = 0; i < 20; i++) Step(bow, pull, 1, 1);
            int launched = 0;
            _game.Arrows.OnArrowLaunched += (arrow, _) => launched = arrow;
            var before = _rig.transform.position;
            var shot = Step(bow, pull, 1, 0, stick: Vector2.right).Shot;
            Assert.IsTrue(shot.HasShot);
            Assert.AreEqual(id, launched);
            Assert.AreEqual(1, _game.Score.Shots);
            Assert.AreEqual(0, _game.Score.Entries);
            _game.Arrows.StepSimulation(0.2f);
            Assert.AreEqual(1, _game.Score.Entries);
            var delta = _rig.transform.position - before;
            Assert.AreEqual(1, launched);
            Assert.That(Vector3.Distance(delta, Vector3.right * 0.003125f), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(shot.TipPosition, new Vector3(-4.015896f, 1.342141f, 0.3897418f)), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(shot.Direction, new Vector3(-0.0211343f, 0.011268f, 0.9997131f)), Is.LessThan(1e-5f));
            Assert.That(shot.InitialSpeedMetersPerSecond, Is.EqualTo(47.96457f).Within(1e-4f));
            Assert.AreEqual(5, _game.Score.Total);
            Assert.IsTrue(_game.Score.Recent(0).HasAssist);
            TestContext.WriteLine($"FLOW: {delta:F7} {shot.TipPosition:F7} {shot.Direction:F7} {shot.InitialSpeedMetersPerSecond:F6} {launched} {_game.Score.Total}");
        }

        [Test]
        public void PauseOnReleaseLocksWithoutFiringOrQueuingAnotherShot()
        {
            var bow = Equip(out var nock);
            Assert.IsTrue(Step(bow, nock, 1, 1).Events.HasArrowNocked);
            var pull = nock + new Vector3(0, -0.008f, -0.55f);
            for (int i = 0; i < 20; i++) Step(bow, pull, 1, 1);
            _game.SendMessage("OnApplicationPause", true);
            var frame = Step(bow, pull, 1, 0, stick: Vector2.right);
            Assert.IsTrue(frame.Events.ShouldPauseLocomotion);
            Assert.IsTrue(frame.Events.HasAimCancelled);
            Assert.IsTrue(frame.Events.HasDroppedArrow);
            Assert.AreEqual(Vector3.zero, frame.Events.ArrowDropVelocity);
            Assert.IsFalse(frame.Weapon.IsSafetyLocked);
            Assert.IsFalse(frame.Shot.HasShot);
            _game.SendMessage("OnApplicationPause", false);
            for (int i = 0; i < 80; i++) Assert.IsFalse(Step(bow, pull, 1, 0).Shot.HasShot);
            Assert.AreEqual(0, _game.Score.Shots);
        }

        [Test]
        public void PausedDrawStaysLockedUntilReleaseCancelsIt()
        {
            var bow = Equip(out var nock);
            Assert.IsTrue(Step(bow, nock, 1, 1).Events.HasArrowNocked);
            var pull = nock + new Vector3(0, -0.008f, -0.55f);
            for (int i = 0; i < 20; i++) Step(bow, pull, 1, 1);
            _game.SendMessage("OnApplicationPause", true);
            var locked = Step(bow, pull, 1, 1);
            Assert.IsTrue(locked.Weapon.IsSafetyLocked);
            Assert.IsFalse(locked.Shot.HasShot);
            Assert.IsTrue(Step(bow, pull, 1, 0).Events.HasAimCancelled);
            _game.SendMessage("OnApplicationPause", false);
            Assert.IsFalse(Step(bow, pull, 1, 0).Weapon.IsSafetyLocked);
            Assert.AreEqual(0, _game.Score.Shots);
        }

        [UnityTest]
        public IEnumerator ManualClockOnlyAdvancesWithExplicitSimulation()
        {
            var arrows = _game.Arrows;
            var target = _range.GetTargetFace(0);
            var shot = new ArrowLaunchParams(target.position + target.forward * 2f, -target.forward, 48f);
            var id = arrows.FireArrowForTest(shot);
            Assert.IsTrue(arrows.TryGetArrowInstance(id, out _, out var flight, out _));
            Assert.IsTrue(flight.UseManualStepping);
            Assert.IsTrue(arrows.FieldManager.UseManualTick);
            float start = arrows.FieldManager.ElapsedTimeSeconds;
            Tick(0);
            yield return null;
            Assert.AreEqual(0f, flight.SimulatedFlightTime);
            Assert.AreEqual(start, arrows.FieldManager.ElapsedTimeSeconds);
            arrows.StepSimulation(0.0125f);
            // §4.1 비행만 5ms씩 진행한다. 남은 2.5ms는 다음 틱으로 이월한다.
            Assert.That(flight.SimulatedFlightTime, Is.EqualTo(0.010f).Within(1e-5f));
            Assert.That(arrows.FieldManager.ElapsedTimeSeconds - start, Is.EqualTo(0.0125f).Within(1e-5f));
            arrows.StepSimulation(0.0125f);
            Assert.That(flight.SimulatedFlightTime, Is.EqualTo(0.025f).Within(1e-5f));
            Assert.That(arrows.FieldManager.ElapsedTimeSeconds - start, Is.EqualTo(0.025f).Within(1e-5f));
            arrows.StepSimulation(0.1f);
            Assert.AreEqual(1, _game.Score.Entries);
        }

        [Test]
        public void OptionsReachConsumersAndLoadedDrawLimitStaysFixed()
        {
            var bow = Equip(out var nock);
            Assert.IsTrue(Step(bow, nock, 1, 1).Events.HasArrowNocked);
            var session = _game.GetComponent<WeaponControllerBehaviour>().Session;
            int[] values = { 1, 1, 1, 1, 60, 1, 1, 1, 75, 35, 55 };
            Assert.AreEqual(RangePreferences.Count, values.Length);
            for (int i = 0; i < values.Length; i++)
                Assert.IsTrue(_options.Set((RangeOption)i, values[i]));
            Assert.AreEqual(GripMode.Toggle, session.GetConfiguredGripMode(HandSide.Left));
            Assert.AreEqual(GripMode.Toggle, session.GetConfiguredGripMode(HandSide.Right));
            Assert.AreEqual(GripMode.Hold, session.GetActiveGripMode(HandSide.Left));
            Assert.AreEqual(60, session.PersonalDrawSettings.ConfiguredMaxDrawCm);
            Assert.AreEqual(55, session.PersonalDrawSettings.ActiveMaxDrawCm);
            Assert.AreEqual(0.75f, _options.HapticGain);
            Assert.That(FlowProbe.Read<Color>(FindInScene<HologramBodyVisual>(), "_color").a,
                Is.EqualTo(0.35f).Within(1e-5f));
            Assert.That(FlowProbe.Read<Color>(FindInScene<GhostControllerVisual>(), "_color").a,
                Is.EqualTo(0.55f).Within(1e-5f));
            var before = _rig.transform.position;
            for (int i = 0; i < 20; i++)
                Step(bow, nock - Vector3.forward * 0.55f, 1, 1, stick: Vector2.right);
            Assert.AreEqual(before, _rig.transform.position);
            var travel = session.Motion;
            Assert.IsTrue(FlowProbe.Read<bool>(travel, "_isSmooth"));
            Assert.IsTrue(_game.Arrows.IsReticleVisible);
            Assert.IsTrue(_game.Arrows.IsTrajectoryVisible);
            Assert.IsTrue(_game.Arrows.IsImpactMarkerVisible);
        }

        [UnityTest]
        public IEnumerator DisposeTwiceDuringFlightDetachesCallbacksBeforeDeferredDestruction()
        {
            var arrows = _game.Arrows;
            var field = arrows.FieldManager;
            var session = _game.GetComponent<WeaponControllerBehaviour>().Session;
            var travel = session.Motion;
            var menuRoot = _game.MenuAnchor;
            var manager = FlowProbe.Read<object>(_game, "_game");
            var ui = FlowProbe.Read<object>(manager, "_ui");
            var menu = FlowProbe.Read<object>(ui, "_menu");
            var registry = FlowProbe.Read<ArrowSurfaceRegistry>(manager, "_surfaces");
            var target = _range.GetTargetFace(0);
            int id = arrows.FireArrowForTest(new ArrowLaunchParams(target.position + target.forward * 2f,
                -target.forward, 48f));
            Assert.IsTrue(arrows.TryGetArrowInstance(id, out var root, out var flight, out _));
            Assert.IsNotNull(FlowProbe.Read<object>(flight, "OnFlightEnded"));
            Assert.IsNotNull(FlowProbe.Read<object>(_options, "OnChanged"));
            Assert.IsNotNull(FlowProbe.Read<object>(travel, "OnPrepare"));
            Assert.IsNotNull(FlowProbe.Read<object>(_game.Score, "OnChanged"));
            Assert.Greater(arrows.BoundSurfaceCount, 0);
            _game.Dispose();
            _game.Dispose();
            Assert.IsNull(session.Motion);
            Assert.IsNull(FlowProbe.Read<object>(travel, "OnPrepare"));
            Assert.IsNull(FlowProbe.Read<object>(session, "OnArrowFired"));
            Assert.IsNull(FlowProbe.Read<object>(_options, "OnChanged"));
            Assert.IsNull(FlowProbe.Read<object>(_game.Score, "OnChanged"));
            Assert.IsNull(FlowProbe.Read<object>(menu, "OnRecall"));
            Assert.IsNull(FlowProbe.Read<object>(ui, "OnRecallRequested"));
            Assert.IsNull(FlowProbe.Read<object>(flight, "OnFlightEnded"));
            Assert.IsNull(FlowProbe.Read<object>(flight, "OnAnyImpact"));
            Assert.IsNull(FlowProbe.Read<object>(field, "OnArrowRemoved"));
            Assert.AreEqual(0, field.TotalTrackedCount);
            Assert.AreEqual(0, arrows.BoundSurfaceCount);
            Assert.AreEqual(0, arrows.ActiveArrowCount);
            Assert.AreEqual(0, arrows.PoolCapacity);
            Assert.AreEqual(0, FlowProbe.Read<IDictionary>(registry, "_surfaceByCollider").Count);
            Assert.AreEqual(0, FlowProbe.Read<System.Collections.Generic.HashSet<Collider>>(registry, "_ignoredColliders").Count);
            Assert.Throws<System.InvalidOperationException>(() => Tick(0));
            Assert.IsFalse(root.gameObject.activeSelf);
            yield return null;
            Assert.IsTrue(root == null && menuRoot == null);
            Assert.AreEqual(0, _game.Score.Entries);
        }

        [Test]
        public void A1_RackToRecovery_ThreeConsecutiveShotsWithOneArrow()
        {
            var bow = Equip(out var nock);
            int id = _game.Arrows.GetHeldArrowId(HandSide.Right);
            for (int lap = 1; lap <= 3; lap++)
            {
                Assert.That(Step(bow,nock,1,1).Events.HasArrowNocked, Is.True);
                var pull = nock + new Vector3(0,-0.008f,-0.55f);
                for (int i = 0; i < 20; i++) Step(bow,pull,1,1);
                Assert.That(Step(bow,pull,1,0).Shot.HasShot, Is.True);
                _game.Arrows.StepSimulation(0.2f);
                Assert.That(_game.Score.Entries, Is.EqualTo(lap));
                Assert.That(_game.Score.Recent(0).Points, Is.Positive);
                Assert.That(_game.Arrows.TryGetArrowInstance(id,out var root,out _,out _), Is.True);
                var middle = root.position + root.forward * 0.45f;
                Step(bow,middle,1,0);
                Assert.That(Step(bow,middle,1,1).RightHand.State, Is.EqualTo(HandState.HoldingEmbeddedArrow));
                var back = middle - root.forward * 0.13f;
                for (int i = 0; i < 12; i++) Step(bow,back,1,1);
                Assert.That(_game.Arrows.GetHeldArrowId(HandSide.Right), Is.EqualTo(id));
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void S3_AllSettingsWithEmptyStringNockedAndDrawn(int phase)
        {
            var bow = Equip(out var nock);
            var hand = nock + Vector3.right * 0.3f;
            if (phase > 0)
            {
                Assert.That(Step(bow,nock,1,1).Events.HasArrowNocked, Is.True);
                hand = nock - Vector3.forward * (phase == 2 ? 0.4f : 0f);
            }
            for (int i = 0; i < 20; i++) Step(bow,hand,1,1);
            if (phase == 2) Assert.That(_game.LastFrame.Weapon.DrawRatio, Is.GreaterThan(0.5f));
            Step(bow,hand,1,1,true);
            void Click(Vector2 button)
            {
                Step(bow,hand,1,1,false,false,button);
                var result = Step(bow,hand,1,1,false,true,button);
                Assert.That(result.Shot.HasShot, Is.False);
                Assert.That(result.Weapon.IsSafetyLocked, Is.EqualTo(phase > 0));
            }
            var rows = new (RangeOption option, int initial, int afterMinus, int afterPlus)[]
            {
                (RangeOption.LeftGrip, 0, 0, 1),
                (RangeOption.RightGrip, 0, 0, 1),
                (RangeOption.MoveMode, 2, 1, 2),
                (RangeOption.TurnMode, 0, 0, 1),
                (RangeOption.DrawCentimeters, 55, 54, 55),
                (RangeOption.Haptics, 50, 25, 50),
                (RangeOption.Reticle, 0, 0, 1),
                (RangeOption.Trajectory, 0, 0, 1),
                (RangeOption.Impact, 0, 0, 1),
                (RangeOption.BodyOpacity, 25, 20, 25),
                (RangeOption.ControllerOpacity, 45, 40, 45)
            };
            Assert.That(rows.Length, Is.EqualTo(RangePreferences.Count));
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                int x = i < 6 ? -427 : 10;
                int y = 204 - i % 6 * 73;
                Assert.That(_options[row.option], Is.EqualTo(row.initial), row.option.ToString());
                Click(new Vector2(x + 179,y));
                Assert.That(_options[row.option], Is.EqualTo(row.afterMinus), row.option.ToString());
                Click(new Vector2(x + 391,y));
                Assert.That(_options[row.option], Is.EqualTo(row.afterPlus), row.option.ToString());
            }
            Assert.That(_options[RangeOption.LeftGrip], Is.EqualTo(1));
            Assert.That(_options.HasAssist, Is.True);
            Click(new Vector2(-219,-276));
            Click(new Vector2(219,-276));
            Click(new Vector2(352,296));
            Assert.That(_game.IsSettingsOpen, Is.False);
            for (int i = 0; i < 100; i++) Step(bow,hand,1,1,false,true);
            Assert.That(_game.Score.Shots, Is.Zero);
            Assert.That(_game.Gear.BowLocation, Is.EqualTo(GearLocation.Held));
        }

        private WeaponFrameOutput Tick(float grip, bool isMenuPressed = false, bool isSelecting = false)
        {
            var space = _rig.CameraFloorOffsetObject.transform;
            Pose palm = new Pose(space.InverseTransformPoint(_range.Rack.BowSocket.position), Quaternion.identity);
            Pose other = new Pose(new Vector3(0.4f,1f,0.25f), Quaternion.identity);
            var left = new HandSample(true,true,true,true,true,palm,grip,default,false,isMenuPressed,isSelecting);
            var right = new HandSample(true,true,true,true,true,other,0,default,false,false,false);
            const float dt = 1f / 80f;
            _now += dt;
            return _game.Tick(in left,in right,palm,other,true,_now,dt);
        }

        [Test]
        public void RackAndMenu_S3_NoDelayedShotOrRepeatedToggle()
        {
            Assert.That(_rig.Camera.CompareTag("MainCamera"), Is.True);
            Assert.That(_rig.RequestedTrackingOriginMode, Is.EqualTo(XROrigin.TrackingOriginMode.Floor));
            Assert.That(_game.Gear.BowLocation, Is.EqualTo(GearLocation.OnRack));
            Assert.That(_game.Gear.QuiverLocation, Is.EqualTo(GearLocation.OnRack));
            for (int i = 0; i < 20; i++) Tick(0);
            Assert.That(Tick(1).LeftHand.State, Is.EqualTo(HandState.HoldingBow));
            Assert.That(_game.Gear.BowLocation, Is.EqualTo(GearLocation.Held));
            for (int i = 0; i < 10; i++)
            {
                var held = Tick(1,true,true);
                Assert.That(_game.IsSettingsOpen, Is.True);
                Assert.That(held.LeftHand.IsLocked, Is.True);
                Assert.That(held.Shot.HasShot, Is.False);
            }
            Tick(1,false,true);
            Tick(1,true,true);
            Assert.That(_game.IsSettingsOpen, Is.False);
            for (int i = 0; i < 80; i++) Assert.That(Tick(1,false,true).Shot.HasShot, Is.False);
            Assert.That(_game.Score.Shots, Is.Zero);
        }

        [Test]
        public void FiveActualFaces_RecordFrontHitsOnTheLiveScoreboard()
        {
            Assert.That(_range.TargetCount, Is.EqualTo(5));
            Assert.That(_game.Arrows.BoundSurfaceCount, Is.GreaterThan(5));
            int[] distances = {5,10,20,30,50};
            for (int i = 0; i < distances.Length; i++)
            {
                var target = _range.GetTargetFace(i);
                Assert.That(Vector3.Dot(target.forward, Vector3.back), Is.GreaterThan(0.9f));
                var shot = new ArrowLaunchParams(target.position + target.forward * 2f, -target.forward, 48f);
                _game.Arrows.FireArrowForTest(shot, false);
                _game.Arrows.StepSimulation(0.1f);
                Assert.That(_game.Score.Entries, Is.EqualTo(i + 1), target.name);
                Assert.That(_game.Score.Recent(0).Face.Range, Is.EqualTo(distances[i]));
                Assert.That(_game.Score.Recent(0).Points, Is.EqualTo(10));
            }
            Assert.That(_game.Score.Total, Is.EqualTo(50));
        }
    }
}

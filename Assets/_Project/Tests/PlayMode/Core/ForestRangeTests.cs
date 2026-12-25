using System.Collections;
using BowSimulator.Core;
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
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            _scene = SceneManager.GetSceneByBuildIndex(0);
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
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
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

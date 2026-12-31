using System.Collections;
using BowSimulator.Core;
using BowSimulator.Flight.Recovery;
using BowSimulator.Gear;
using BowSimulator.RangeArt;
using BowSimulator.Settings;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Gate01Core
{
    public sealed class Gate01CoreSameFrameNockTests
    {
        private const float Dt = 1f / 80f;

        private Scene _scene;
        private RangeGame _game;
        private RangeVisual _range;
        private XROrigin _rig;
        private RangePreferences _options;
        private double _now;

        private void Configure(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "ForestRange") return;
            _scene = scene;
            _options = new RangePreferences(null);
            RangeGame game = FindInScene<RangeGame>();
            game.BindPreferences(_options);
            game.UseManualSimulation();
        }

        private T FindInScene<T>() where T : Component
        {
            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }

            Assert.Fail($"Missing {typeof(T).Name}");
            return null;
        }

        [UnitySetUp]
        public IEnumerator Open()
        {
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
            if (_scene.IsValid() && _scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        private WeaponFrameOutput Step(
            Vector3 leftPos,
            Vector3 rightPos,
            float leftGrip,
            float rightGrip,
            Quaternion? leftRot = null,
            Quaternion? rightRot = null)
        {
            Transform space = _rig.CameraFloorOffsetObject.transform;
            Quaternion invSpaceRot = Quaternion.Inverse(space.rotation);
            Pose leftPose = new Pose(space.InverseTransformPoint(leftPos), invSpaceRot * (leftRot ?? Quaternion.identity));
            Pose rightPose = new Pose(space.InverseTransformPoint(rightPos), invSpaceRot * (rightRot ?? Quaternion.identity));
            HandSample left = new HandSample(true, true, true, true, true, leftPose, leftGrip, default, false, false, false);
            HandSample right = new HandSample(true, true, true, true, true, rightPose, rightGrip, default, false, false, false);
            _now += Dt;
            return _game.Tick(in left, in right, leftPose, rightPose, true, _now, Dt);
        }

        private Vector3 DropBowOnGround(Vector3 targetPos)
        {
            Vector3 rackBow = _range.Rack.BowSocket.position;
            Vector3 idle = new Vector3(-4.5f, 1.3f, -2.5f);
            Step(rackBow, idle, 0f, 0f);
            Step(rackBow, idle, 1f, 0f);
            Step(rackBow - Vector3.forward * 0.5f, idle, 1f, 0f);
            for (int i = 0; i < 12; i++)
            {
                Step(targetPos, idle, 1f, 0f);
            }

            Step(targetPos, idle, 0f, 0f);
            Assert.AreEqual(GearLocation.Ground, _game.Gear.BowLocation);
            LongbowVisual bow = FindInScene<LongbowVisual>();
            Rigidbody rb = bow.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
            }

            bow.transform.SetPositionAndRotation(targetPos, Quaternion.identity);
            Physics.SyncTransforms();
            return bow.Grip.position;
        }

        [TestCase(HandSide.Left)]
        [TestCase(HandSide.Right)]
        public void SimultaneousNearPickup_BowAndDroppedArrow_SameFrameNock_TransfersOriginalIdWithoutDuplicate(HandSide bowHand)
        {
            HandSide arrowHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
            WeaponControllerBehaviour weapon = _game.GetComponent<WeaponControllerBehaviour>();

            Vector3 bowDropPoint = new Vector3(-4f, 1.3f, -1.2f);
            Vector3 bowGripWorld = DropBowOnGround(bowDropPoint);
            Vector3 restingNockWorld = bowGripWorld + weapon.Session.Profile.GetLocalRestingNockPosition();

            // Place dropped arrow 3.5cm to the side of resting nock and angled 28 deg yaw:
            // - Arrow nock is within 4cm nock radius and 35 deg nock angle -> same-frame nock triggers.
            // - Arrow shaft stays >11cm away from bow grip -> bow hand sees ONLY GroundBow (not DroppedArrow).
            Vector3 arrowNockWorld = restingNockWorld + Vector3.right * 0.035f;
            Quaternion arrowRot = Quaternion.Euler(0f, 28f, 0f);
            int droppedId = _game.Arrows.SpawnDroppedArrowForTest(arrowNockWorld, arrowRot);
            int fieldBefore = _game.Arrows.FieldManager.CountedFieldArrowCount;
            int activeBefore = _game.Arrows.ActiveArrowCount;
            int pooledBefore = _game.Arrows.PooledAvailableCount;

            Assert.AreEqual(1, fieldBefore);

            Vector3 leftPos = bowHand == HandSide.Left ? bowGripWorld : arrowNockWorld;
            Vector3 rightPos = bowHand == HandSide.Right ? bowGripWorld : arrowNockWorld;
            Quaternion leftRot = bowHand == HandSide.Left ? Quaternion.identity : arrowRot;
            Quaternion rightRot = bowHand == HandSide.Right ? Quaternion.identity : arrowRot;

            // Pre-frame with hands in position, grip 0.
            Step(leftPos, rightPos, 0f, 0f, leftRot, rightRot);

            // Same-frame simultaneous near grab of ground bow + dropped arrow -> immediate same-frame nock.
            WeaponFrameOutput nockedFrame = Step(leftPos, rightPos, 1f, 1f, leftRot, rightRot);

            int fieldAfter = _game.Arrows.FieldManager.CountedFieldArrowCount;
            int activeAfter = _game.Arrows.ActiveArrowCount;
            int pooledAfter = _game.Arrows.PooledAvailableCount;
            int nockedId = _game.Arrows.NockedArrowId;
            bool hasOriginalSnap = _game.Arrows.FieldManager.TryGetArrowSnapshot(droppedId, out FieldArrowSnapshot originalSnap);

            TestContext.WriteLine(
                $"[D1-SameFrame] bowHand={bowHand}: HasArrowNocked={nockedFrame.Events.HasArrowNocked}, " +
                $"droppedId={droppedId}, nockedId={nockedId}, " +
                $"field={fieldBefore}->{fieldAfter}, active={activeBefore}->{activeAfter}, pooled={pooledBefore}->{pooledAfter}, " +
                $"originalSnapState={(hasOriginalSnap ? originalSnap.State.ToString() : "Missing")}");

            Assert.IsTrue(nockedFrame.Events.HasArrowNocked, "Expected same-frame nock.");
            Assert.IsTrue(nockedFrame.Weapon.HasArrowNocked);
            Assert.AreEqual(bowHand, nockedFrame.Weapon.BowHand);
            Assert.AreEqual(arrowHand, nockedFrame.Weapon.StringHand);
            Assert.AreEqual(droppedId, nockedId, "Original dropped arrow ID must be the sole nocked arrow.");
            Assert.AreEqual(0, _game.Arrows.GetHeldArrowId(HandSide.Left));
            Assert.AreEqual(0, _game.Arrows.GetHeldArrowId(HandSide.Right));
            Assert.AreEqual(fieldBefore - 1, fieldAfter, "Field arrow count must decrease by 1.");
            Assert.IsTrue(hasOriginalSnap);
            Assert.AreEqual(FieldArrowState.Nocked, originalSnap.State, "Original arrow must transition to Nocked.");
            Assert.AreEqual(activeBefore, activeAfter, "Zero new/duplicate arrows allowed.");
            Assert.AreEqual(pooledBefore, pooledAfter, "Zero extra arrows rented from pool.");
            Assert.AreEqual(GearLocation.Held, _game.Gear.BowLocation);
            Assert.AreEqual(bowHand, _game.Gear.BowHeldHand);

            // Draw and fire to verify the original ID actually launches cleanly.
            int launchedId = 0;
            _game.Arrows.OnArrowLaunched += (id, _) => launchedId = id;
            Vector3 pullPos = restingNockWorld - Vector3.forward * 0.45f;
            Vector3 leftPull = bowHand == HandSide.Left ? bowGripWorld : pullPos;
            Vector3 rightPull = bowHand == HandSide.Right ? bowGripWorld : pullPos;
            for (int i = 0; i < 20; i++)
            {
                Step(leftPull, rightPull, 1f, 1f);
            }

            WeaponFrameOutput shot = Step(leftPull, rightPull, bowHand == HandSide.Left ? 1f : 0f, bowHand == HandSide.Right ? 1f : 0f);
            Assert.IsTrue(shot.Shot.HasShot);
            Assert.AreEqual(droppedId, launchedId, "Launched arrow must retain original dropped ID.");
        }

        [TestCase(HandSide.Left)]
        [TestCase(HandSide.Right)]
        public void SimultaneousNearPickup_BowAndDroppedArrow_NextFrameNock_TransfersOriginalIdWithoutDuplicate(HandSide bowHand)
        {
            HandSide arrowHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
            WeaponControllerBehaviour weapon = _game.GetComponent<WeaponControllerBehaviour>();

            Vector3 bowDropPoint = new Vector3(-4f, 1.3f, -1.2f);
            Vector3 bowGripWorld = DropBowOnGround(bowDropPoint);
            Vector3 restingNockWorld = bowGripWorld + weapon.Session.Profile.GetLocalRestingNockPosition();
            // Place arrow 10cm to the side so it does NOT nock on the grab frame, then move to nock on the next frame.
            Vector3 outsideNockPos = restingNockWorld + Vector3.right * 0.10f;

            int droppedId = _game.Arrows.SpawnDroppedArrowForTest(outsideNockPos, Quaternion.identity);
            int fieldBefore = _game.Arrows.FieldManager.CountedFieldArrowCount;
            int activeBefore = _game.Arrows.ActiveArrowCount;
            int pooledBefore = _game.Arrows.PooledAvailableCount;

            Vector3 leftGrabPos = bowHand == HandSide.Left ? bowGripWorld : outsideNockPos;
            Vector3 rightGrabPos = bowHand == HandSide.Right ? bowGripWorld : outsideNockPos;

            Step(leftGrabPos, rightGrabPos, 0f, 0f);

            // Frame N: simultaneous grab (no nock yet).
            WeaponFrameOutput grabFrame = Step(leftGrabPos, rightGrabPos, 1f, 1f);
            Assert.IsFalse(grabFrame.Events.HasArrowNocked);
            Assert.AreEqual(droppedId, _game.Arrows.GetHeldArrowId(arrowHand));
            Assert.AreEqual(fieldBefore - 1, _game.Arrows.FieldManager.CountedFieldArrowCount);

            // Frame N+1: move arrow hand into resting nock -> nock occurs on next frame.
            Vector3 leftNockPos = bowHand == HandSide.Left ? bowGripWorld : restingNockWorld;
            Vector3 rightNockPos = bowHand == HandSide.Right ? bowGripWorld : restingNockWorld;
            WeaponFrameOutput nextFrame = Step(leftNockPos, rightNockPos, 1f, 1f);

            int fieldAfter = _game.Arrows.FieldManager.CountedFieldArrowCount;
            int activeAfter = _game.Arrows.ActiveArrowCount;
            int pooledAfter = _game.Arrows.PooledAvailableCount;
            int nockedId = _game.Arrows.NockedArrowId;
            bool hasOriginalSnap = _game.Arrows.FieldManager.TryGetArrowSnapshot(droppedId, out FieldArrowSnapshot originalSnap);

            TestContext.WriteLine(
                $"[D1-NextFrame] bowHand={bowHand}: HasArrowNocked={nextFrame.Events.HasArrowNocked}, " +
                $"droppedId={droppedId}, nockedId={nockedId}, " +
                $"field={fieldBefore}->{fieldAfter}, active={activeBefore}->{activeAfter}, pooled={pooledBefore}->{pooledAfter}");

            Assert.IsTrue(nextFrame.Events.HasArrowNocked);
            Assert.AreEqual(droppedId, nockedId);
            Assert.AreEqual(0, _game.Arrows.GetHeldArrowId(HandSide.Left));
            Assert.AreEqual(0, _game.Arrows.GetHeldArrowId(HandSide.Right));
            Assert.AreEqual(fieldBefore - 1, fieldAfter);
            Assert.IsTrue(hasOriginalSnap);
            Assert.AreEqual(FieldArrowState.Nocked, originalSnap.State);
            Assert.AreEqual(activeBefore, activeAfter);
            Assert.AreEqual(pooledBefore, pooledAfter);
        }
    }
}

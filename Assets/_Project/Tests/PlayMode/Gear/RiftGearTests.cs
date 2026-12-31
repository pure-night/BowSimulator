using System.Collections;
using BowSimulator.Equipment;
using BowSimulator.Gear;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Gear
{
    public sealed class RiftGearTests
    {
        private RangeGearTestRig _rig;
        private HandFrameInput _left;
        private HandFrameInput _right;

        [UnitySetUp]
        public IEnumerator StartRig()
        {
            _rig = new RangeGearTestRig();
            // The rig destroys temporary quad colliders at end of frame.
            yield return null;
            Assert.That(_rig.Quiver.GetComponentsInChildren<MeshCollider>(true), Is.Empty);
            _left = HandFrameInput.CreateConnected(_rig.HeadCenter + new Vector3(-0.3f, -0.3f, 0.4f), Quaternion.identity, 0f);
            _right = HandFrameInput.CreateConnected(_rig.HeadCenter + new Vector3(0.3f, -0.3f, 0.4f), Quaternion.identity, 0f);
        }

        [TearDown]
        public void DisposeRig()
        {
            _rig?.Dispose();
            _rig = null;
        }

        [TestCase(-0.38f, 0.18f, 0.08f, false, false)]
        [TestCase(0.38f, 0.18f, 0.08f, false, false)]
        [TestCase(0f, -0.12f, -0.36f, false, false)]
        [TestCase(-0.39f, -0.10f, -0.28f, true, false)]
        [TestCase(0.39f, -0.10f, -0.28f, true, true)]
        public void BackEntryShowsRingPulsesOnceAndMounts(float x, float y, float z, bool hidden, bool estimate)
        {
            _rig.GrabQuiverFromRack(HandSide.Right, ref _left, ref _right);
            _right.Position = _rig.Slots.World(new Vector3(x, y, z));
            Step();
            Assert.AreEqual(HandSide.Right, _rig.Gear.BackMountFeedback);
            _right.HasValidPosition = !hidden;
            _right.HasEstimatedPosition = estimate;
            if (hidden) _right.Position = _rig.Slots.World(new Vector3(x, 0.23f, 0.08f));
            Step();
            Assert.IsNull(_rig.Gear.BackMountFeedback);
            Assert.IsTrue(_rig.Gear.IsSlotHighlighted(BodySlots.Back, out bool occupied));
            Assert.IsFalse(occupied);
            _right.GripValue = 0f;
            Step();
            Assert.AreEqual(GearLocation.Mounted, _rig.Gear.QuiverLocation);
            Assert.AreEqual(BodySlots.Back, _rig.Gear.QuiverSlot);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void OriginResetNeverSweepsThroughRackButWalkingStillBlocks(int transition)
        {
            var rack = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                rack.transform.position = new Vector3(-2f, 1f, -3f);
                rack.transform.localScale = new Vector3(1f, 1f, 0.1f);
                Physics.SyncTransforms();
                var session = new WeaponExecutionSession(_rig.WeaponProfile, _rig.InteractionConfig,
                    obstacleQuery: new PhysicsWeaponObstacleQuery());
                var far = new Vector3(-2f, 1f, -2f);
                var near = new Vector3(-2f, 1f, -3.85f);
                var hand = HandFrameInput.CreateConnected(far, Quaternion.identity);
                WeaponFrameOutput Frame() => session.Step(WeaponFrameInput.CreateDefault(0.0125f, 1, hand, hand));
                if (transition != 1) Frame();
                if (transition == 0) session.ResetHandOrigins();
                else
                {
                    hand.IsConnected = transition == 3;
                    hand.HasValidPosition = false;
                    Frame();
                    hand.IsConnected = true;
                    hand.HasEstimatedPosition = true;
                    Frame();
                }
                hand = HandFrameInput.CreateConnected(near, Quaternion.identity);
                var first = Frame();
                // 03 §3.5·§4.1 승인 정정: transition 2(정상->완전 상실->복귀 첫 0.0125s)는 0.1s 확인 전이므로 마지막 표시 위치(far)를 유지한다.
                var expectedFirst = transition == 2 ? far : near;
                Assert.AreEqual(expectedFirst, first.LeftHand.VirtualPosition);
                Assert.AreEqual(expectedFirst, first.RightHand.VirtualPosition);
                for (int i = 0; i < 40; i++) Frame();
                hand.Position = far;
                Assert.Less(Frame().RightHand.VirtualPosition.z, -3f);
            }
            finally
            {
                rack.SetActive(false);
                Object.Destroy(rack);
            }
        }

        private WeaponFrameOutput Step() => _rig.Step(ref _left, ref _right);

        [TestCase(HandSide.Left)]
        [TestCase(HandSide.Right)]
        public void LevelGripMatchesActualVirtualAndBowAxes(HandSide side)
        {
            float pitch = _rig.EquipmentProfile.GripPitchDegrees;
            var rotation = RangeInput.GripRotation(Quaternion.Euler(-pitch, 0f, 0f), pitch);
            _left.Rotation = _right.Rotation = rotation;
            _rig.GrabBowFromRack(side, ref _left, ref _right);
            var frame = Step();
            var hand = side == HandSide.Left ? frame.LeftHand : frame.RightHand;
            Assert.That(hand.State, Is.EqualTo(HandState.HoldingBow));
            Assert.That(Vector3.Distance(hand.ActualRotation * Vector3.forward, Vector3.forward), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(hand.VirtualRotation * Vector3.forward, Vector3.forward), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(frame.Weapon.BowRotation * Vector3.forward, Vector3.forward), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(_rig.Bow.transform.forward, Vector3.forward), Is.LessThan(1e-5f));
        }

        [TestCase(BodySlots.Left)]
        [TestCase(BodySlots.Right)]
        public void LookingDownAndLeaningStillMountsAtOriginalHip(int side)
        {
            _rig.GrabQuiverFromRack(HandSide.Right, ref _left, ref _right);
            _right.Position = _rig.Slots.Center(side) + Vector3.up * 0.14f;
            _rig.HeadForward = Quaternion.Euler(60f, 0f, 0f) * Vector3.forward;
            _rig.HeadCenter += new Vector3(0f, -0.18f, 0.12f);
            _rig.EyeHeight -= 0.18f;
            Step();
            // At 67% belt height the same lean overlaps the bow's back slot.
            Assert.That(_rig.Slots.Nearest(_right.Position), Is.EqualTo(BodySlots.Back));
            Assert.That(_rig.Gear.HighlightedSlot, Is.EqualTo(side));
            _right.GripValue = 0f;
            Step();
            Assert.That(_rig.Gear.QuiverSlot, Is.EqualTo(side));
            Assert.That(_rig.Gear.QuiverLocation, Is.EqualTo(GearLocation.Mounted));
        }

        [TestCase(-0.27f)]
        [TestCase(0.27f)]
        public void SideOfBackMountsWithVisibleHand(float x)
        {
            _rig.GrabQuiverFromRack(HandSide.Left, ref _left, ref _right);
            _left.Position = _rig.Slots.World(new Vector3(x, -0.09f, -0.12f));
            Assert.That(_rig.Slots.Nearest(_left.Position), Is.EqualTo(-1));
            _left.GripValue = 0f;
            Step();
            Assert.That(_rig.Gear.QuiverSlot, Is.EqualTo(BodySlots.Back));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ShoulderEdgeOnlyHelpsAfterPositionLoss(bool hasEstimate)
        {
            _rig.GrabQuiverFromRack(HandSide.Right, ref _left, ref _right);
            _right.Position = _rig.Slots.World(new Vector3(0.25f, -0.04f, 0.02f));
            Step();
            Assert.That(_rig.Gear.HighlightedSlot, Is.EqualTo(-1));
            _right.HasValidPosition = false;
            _right.HasEstimatedPosition = hasEstimate;
            _right.Position = _rig.Slots.World(new Vector3(0.33f, -0.05f, 0.01f));
            _right.GripValue = 0f;
            Step();
            Assert.That(_rig.Gear.QuiverLocation, Is.EqualTo(GearLocation.Mounted));
            Assert.That(_rig.Gear.QuiverSlot, Is.EqualTo(BodySlots.Back));
        }

        [TestCase(0f, -0.2f, 0.03f)]
        [TestCase(0.20f, -0.69f, 0.13f)]
        [TestCase(0f, -0.69f, -0.05f)]
        public void FrontAndHipMidlineReleaseDropWithoutHighlight(float x, float y, float z)
        {
            _rig.GrabQuiverFromRack(HandSide.Right, ref _left, ref _right);
            _right.Position = _rig.Slots.World(new Vector3(x, y, z));
            Step();
            Assert.That(_rig.Gear.HighlightedSlot, Is.EqualTo(-1));
            _right.GripValue = 0f;
            Assert.That(Step().Events.HasDroppedQuiver, Is.True);
        }

        [Test]
        public void ShoulderHistoryCannotOverrideForwardEstimate()
        {
            _rig.GrabQuiverFromRack(HandSide.Right, ref _left, ref _right);
            _right.Position = _rig.Slots.World(new Vector3(0.25f, -0.04f, 0.02f));
            Step();
            _right.HasValidPosition = false;
            _right.HasEstimatedPosition = true;
            _right.Position = _rig.Slots.World(_rig.EquipmentProfile.Buckle);
            _right.GripValue = 0f;
            Assert.That(Step().Events.HasDroppedQuiver, Is.True);
        }

        [TestCase(GripMode.Hold)]
        [TestCase(GripMode.Toggle)]
        public void OccupiedExpandedHipRespectsGripMode(GripMode mode)
        {
            _rig.Session.SetHandGripMode(HandSide.Right, mode);
            _rig.GrabBowFromRack(HandSide.Left, ref _left, ref _right);
            _left.Position = _rig.Slots.Center(BodySlots.Left);
            _left.GripValue = 0f;
            Step();
            Assert.That(_rig.Gear.BowSlot, Is.EqualTo(BodySlots.Left));
            _left.Position = _rig.HeadCenter + Vector3.forward;
            _rig.GrabQuiverFromRack(HandSide.Right, ref _left, ref _right);
            _right.Position = _rig.Slots.Center(BodySlots.Left) + Vector3.up * 0.26f;
            if (mode == GripMode.Toggle) _right.GripValue = 0f;
            Step();
            Assert.That(_rig.Gear.IsHighlightedSlotOccupied, Is.True);
            _right.GripValue = mode == GripMode.Toggle ? 0.85f : 0f;
            var frame = Step();
            Assert.That(frame.Events.HasToggleOccupiedMountRejected, Is.EqualTo(mode == GripMode.Toggle));
            Assert.That(frame.Events.HasDroppedQuiver, Is.EqualTo(mode == GripMode.Hold));
            Assert.That(_rig.Gear.QuiverLocation, Is.EqualTo(mode == GripMode.Toggle ? GearLocation.Held : GearLocation.Ground));
        }
    }
}

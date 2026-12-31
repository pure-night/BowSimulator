using System.Collections;
using System.Collections.Generic;
using BowSimulator.Equipment;
using BowSimulator.Gear;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>R0-B6: 0.18초 동안 가져오는 도중에 놓거나 장애물이 끼어드는 경우입니다.</summary>
    public sealed class PickupReleaseTests : RangeSceneTest
    {
        private const int TravelFrames = 15;

        private Transform Place(PickupKind kind) =>
            kind == PickupKind.Arrow ? ArrowRoot(DropArrow(PickupTarget)) : DropGear(kind, PickupTarget);

        private void StartRemoteGrab(HandSide side)
        {
            Aim(side, false);
            var acquired = Aim(side, true);
            Assert.IsTrue(HasPulse(in acquired, side));
            var taken = Aim(side, true, 1f);
            Assert.IsTrue(IsRemoteGrab(in taken, side));
        }

        /// <summary>쥔 프레임을 포함해 heldFrames만큼 가져온 뒤 놓고, 놓기 직전 위치를 돌려줍니다.</summary>
        private Vector3 ReleaseOnTheWay(HandSide side, PickupKind kind, Transform item, int heldFrames)
        {
            StartRemoteGrab(side);
            for (int i = 1; i < heldFrames; i++) Aim(side, true, 1f);
            Vector3 before = item.position;
            Assert.Greater(Vector3.Distance(before, PickupOrigin), 0.05f, "아직 손에 닿기 전이어야 합니다.");
            var released = Aim(side, true);
            Assert.AreEqual(HandState.Empty, StateOf(in released, side));
            Assert.AreEqual(kind == PickupKind.Bow, released.Events.HasDroppedBow);
            Assert.AreEqual(kind == PickupKind.Quiver, released.Events.HasDroppedQuiver);
            return before;
        }

        [Test]
        public void GearReleasedOnTheWayStaysWhereItWas([Values(PickupKind.Bow, PickupKind.Quiver)] PickupKind kind,
            [Values] HandSide side, [Values(1, 6, 12)] int heldFrames)
        {
            Transform item = Place(kind);
            Vector3 before = ReleaseOnTheWay(side, kind, item, heldFrames);
            Assert.AreEqual(GearLocation.Ground, LocationOf(kind));
            Assert.Less(Vector3.Distance(item.position, before), 0.001f, "놓은 프레임에 손으로 옮겨지면 안 됩니다.");
            for (int i = 0; i < 20; i++) Aim(side, false);
            Assert.AreEqual(GearLocation.Ground, LocationOf(kind));
            Assert.Less(Vector3.Distance(item.position, before), 0.001f, "남은 이동이 이어지면 안 됩니다.");
        }

        [UnityTest]
        public IEnumerator GearReleasedOnTheWayFallsStraightDown(
            [Values(PickupKind.Bow, PickupKind.Quiver)] PickupKind kind)
        {
            Transform item = Place(kind);
            Vector3 before = ReleaseOnTheWay(HandSide.Right, kind, item, 6);
            for (int i = 0; i < 10; i++)
            {
                yield return new WaitForFixedUpdate();
                Aim(HandSide.Right, false);
            }
            Vector3 moved = item.position - before;
            Assert.Less(moved.y, -0.05f, "물리로 떨어져야 합니다.");
            Assert.Less(new Vector2(moved.x, moved.z).magnitude, 0.02f, "손 쪽으로 옮겨지면 안 됩니다.");
        }

        [Test]
        public void ArrowReleasedOnTheWayDropsAtThePalm([Values] HandSide side, [Values(1, 6, 12)] int heldFrames)
        {
            Transform arrow = Place(PickupKind.Arrow);
            int before = Game.Arrows.ActiveArrowCount;
            StartRemoteGrab(side);
            for (int i = 1; i < heldFrames; i++) Aim(side, true, 1f);
            Assert.Greater(Vector3.Distance(arrow.position, PickupOrigin), 0.05f);
            var released = Aim(side, true);
            Assert.IsTrue(released.Events.HasDroppedArrow);
            Assert.AreEqual(0, Game.Arrows.GetHeldArrowId(side));
            Assert.Less(Vector3.Distance(arrow.position, PickupOrigin), 0.001f, "승인된 현행 동작: 손 위치에서 떨어집니다.");
            Assert.AreEqual(before, Game.Arrows.ActiveArrowCount);
        }

        [Test]
        public void ArrowReleasedOnTheWayIntoTheQuiverIsReturned()
        {
            // 화살통만 오른쪽 허리에 찬다.
            Vector3 socket = Range.Rack.QuiverSocket.position;
            for (int i = 0; i < 20; i++) Step(IdlePalm, socket, 0f, 0f);
            Assert.AreEqual(HandState.HoldingQuiver, Step(IdlePalm, socket, 0f, 1f).RightHand.State);
            Vector3 hip = Game.Slots.Center(BodySlots.Right);
            for (int i = 0; i < 10; i++) Step(IdlePalm, hip, 0f, 1f);
            for (int i = 0; i < 12; i++) Step(IdlePalm, hip, 0f, 0f);
            Assert.AreEqual(GearLocation.Mounted, Game.Gear.QuiverLocation);

            Vector3 start = hip + Vector3.right * 0.6f;
            int id = Game.Arrows.SpawnDroppedArrowForTest(start + new Vector3(1.5f, 0f, -0.45f), Quaternion.identity);
            int before = Game.Arrows.ActiveArrowCount;
            var hand = HandPlan.At(start, Vector3.right);
            StepSide(HandSide.Right, hand);
            hand.IsTriggerHeld = true;
            Assert.IsTrue(StepSide(HandSide.Right, hand).Events.HasRightTargetPulse);
            hand.Grip = 1f;
            Assert.IsTrue(StepSide(HandSide.Right, hand).Events.IsRightRemoteGrab);
            hand.Position = hip;
            for (int i = 0; i < 3; i++) StepSide(HandSide.Right, hand);
            Assert.AreEqual(id, Game.Arrows.GetHeldArrowId(HandSide.Right));
            hand.Grip = 0f;
            var stored = StepSide(HandSide.Right, hand);
            Assert.IsTrue(stored.Events.HasStoredArrowInQuiver);
            Assert.IsFalse(stored.Events.HasDroppedArrow);
            Assert.AreEqual(0, Game.Arrows.GetHeldArrowId(HandSide.Right));
            Assert.AreEqual(before - 1, Game.Arrows.ActiveArrowCount);
        }

        /// <summary>
        /// 상세 명세 L202와 겹치는 미결 항목이라 통과 여부를 판정하지 않고 측정값만 남깁니다.
        /// </summary>
        [Test]
        public void ObserveAnObstacleThatAppearsOnTheWay([Values] PickupKind kind)
        {
            Transform item = Place(kind);
            StartRemoteGrab(HandSide.Right);
            var wall = AddWall(PickupOrigin + Vector3.forward, new Vector3(1.5f, 2f, 0.2f)).GetComponent<Collider>();
            var path = new List<string>();
            int insideFrames = 0;
            HandState state = default;
            for (int i = 0; i < TravelFrames; i++)
            {
                state = Aim(HandSide.Right, true, 1f).RightHand.State;
                if (wall.bounds.Contains(item.position)) insideFrames++;
                path.Add(item.position.z.ToString("F3"));
            }
            bool hasPassed = item.position.z < wall.bounds.min.z;
            TestContext.WriteLine($"관찰 {kind}: 벽 z={wall.bounds.min.z:F2}~{wall.bounds.max.z:F2}, 벽을 지나 손까지 옴={hasPassed}, " +
                $"벽 안 프레임={insideFrames}, 손 상태={state}, 손까지 {Vector3.Distance(item.position, PickupOrigin):F4}m, z 경로={string.Join(" ", path)}");
            Assert.AreEqual(TravelFrames, path.Count);
        }
    }
}

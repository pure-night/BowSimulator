using BowSimulator.Equipment;
using BowSimulator.Gear;
using BowSimulator.RangeArt;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>R0-B6과 K2: 두 손이 같은 물건을 같은 프레임에 쥘 때의 우선순위입니다.</summary>
    public sealed class TwoHandPickupTests : RangeSceneTest
    {
        private const float TieMillimetres = 1f;
        private int _arrowId;

        private static float NearDistance(PickupKind kind) => kind switch
        {
            PickupKind.Arrow => 0.05f,
            PickupKind.Bow => 0.09f,
            _ => QuiverVisual.DiameterMeters * 0.5f + 0.04f
        };

        private void Place(PickupKind kind)
        {
            if (kind == PickupKind.Arrow) _arrowId = DropArrow(PickupTarget);
            else DropGear(kind, PickupTarget);
        }

        /// <summary>누워 있는 화살은 두 손을 벌리고, 활과 화살통은 같은 중심을 향하게 둡니다.</summary>
        private static HandPlan Reach(PickupKind kind, HandSide side, float distance, bool isTriggerHeld)
        {
            float spread = kind != PickupKind.Arrow ? 0f : side == HandSide.Left ? -0.2f : 0.2f;
            Vector3 position = PickupTarget + Vector3.right * spread - Vector3.forward * distance;
            return HandPlan.At(position, Vector3.forward, 0f, isTriggerHeld);
        }

        private WeaponFrameOutput Grip(HandPlan left, HandPlan right)
        {
            Step(IdlePalm, PickupOrigin, 0f, 0f);
            Step(left, right);
            left.Grip = right.Grip = 1f;
            return Step(left, right);
        }

        private void AssertHolds(HandSide side, PickupKind kind, in WeaponFrameOutput frame)
        {
            switch (kind)
            {
                case PickupKind.Arrow:
                    Assert.AreEqual(HandState.HoldingArrow, StateOf(in frame, side));
                    Assert.AreEqual(_arrowId, Game.Arrows.GetHeldArrowId(side));
                    break;
                case PickupKind.Bow:
                    Assert.AreEqual(HandState.HoldingBow, StateOf(in frame, side));
                    Assert.AreEqual(GearLocation.Held, Game.Gear.BowLocation);
                    Assert.AreEqual(side, Game.Gear.BowHeldHand);
                    break;
                default:
                    Assert.AreEqual(HandState.HoldingQuiver, StateOf(in frame, side));
                    Assert.AreEqual(GearLocation.Held, Game.Gear.QuiverLocation);
                    Assert.AreEqual(side, Game.Gear.QuiverHeldHand);
                    break;
            }
        }

        private void AssertLoserNeedsAFreshPress(HandSide winner, HandPlan winnerPlan, in WeaponFrameOutput contest)
        {
            HandSide loser = Opposite(winner);
            Assert.AreEqual(HandState.WaitingForNewPress, StateOf(in contest, loser));
            Assert.AreEqual(0, Game.Arrows.GetHeldArrowId(loser));

            // 진 손을 새 화살 위로 옮겨 계속 쥐고 있어도 집지 않는다.
            Vector3 aside = PickupOrigin + Vector3.right * (loser == HandSide.Left ? -0.8f : 0.8f);
            int other = DropArrow(aside + Vector3.forward * 0.03f);
            winnerPlan.Grip = 1f;
            var loserPlan = HandPlan.At(aside, Vector3.forward, 1f, true);
            for (int i = 0; i < 6; i++) StepPair(winner, winnerPlan, loserPlan);
            Assert.AreEqual(0, Game.Arrows.GetHeldArrowId(loser), "누른 채로는 다시 집을 수 없어야 합니다.");

            loserPlan.Grip = 0f;
            StepPair(winner, winnerPlan, loserPlan);
            loserPlan.Grip = 1f;
            var retry = StepPair(winner, winnerPlan, loserPlan);
            Assert.AreEqual(HandState.HoldingArrow, StateOf(in retry, loser));
            Assert.AreEqual(other, Game.Arrows.GetHeldArrowId(loser));
        }

        private WeaponFrameOutput StepPair(HandSide firstSide, HandPlan first, HandPlan second) =>
            firstSide == HandSide.Left ? Step(first, second) : Step(second, first);

        [Test]
        public void SameReachGoesToTheCloserHandAndATieGoesRight([Values] PickupKind kind, [Values] bool isRemote,
            [Values(-5f, -1.1f, -0.9f, 0f, 0.9f, 1.1f, 5f)] float leftLeadMillimetres)
        {
            Place(kind);
            float distance = isRemote ? PickupDistance : NearDistance(kind);
            var left = Reach(kind, HandSide.Left, distance - leftLeadMillimetres * 0.001f, isRemote);
            var right = Reach(kind, HandSide.Right, distance, isRemote);
            HandSide winner = leftLeadMillimetres > TieMillimetres ? HandSide.Left : HandSide.Right;

            var contest = Grip(left, right);

            Assert.AreEqual(isRemote && winner == HandSide.Left, contest.Events.IsLeftRemoteGrab);
            Assert.AreEqual(isRemote && winner == HandSide.Right, contest.Events.IsRightRemoteGrab);
            AssertHolds(winner, kind, in contest);
            AssertLoserNeedsAFreshPress(winner, winner == HandSide.Left ? left : right, in contest);
        }

        [Test]
        public void NearHandBeatsARemoteHand([Values] PickupKind kind, [Values] HandSide nearSide)
        {
            Place(kind);
            var near = Reach(kind, nearSide, NearDistance(kind), false);
            var remote = Reach(kind, Opposite(nearSide), PickupDistance, true);

            var contest = nearSide == HandSide.Left ? Grip(near, remote) : Grip(remote, near);

            Assert.IsFalse(contest.Events.IsLeftRemoteGrab);
            Assert.IsFalse(contest.Events.IsRightRemoteGrab);
            AssertHolds(nearSide, kind, in contest);
            AssertLoserNeedsAFreshPress(nearSide, near, in contest);
        }

        [Test]
        public void NearBowGripBeatsARemoteHandThatIsCloserToTheLimb([Values] HandSide nearSide)
        {
            const float nearDistance = 0.11f;
            Transform bow = DropGear(PickupKind.Bow, PickupTarget);
            Vector3 limb = bow.TransformPoint(LongbowShape.GetBracedPoint(LongbowShape.LimbLength * 0.6f));
            HandSide remoteSide = Opposite(nearSide);
            var near = HandPlan.At(PickupTarget - Vector3.forward * nearDistance, Vector3.forward);
            var remote = HandPlan.At(limb - Vector3.forward * 0.05f, Vector3.forward, 0f, true);

            Step(IdlePalm, PickupOrigin, 0f, 0f);
            StepPair(nearSide, near, remote);
            Assert.IsTrue(PickupRing(remoteSide).enabled);
            var ray = PickupRay(remoteSide);
            Assert.Less(Vector3.Distance(ray.GetPosition(0), ray.GetPosition(1)), nearDistance,
                "원거리 손이 더 가까운 상황이어야 합니다.");
            near.Grip = remote.Grip = 1f;
            var contest = StepPair(nearSide, near, remote);

            Assert.IsFalse(IsRemoteGrab(in contest, remoteSide));
            AssertHolds(nearSide, PickupKind.Bow, in contest);
            AssertLoserNeedsAFreshPress(nearSide, near, in contest);
        }
    }
}

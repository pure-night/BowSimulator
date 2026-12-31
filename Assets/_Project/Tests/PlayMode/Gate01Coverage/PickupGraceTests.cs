using System;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>R0-B6: 트리거를 뗀 뒤 0.5초 유예가 03 문서 3.4절의 제한마다 바로 취소됩니다.</summary>
    public sealed class PickupGraceTests : RangeSceneTest
    {
        // 추적이 끊긴 손이 0.1초 확인을 마칠 만큼 길고 유예 0.5초보다 짧다.
        private const int RecoveryFrames = 14;
        private const int LongestInterruptionFrames = 4;

        private int StartGrace(HandSide side)
        {
            int id = DropArrow(PickupTarget);
            Aim(side, false);
            var acquired = Aim(side, true);
            Assert.IsTrue(HasPulse(in acquired, side));
            Aim(side, false);
            Assert.IsTrue(PickupRing(side).enabled, "유예 중에는 대상이 남아 있어야 합니다.");
            return id;
        }

        private WeaponFrameOutput StepBoth(HandSide side, Func<HandPlan, HandPlan> changeActive = null,
            Func<HandPlan, HandPlan> changeOther = null, Func<HandPlan, HandPlan> changeLeft = null,
            Func<HandPlan, HandPlan> changeRight = null, bool canPlay = true)
        {
            var active = HandPlan.At(PickupOrigin, Vector3.forward);
            var other = HandPlan.At(IdlePalm, Vector3.forward);
            if (changeActive != null) active = changeActive(active);
            if (changeOther != null) other = changeOther(other);
            var left = side == HandSide.Left ? active : other;
            var right = side == HandSide.Left ? other : active;
            if (changeLeft != null) left = changeLeft(left);
            if (changeRight != null) right = changeRight(right);
            return Step(left, right, canPlay);
        }

        private static HandPlan PressMenu(HandPlan hand)
        {
            hand.IsMenuHeld = true;
            return hand;
        }

        private void Interrupt(HandSide side, PickupInterruption interruption)
        {
            switch (interruption)
            {
                case PickupInterruption.Disconnected:
                    StepBoth(side, changeActive: hand => { hand.IsDisconnected = true; return hand; });
                    break;
                case PickupInterruption.PositionLost:
                    StepBoth(side, changeActive: hand => { hand.IsPositionLost = true; return hand; });
                    break;
                case PickupInterruption.RotationLost:
                    StepBoth(side, changeActive: hand => { hand.IsRotationLost = true; return hand; });
                    break;
                case PickupInterruption.ButtonLost:
                    StepBoth(side, changeActive: hand => { hand.IsButtonLost = true; return hand; });
                    break;
                case PickupInterruption.MenuOpened:
                    StepBoth(side, changeLeft: PressMenu);
                    Assert.IsTrue(Game.IsSettingsOpen);
                    StepBoth(side);
                    StepBoth(side, changeLeft: PressMenu);
                    Assert.IsFalse(Game.IsSettingsOpen);
                    break;
                case PickupInterruption.HeadsetBlocked:
                    StepBoth(side, canPlay: false);
                    break;
                case PickupInterruption.AppPaused:
                    Game.SendMessage("OnApplicationPause", true);
                    Game.SendMessage("OnApplicationPause", false);
                    break;
                case PickupInterruption.OtherHandLost:
                    var locked = StepBoth(side, changeOther: hand => { hand.IsDisconnected = true; return hand; });
                    Assert.IsTrue(locked.Events.ShouldPauseLocomotion);
                    break;
                case PickupInterruption.TeleportAimed:
                    StepBoth(side, changeRight: hand => { hand.Stick = Vector2.up; return hand; });
                    Assert.IsTrue(Travel.HasArc);
                    StepBoth(side, changeRight: hand => { hand.Stick = Vector2.up; hand.IsStickHeld = true; return hand; });
                    Assert.IsFalse(Travel.HasArc);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(interruption));
            }
        }

        private void AssertFreshAimWorks(HandSide side, int id)
        {
            Aim(side, false);
            var acquired = Aim(side, true);
            Assert.IsTrue(HasPulse(in acquired, side));
            var taken = Aim(side, true, 1f);
            Assert.IsTrue(IsRemoteGrab(in taken, side));
            Assert.AreEqual(id, Game.Arrows.GetHeldArrowId(side));
        }

        [Test]
        public void GraceSurvivesTheSameDelayWithoutInterruption([Values] HandSide side)
        {
            int id = StartGrace(side);
            for (int i = 0; i < RecoveryFrames + LongestInterruptionFrames; i++) Aim(side, false);
            var taken = Aim(side, false, 1f);
            Assert.IsTrue(IsRemoteGrab(in taken, side));
            Assert.AreEqual(id, Game.Arrows.GetHeldArrowId(side));
        }

        [Test]
        public void InterruptionForgetsTheTarget([Values] HandSide side, [Values] PickupInterruption interruption)
        {
            int id = StartGrace(side);
            Interrupt(side, interruption);
            Assert.IsFalse(PickupRing(side).enabled);
            for (int i = 0; i < RecoveryFrames; i++)
            {
                Aim(side, false);
                Assert.IsFalse(PickupRing(side).enabled, $"조건이 풀린 뒤 {i}프레임");
            }
            var blocked = Aim(side, false, 1f);
            Assert.IsFalse(IsRemoteGrab(in blocked, side));
            Assert.AreEqual(0, Game.Arrows.GetHeldArrowId(side));
            AssertFreshAimWorks(side, id);
        }

        [Test]
        public void HoldingSomethingElseForgetsTheTarget([Values] HandSide side)
        {
            StartGrace(side);
            int near = DropArrow(PickupOrigin + Vector3.forward * 0.03f);
            var taken = Aim(side, false, 1f);
            Assert.IsFalse(IsRemoteGrab(in taken, side));
            Assert.AreEqual(near, Game.Arrows.GetHeldArrowId(side));
            Assert.IsFalse(PickupRing(side).enabled);
            Aim(side, false);
            Assert.AreEqual(0, Game.Arrows.GetHeldArrowId(side));

            // 내려놓은 화살에서 떨어진 곳으로 옮겨 그립만 누른다.
            var hand = HandPlan.At(PickupOrigin + Vector3.right * 0.3f, Vector3.forward);
            StepSide(side, hand);
            hand.Grip = 1f;
            var blocked = StepSide(side, hand);
            Assert.IsFalse(IsRemoteGrab(in blocked, side));
            Assert.AreEqual(0, Game.Arrows.GetHeldArrowId(side));
        }

        [Test]
        public void PullingTheStringForgetsTheTarget([Values] bool hasPulledString)
        {
            // 화살통 없이 활만 왼손에 든다. 오른손은 시위 옆에서 오른쪽의 화살을 가리킨다.
            Vector3 bow = Range.Rack.BowSocket.position;
            Step(bow, IdlePalm, 0f, 0f);
            Assert.AreEqual(HandState.HoldingBow, Step(bow, IdlePalm, 1f, 0f).LeftHand.State);
            bow = new Vector3(-4f, 1.3f, 0.2f);
            Vector3 nock = bow + Session.Profile.GetLocalRestingNockPosition();
            for (int i = 0; i < 12; i++) Step(bow, nock + Vector3.right * 0.3f, 1f, 0f);
            Vector3 center = nock + Vector3.right * 1.5f;
            int id = Game.Arrows.SpawnDroppedArrowForTest(center - Vector3.forward * 0.45f, Quaternion.identity);

            var left = HandPlan.At(bow, Vector3.forward, 1f);
            var right = HandPlan.At(nock, Vector3.right);
            Step(left, right);
            right.IsTriggerHeld = true;
            Assert.IsTrue(Step(left, right).Events.HasRightTargetPulse);
            right.IsTriggerHeld = false;
            Step(left, right);
            if (hasPulledString)
            {
                right.Grip = 1f;
                var held = Step(left, right).RightHand.State;
                Assert.That(held, Is.EqualTo(HandState.HoldingString).Or.EqualTo(HandState.Drawing));
                Assert.IsFalse(PickupRing(HandSide.Right).enabled);
                right.Grip = 0f;
            }
            Step(left, right);
            right.Position = nock + Vector3.right * 0.5f;
            Step(left, right);
            right.Grip = 1f;
            var result = Step(left, right);
            Assert.AreEqual(!hasPulledString, result.Events.IsRightRemoteGrab);
            Assert.AreEqual(hasPulledString ? 0 : id, Game.Arrows.GetHeldArrowId(HandSide.Right));
        }
    }
}

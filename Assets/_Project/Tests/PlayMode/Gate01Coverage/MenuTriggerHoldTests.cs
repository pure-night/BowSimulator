using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>R0-B6: 메뉴에서 누른 트리거는 닫힌 뒤 떼었다 다시 눌러야 원거리 회수에 쓰입니다.</summary>
    public sealed class MenuTriggerHoldTests : RangeSceneTest
    {
        private static readonly Vector2 CloseButton = new Vector2(352f, 296f);

        private void StepMenu(bool isMenuHeld, HandPlan right)
        {
            var left = HandPlan.At(IdlePalm, Vector3.forward);
            left.IsMenuHeld = isMenuHeld;
            Step(left, right);
        }

        private static HandPlan Pointing(Vector3 direction, bool isTriggerHeld) =>
            HandPlan.At(PickupOrigin, direction, 0f, isTriggerHeld);

        private void AssertTriggerIsBlockedUntilPressedAgain(int id)
        {
            for (int i = 0; i < 10; i++)
            {
                var held = Aim(HandSide.Right, true);
                Assert.IsFalse(held.Events.HasRightTargetPulse, $"닫은 뒤 {i}프레임");
                Assert.IsFalse(PickupRay(HandSide.Right).enabled, $"닫은 뒤 {i}프레임");
                Assert.IsFalse(PickupRing(HandSide.Right).enabled, $"닫은 뒤 {i}프레임");
            }
            var blocked = Aim(HandSide.Right, true, 1f);
            Assert.IsFalse(blocked.Events.IsRightRemoteGrab);
            Assert.AreEqual(0, Game.Arrows.GetHeldArrowId(HandSide.Right));

            Aim(HandSide.Right, false);
            Assert.IsTrue(Aim(HandSide.Right, true).Events.HasRightTargetPulse);
            Assert.IsTrue(PickupRing(HandSide.Right).enabled);
            Assert.IsTrue(Aim(HandSide.Right, true, 1f).Events.IsRightRemoteGrab);
            Assert.AreEqual(id, Game.Arrows.GetHeldArrowId(HandSide.Right));
        }

        [Test]
        public void TriggerHeldWhileTheMenuButtonClosesIsBlocked([Values] bool isPressedBeforeOpening)
        {
            int id = DropArrow(PickupTarget);
            Aim(HandSide.Right, false);
            if (isPressedBeforeOpening) Assert.IsTrue(Aim(HandSide.Right, true).Events.HasRightTargetPulse);
            StepMenu(true, Pointing(Vector3.forward, isPressedBeforeOpening));
            Assert.IsTrue(Game.IsSettingsOpen);
            for (int i = 0; i < 3; i++) StepMenu(false, Pointing(Vector3.forward, true));
            Assert.IsTrue(Game.IsSettingsOpen);
            StepMenu(true, Pointing(Vector3.forward, true));
            Assert.IsFalse(Game.IsSettingsOpen);
            AssertTriggerIsBlockedUntilPressedAgain(id);
        }

        [Test]
        public void TriggerThatPressedTheCloseButtonIsBlocked()
        {
            int id = DropArrow(PickupTarget);
            Aim(HandSide.Right, false);
            StepMenu(true, Pointing(Vector3.forward, false));
            Vector3 towardClose = Game.MenuAnchor.TransformPoint(CloseButton) - PickupOrigin;
            StepMenu(false, Pointing(towardClose, false));
            Assert.IsTrue(Game.IsSettingsOpen);
            StepMenu(false, Pointing(towardClose, true));
            Assert.IsFalse(Game.IsSettingsOpen);
            AssertTriggerIsBlockedUntilPressedAgain(id);
        }
    }
}

using System.Collections;
using BowSimulator.Equipment;
using BowSimulator.Gear;
using BowSimulator.RangeArt;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Gear
{
    /// <summary>
    /// A7(구역 밖 장비 3초 이내 자동 복귀, 구역 안 바닥 유지, 복귀 타이머 리셋, 보유·장착 중 미계산)과
    /// A8(메뉴 직접 부르기 2개 및 거치대 물리 버튼 2개, 중복/보유/거치대 거부 안내 및 1초 표시)을 검증합니다.
    /// </summary>
    [TestFixture]
    public sealed class RangeGearRecallAndBoundsPlayModeTests
    {
        [UnityTest]
        public IEnumerator A7_OutOfBoundsAutoRecallsWithin3Seconds_AndInBoundsGroundGearStaysPut()
        {
            RangeGearTestRig rig = new RangeGearTestRig();
            try
            {
                yield return null;

                HandFrameInput left = HandFrameInput.CreateConnected(rig.HeadCenter + new Vector3(-0.3f, -0.3f, 0.3f), Quaternion.identity, 0f);
                HandFrameInput right = HandFrameInput.CreateConnected(rig.HeadCenter + new Vector3(0.3f, -0.3f, 0.3f), Quaternion.identity, 0f);

                // 1) 구역 안 사선 바닥에 활·화살통을 내려놓고 플레이어가 50m까지 다녀와도 그대로 유지
                rig.GrabBowFromRack(HandSide.Left, ref left, ref right);
                rig.GrabQuiverFromRack(HandSide.Right, ref left, ref right);

                left.Position = new Vector3(0f, 0.5f, 0f);
                right.Position = new Vector3(0.5f, 0.5f, 0f);
                left.GripValue = 0f;
                right.GripValue = 0f;
                rig.Step(ref left, ref right);

                Assert.AreEqual(GearLocation.Ground, rig.Gear.BowLocation);
                Assert.AreEqual(GearLocation.Ground, rig.Gear.QuiverLocation);

                rig.HeadCenter = new Vector3(8f, 1.65f, 48f);
                left.Position = rig.HeadCenter + new Vector3(-0.3f, -0.3f, 0.3f);
                right.Position = rig.HeadCenter + new Vector3(0.3f, -0.3f, 0.3f);

                for (int f = 0; f < 400; f++) // 5초 경과 (dt = 0.0125)
                {
                    rig.Step(ref left, ref right);
                }

                Assert.AreEqual(GearLocation.Ground, rig.Gear.BowLocation, "구역 안 바닥의 활은 자동 복귀하면 안 됩니다.");
                Assert.AreEqual(GearLocation.Ground, rig.Gear.QuiverLocation, "구역 안 바닥의 화살통은 자동 복귀하면 안 됩니다.");
                Assert.AreEqual(0f, rig.Gear.BowOutOfBoundsSeconds, 1e-5f);
                Assert.AreEqual(0f, rig.Gear.QuiverOutOfBoundsSeconds, 1e-5f);

                // 2) 구역 밖 이탈 후 도중에 구역 안으로 돌아오면 타이머가 0부터 다시 셈
                rig.Bow.transform.position = new Vector3(20f, 2f, 0f); // RangeMax.x = 16 초과
                for (int f = 0; f < 160; f++) // 2.0초 (2.5초 미만)
                {
                    rig.Step(ref left, ref right);
                }

                Assert.AreEqual(GearLocation.Ground, rig.Gear.BowLocation);
                Assert.Greater(rig.Gear.BowOutOfBoundsSeconds, 1.8f);

                rig.Bow.transform.position = new Vector3(0f, 1f, 0f); // 구역 안 복귀
                rig.Step(ref left, ref right);
                Assert.AreEqual(0f, rig.Gear.BowOutOfBoundsSeconds, 1e-5f);

                // 3) 활과 화살통을 구역 밖에 연속 배치 -> 2.5초 + 0.3초 = 2.8초(3초 이내) 거치대 복귀 완료
                rig.Bow.transform.position = new Vector3(22f, 2f, 0f);
                rig.Quiver.transform.position = new Vector3(-22f, 2f, 0f);

                float elapsed = 0f;
                const float dt = 0.02f;
                while ((rig.Gear.BowLocation != GearLocation.OnRack || rig.Gear.QuiverLocation != GearLocation.OnRack)
                    && elapsed < 3.5f)
                {
                    rig.Step(ref left, ref right, dt: dt);
                    elapsed += dt;
                }

                Assert.AreEqual(GearLocation.OnRack, rig.Gear.BowLocation);
                Assert.AreEqual(GearLocation.OnRack, rig.Gear.QuiverLocation);
                Assert.LessOrEqual(elapsed, 3.0f, $"구역 이탈 복귀 시간이 3초를 초과했습니다: {elapsed:F2}s");
                Assert.That(Vector3.Distance(rig.Bow.transform.position, rig.Rack.BowSocket.position), Is.LessThanOrEqualTo(0.001f));
                Assert.That(Vector3.Distance(rig.Quiver.transform.position, rig.Rack.QuiverSocket.position), Is.LessThanOrEqualTo(0.001f));

                // 4) 손에 쥐고 구역 밖에 있어도 시간을 세지 않음 (§2.7)
                rig.HeadCenter = RangeLayout.StartPosition + Vector3.up * 1.65f;
                rig.GrabBowFromRack(HandSide.Left, ref left, ref right);
                left.Position = new Vector3(25f, 1.5f, 0f);
                for (int f = 0; f < 160; f++) // 3.2초 (dt=0.02)
                {
                    rig.Step(ref left, ref right, dt: 0.02f);
                }

                Assert.AreEqual(GearLocation.Held, rig.Gear.BowLocation);
                Assert.AreEqual(0f, rig.Gear.BowOutOfBoundsSeconds, 1e-5f);
            }
            finally
            {
                rig.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator A8_MenuRecallAndRackPhysicalButtons_RecallGroundOnlyAndRejectHeldMountedOrOnRack()
        {
            RangeGearTestRig rig = new RangeGearTestRig();
            try
            {
                yield return null;

                HandFrameInput left = HandFrameInput.CreateConnected(rig.HeadCenter + new Vector3(-0.3f, -0.3f, 0.3f), Quaternion.identity, 0f);
                HandFrameInput right = HandFrameInput.CreateConnected(rig.HeadCenter + new Vector3(0.3f, -0.3f, 0.3f), Quaternion.identity, 0f);

                // 1) 이미 거치대에 있을 때 메뉴 버튼 -> "거치대에 있음", 변화 없음
                Assert.AreEqual(RangeGear.AlreadyOnRackNotice, rig.Gear.Recall(isBow: true));
                Assert.AreEqual(RangeGear.AlreadyOnRackNotice, rig.Gear.Recall(isBow: false));

                // 2) 거치대 물리 버튼으로 이미 거치대에 있는 활 부르기 -> 1초 안내 후 자동 만료
                Transform bowBtn = rig.Rack.GetButtonPressPoint(RecallButton.Bow);
                RecallButton? lastTriggeredButton = null;
                string lastTriggeredNotice = null;
                rig.Gear.OnRackRecallTriggered += (btn, notice) =>
                {
                    lastTriggeredButton = btn;
                    lastTriggeredNotice = notice;
                };

                right.Position = bowBtn.TransformPoint(new Vector3(0f, 0f, -0.025f)); // 손 반지름 4cm가 버튼 1.2cm 끝까지 누름
                rig.Step(ref left, ref right, dt: 0.02f);
                Assert.AreEqual(RecallButton.Bow, lastTriggeredButton);
                Assert.AreEqual(RangeGear.AlreadyOnRackNotice, lastTriggeredNotice);
                Assert.AreEqual(RangeGear.AlreadyOnRackNotice, rig.Gear.RackNoticeText);
                Assert.Greater(rig.Gear.RackNoticeRemainingSeconds, 0.9f);
                Assert.Greater(rig.Gear.RackNoticeAnchorPosition.y, bowBtn.position.y);

                // 손을 떼고 1.05초 경과 -> 안내 문구 자동 소멸
                right.Position = rig.HeadCenter + new Vector3(0.3f, -0.3f, 0.3f);
                for (int f = 0; f < 55; f++)
                {
                    rig.Step(ref left, ref right, dt: 0.02f);
                }

                Assert.AreEqual(string.Empty, rig.Gear.RackNoticeText);
                Assert.AreEqual(0f, rig.Gear.RackNoticeRemainingSeconds, 1e-5f);

                // 3) 활을 쥐고, 화살통을 등에 건 상태 -> 메뉴·거치대 모두 "이미 가지고 있음" 거부
                rig.GrabQuiverFromRack(HandSide.Right, ref left, ref right);
                right.Position = rig.Slots.Center(BodySlots.Back);
                right.GripValue = 0f;
                rig.Step(ref left, ref right);
                Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation);

                rig.GrabBowFromRack(HandSide.Left, ref left, ref right);
                Assert.AreEqual(GearLocation.Held, rig.Gear.BowLocation);

                Assert.AreEqual(RangeGear.AlreadyHaveNotice, rig.Gear.Recall(isBow: true));
                Assert.AreEqual(RangeGear.AlreadyHaveNotice, rig.Gear.Recall(isBow: false));

                // 거치대 물리 버튼으로 화살통 부르기 -> "이미 가지고 있음", 장착 유지
                Transform quiverBtn = rig.Rack.GetButtonPressPoint(RecallButton.Quiver);
                right.Position = quiverBtn.TransformPoint(new Vector3(0f, 0f, -0.025f));
                rig.Step(ref left, ref right, dt: 0.02f);
                Assert.AreEqual(RecallButton.Quiver, lastTriggeredButton);
                Assert.AreEqual(RangeGear.AlreadyHaveNotice, rig.Gear.RackNoticeText);
                Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation);

                // 4) 활은 바닥에 떨어뜨리고 메뉴 버튼으로 0.3초 복귀 + 진행 중 중복 호출 거부
                right.Position = rig.HeadCenter + new Vector3(0.3f, -0.3f, 0.3f);
                left.Position = new Vector3(-1f, 0.8f, -2f);
                left.GripValue = 0f;
                rig.Step(ref left, ref right, dt: 0.02f);
                Assert.AreEqual(GearLocation.Ground, rig.Gear.BowLocation);

                Assert.AreEqual(string.Empty, rig.Gear.Recall(isBow: true));
                Assert.AreEqual(GearLocation.Recalling, rig.Gear.BowLocation);

                // 진행 중 중복 호출은 타이머 초기화 없이 빈 문자열 반환
                rig.Step(ref left, ref right, dt: 0.10f);
                Assert.AreEqual(string.Empty, rig.Gear.Recall(isBow: true));
                Assert.AreEqual(GearLocation.Recalling, rig.Gear.BowLocation);

                for (int f = 0; f < 12; f++) // 총 0.34초 > 0.30초
                {
                    rig.Step(ref left, ref right, dt: 0.02f);
                }

                Assert.AreEqual(GearLocation.OnRack, rig.Gear.BowLocation);
                Assert.That(Vector3.Distance(rig.Bow.transform.position, rig.Rack.BowSocket.position), Is.LessThanOrEqualTo(0.001f));

                // 5) 화살통을 벗어 바닥에 놓고 거치대 물리 버튼으로 0.3초 복귀
                right.Position = rig.Slots.World(rig.EquipmentProfile.Handle);
                right.GripValue = 0.85f;
                rig.Step(ref left, ref right, dt: 0.02f);
                Assert.AreEqual(GearLocation.Held, rig.Gear.QuiverLocation);

                right.Position = new Vector3(0.5f, 0.8f, -2f);
                right.GripValue = 0f;
                rig.Step(ref left, ref right, dt: 0.02f);
                Assert.AreEqual(GearLocation.Ground, rig.Gear.QuiverLocation);

                // 메뉴가 열려 잠금 상태면 거치대 물리 버튼은 무시됨
                right.Position = quiverBtn.TransformPoint(new Vector3(0f, 0f, -0.025f));
                rig.Step(ref left, ref right, dt: 0.02f, isMenuOpen: true);
                Assert.AreEqual(GearLocation.Ground, rig.Gear.QuiverLocation, "안전 잠금/메뉴 중에는 거치대 물리 버튼이 동작하면 안 됩니다.");

                // 메뉴 닫고 물리 버튼 누름 -> 복귀 시작 -> 0.3초 완료
                rig.Step(ref left, ref right, dt: 0.02f, isMenuOpen: false);
                Assert.AreEqual(GearLocation.Recalling, rig.Gear.QuiverLocation);
                Assert.AreEqual(string.Empty, lastTriggeredNotice);

                right.Position = rig.HeadCenter + new Vector3(0.3f, -0.3f, 0.3f);
                for (int f = 0; f < 16; f++)
                {
                    rig.Step(ref left, ref right, dt: 0.02f);
                }

                Assert.AreEqual(GearLocation.OnRack, rig.Gear.QuiverLocation);
                Assert.That(Vector3.Distance(rig.Quiver.transform.position, rig.Rack.QuiverSocket.position), Is.LessThanOrEqualTo(0.001f));
            }
            finally
            {
                rig.Dispose();
            }
        }
    }
}

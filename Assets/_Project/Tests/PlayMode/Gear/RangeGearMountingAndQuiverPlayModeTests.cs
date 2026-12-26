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
    /// A6(6조합 장착·해제, 찬 자리 홀딩 낙하/토글 유지 N2, 등 화살통 버클·몸체 좌우 각 5회 벗기,
    /// 걸림·당김·시위 중 벗기/장착 0회), A3(활 넘기기·시위 후보·장궁 시각 효과), S10(가려진 손 6.4 5줄 규칙)을 검증합니다.
    /// </summary>
    [TestFixture]
    public sealed class RangeGearMountingAndQuiverPlayModeTests
    {
        [UnityTest]
        public IEnumerator A6_AllSixMountCombinations_MountBlendPoseAndDetachCorrectly()
        {
            RangeGearTestRig rig = new RangeGearTestRig();
            try
            {
                yield return null;

                int[] allSlots = { BodySlots.Back, BodySlots.Left, BodySlots.Right };
                HandFrameInput left = HandFrameInput.CreateConnected(rig.HeadCenter + new Vector3(-0.3f, -0.3f, 0.3f), Quaternion.identity, 0f);
                HandFrameInput right = HandFrameInput.CreateConnected(rig.HeadCenter + new Vector3(0.3f, -0.3f, 0.3f), Quaternion.identity, 0f);

                // 1) 장궁 × 3자리 장착 및 해제
                for (int i = 0; i < allSlots.Length; i++)
                {
                    int slot = allSlots[i];
                    rig.GrabBowFromRack(HandSide.Left, ref left, ref right);
                    Assert.AreEqual(GearLocation.Held, rig.Gear.BowLocation);

                    // 슬롯 진입 시 빈 자리 고리 빛남 확인
                    left.Position = rig.Slots.Center(slot);
                    rig.Step(ref left, ref right);
                    Assert.AreEqual(slot, rig.Gear.HighlightedSlot);
                    Assert.IsFalse(rig.Gear.IsHighlightedSlotOccupied);

                    // 놓기 -> 0.1초 장착
                    left.GripValue = 0f;
                    rig.Step(ref left, ref right);
                    Assert.AreEqual(GearLocation.Mounted, rig.Gear.BowLocation);
                    Assert.AreEqual(slot, rig.Gear.BowSlot);

                    // 0.1초(8프레임 @ 80Hz) 블렌드 완료 후 자세 확인
                    for (int f = 0; f < 10; f++)
                    {
                        rig.Step(ref left, ref right);
                    }

                    Assert.That(Vector3.Distance(rig.Bow.Grip.position, rig.Slots.Center(slot)), Is.LessThanOrEqualTo(0.005f));
                    if (slot != BodySlots.Back)
                    {
                        // §2.6: 허리의 활은 뒤로 45도 기울여 건다.
                        float backAngle = Vector3.Angle(rig.Bow.transform.up, rig.Slots.Rotation * (Quaternion.Euler(-45f, 0f, 0f) * Vector3.up));
                        Assert.LessOrEqual(backAngle, 1.0f);
                    }

                    // 다시 쥐어 해제
                    left.Position = slot == BodySlots.Back ? rig.Slots.World(rig.EquipmentProfile.Entrance) : rig.Slots.Center(slot);
                    left.GripValue = 0.85f;
                    rig.Step(ref left, ref right);
                    Assert.AreEqual(GearLocation.Held, rig.Gear.BowLocation);

                    // 구역 안 바닥에 내려놓고 거치대로 즉시 복귀시켜 다음 슬롯 준비
                    left.Position = rig.HeadCenter + new Vector3(-0.4f, -0.4f, 0.4f);
                    left.GripValue = 0f;
                    rig.Step(ref left, ref right);
                    Assert.AreEqual(GearLocation.Ground, rig.Gear.BowLocation);
                    Assert.AreEqual(string.Empty, rig.Gear.Recall(isBow: true));
                    for (int f = 0; f < 30; f++)
                    {
                        rig.Step(ref left, ref right);
                    }

                    Assert.AreEqual(GearLocation.OnRack, rig.Gear.BowLocation);
                }

                // 2) 화살통 × 3자리 장착 및 해제
                for (int i = 0; i < allSlots.Length; i++)
                {
                    int slot = allSlots[i];
                    rig.GrabQuiverFromRack(HandSide.Right, ref left, ref right);
                    Assert.AreEqual(GearLocation.Held, rig.Gear.QuiverLocation);

                    right.Position = rig.Slots.Center(slot);
                    rig.Step(ref left, ref right);
                    Assert.AreEqual(slot, rig.Gear.HighlightedSlot);
                    Assert.IsFalse(rig.Gear.IsHighlightedSlotOccupied);

                    right.GripValue = 0f;
                    rig.Step(ref left, ref right);
                    Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation);
                    Assert.AreEqual(slot, rig.Gear.QuiverSlot);

                    for (int f = 0; f < 10; f++)
                    {
                        rig.Step(ref left, ref right);
                    }

                    Assert.IsFalse(rig.Quiver.CollisionRoot.activeSelf, "몸에 건 화살통은 세상 물체와 충돌하지 않아야 합니다.");
                    if (slot == BodySlots.Back)
                    {
                        Assert.AreEqual(QuiverMount.Back, rig.Quiver.Mount);
                        Assert.IsTrue(rig.QuiverHarnessRenderer.enabled);
                    }
                    else
                    {
                        Assert.AreEqual(slot == BodySlots.Left ? QuiverMount.LeftHip : QuiverMount.RightHip, rig.Quiver.Mount);
                        Assert.IsFalse(rig.QuiverHarnessRenderer.enabled);
                        Assert.That(Vector3.Distance(rig.Quiver.Mouth.position, rig.Slots.Center(slot)), Is.LessThanOrEqualTo(0.005f));
                    }

                    // 몸체 손잡이로 해제
                    right.Position = slot == BodySlots.Back
                        ? rig.Slots.World(rig.EquipmentProfile.Handle)
                        : rig.Slots.Center(slot) - Vector3.up * rig.EquipmentProfile.HipGripDrop;
                    right.GripValue = 0.85f;
                    rig.Step(ref left, ref right);
                    Assert.AreEqual(GearLocation.Held, rig.Gear.QuiverLocation);

                    right.Position = rig.HeadCenter + new Vector3(0.4f, -0.4f, 0.4f);
                    right.GripValue = 0f;
                    rig.Step(ref left, ref right);
                    Assert.AreEqual(string.Empty, rig.Gear.Recall(isBow: false));
                    for (int f = 0; f < 30; f++)
                    {
                        rig.Step(ref left, ref right);
                    }

                    Assert.AreEqual(GearLocation.OnRack, rig.Gear.QuiverLocation);
                }
            }
            finally
            {
                rig.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator A6_N2_OccupiedSlot_HoldDropsNaturallyAndToggleStaysInHand()
        {
            RangeGearTestRig rig = new RangeGearTestRig(leftMode: GripMode.Hold, rightMode: GripMode.Toggle);
            try
            {
                yield return null;

                HandFrameInput left = HandFrameInput.CreateConnected(rig.HeadCenter + new Vector3(-0.3f, -0.3f, 0.3f), Quaternion.identity, 0f);
                HandFrameInput right = HandFrameInput.CreateConnected(rig.HeadCenter + new Vector3(0.3f, -0.3f, 0.3f), Quaternion.identity, 0f);

                // 화살통을 등에 먼저 장착
                rig.GrabQuiverFromRack(HandSide.Left, ref left, ref right);
                left.Position = rig.Slots.Center(BodySlots.Back);
                left.GripValue = 0f;
                rig.Step(ref left, ref right);
                Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation);
                Assert.AreEqual(BodySlots.Back, rig.Gear.QuiverSlot);

                // 토글 오른손으로 활을 쥐고 찬 등 슬롯에 들어가 놓기 -> 거부, 손에 남음 (H22)
                rig.GrabBowFromRack(HandSide.Right, ref left, ref right);
                right.GripValue = 0f; // 토글 떼기
                rig.Step(ref left, ref right);

                right.Position = rig.Slots.Center(BodySlots.Back);
                rig.Step(ref left, ref right);
                Assert.AreEqual(BodySlots.Back, rig.Gear.HighlightedSlot);
                Assert.IsTrue(rig.Gear.IsHighlightedSlotOccupied, "찬 자리는 놓기 전부터 사용 중 표시가 켜져야 합니다.");

                right.GripValue = 0.85f; // 토글 놓기 시도
                WeaponFrameOutput toggleReject = rig.Step(ref left, ref right);
                Assert.IsTrue(toggleReject.Events.HasToggleOccupiedMountRejected);
                Assert.AreEqual(GearLocation.Held, rig.Gear.BowLocation);
                Assert.AreEqual(HandState.HoldingBow, toggleReject.RightHand.State);

                // 반대 빈 왼손(홀딩)으로 활 넘겨받기 후 찬 등 슬롯에서 놓기 -> 자연 낙하 (H4, N2)
                right.GripValue = 0f;
                rig.Step(ref left, ref right);
                left.Position = rig.Bow.Grip.position;
                left.GripValue = 0.85f;
                WeaponFrameOutput handoff = rig.Step(ref left, ref right);
                Assert.IsTrue(handoff.Events.HasBowHandedOff);
                Assert.AreEqual(HandSide.Left, rig.Gear.BowHeldHand);

                left.Position = rig.Slots.Center(BodySlots.Back);
                rig.Step(ref left, ref right);
                Assert.IsTrue(rig.Gear.IsHighlightedSlotOccupied);

                left.GripValue = 0f; // 홀딩 놓기 -> 자연 낙하
                WeaponFrameOutput holdDrop = rig.Step(ref left, ref right);
                Assert.IsTrue(holdDrop.Events.HasDroppedBow);
                Assert.AreEqual(GearLocation.Ground, rig.Gear.BowLocation);
                Assert.AreEqual(HandState.Empty, holdDrop.LeftHand.State);
                Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation, "등에 있던 화살통은 그대로 유지되어야 합니다.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator A6_BackQuiver_BuckleAndBodyDetachFiveTimesEachHand_AndBlockedDuringNockDrawString()
        {
            RangeGearTestRig rig = new RangeGearTestRig();
            try
            {
                yield return null;

                Vector3 leftRestPos = rig.HeadCenter + new Vector3(-0.35f, -0.3f, 0.35f);
                Vector3 rightRestPos = rig.HeadCenter + new Vector3(0.35f, -0.3f, 0.35f);
                HandFrameInput left = HandFrameInput.CreateConnected(leftRestPos, Quaternion.identity, 0f);
                HandFrameInput right = HandFrameInput.CreateConnected(rightRestPos, Quaternion.identity, 0f);

                // 1) 등 화살통 버클·몸체로 좌우 손 각 5회 벗기 (총 20회)
                for (int handIdx = 0; handIdx < 2; handIdx++)
                {
                    HandSide side = (HandSide)handIdx;
                    for (int mode = 0; mode < 2; mode++)
                    {
                        bool useBuckle = mode == 0;
                        for (int rep = 0; rep < 5; rep++)
                        {
                            // 화살통을 등에 장착 (직전 반복에서 반대 손이 쥐고 있던 경우 그 손으로 장착)
                            if (rig.Gear.QuiverLocation == GearLocation.OnRack)
                            {
                                rig.GrabQuiverFromRack(side, ref left, ref right);
                            }

                            HandSide mountHand = rig.Gear.QuiverHeldHand ?? side;
                            if (mountHand == HandSide.Left)
                            {
                                left.Position = rig.Slots.Center(BodySlots.Back);
                                left.GripValue = 0f;
                            }
                            else
                            {
                                right.Position = rig.Slots.Center(BodySlots.Back);
                                right.GripValue = 0f;
                            }

                            rig.Step(ref left, ref right);
                            Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation);
                            Assert.AreEqual(BodySlots.Back, rig.Gear.QuiverSlot);

                            // 반대 손은 중립 위치로 복귀시켜 탈착 고리 판정에 간섭하지 않도록 유지
                            if (side == HandSide.Left)
                            {
                                right.Position = rightRestPos;
                                right.GripValue = 0f;
                            }
                            else
                            {
                                left.Position = leftRestPos;
                                left.GripValue = 0f;
                            }

                            Vector3 detachPos = useBuckle
                                ? rig.Slots.World(rig.EquipmentProfile.Buckle)
                                : rig.Slots.World(rig.EquipmentProfile.Handle);

                            // 빈손으로 접근 -> 해당 탈착 고리 표시 확인
                            if (side == HandSide.Left)
                            {
                                left.Position = detachPos;
                                left.GripValue = 0f;
                            }
                            else
                            {
                                right.Position = detachPos;
                                right.GripValue = 0f;
                            }

                            rig.Step(ref left, ref right);
                            Assert.AreEqual(useBuckle, rig.Gear.IsBuckleDetachHintVisible);
                            Assert.AreEqual(!useBuckle, rig.Gear.IsBodyDetachHintVisible);
                            Assert.AreEqual(useBuckle, rig.BuckleDetachRing.IsVisible);
                            Assert.AreEqual(!useBuckle, rig.BodyDetachRing.IsVisible);

                            // 쥐기 -> 화살통 벗기 성공
                            if (side == HandSide.Left)
                            {
                                left.GripValue = 0.85f;
                            }
                            else
                            {
                                right.GripValue = 0.85f;
                            }

                            rig.Step(ref left, ref right);
                            Assert.AreEqual(GearLocation.Held, rig.Gear.QuiverLocation);
                            Assert.AreEqual(side, rig.Gear.QuiverHeldHand);
                        }
                    }
                }

                // 화살통을 등에 걸어두고 활을 왼손에 쥔다
                right.Position = rig.Slots.Center(BodySlots.Back);
                right.GripValue = 0f;
                rig.Step(ref left, ref right);
                Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation);

                rig.GrabBowFromRack(HandSide.Left, ref left, ref right);
                Vector3 bowPos = rig.HeadCenter + new Vector3(0f, -0.35f, 0.25f);
                left.Position = bowPos;
                for (int f = 0; f < 10; f++)
                {
                    rig.Step(ref left, ref right);
                }

                // 2) 시위 20cm 이내에서는 가슴 버클 벗기 꺼짐 확인 (§2.6)
                Vector3 bucklePos = rig.Slots.World(rig.EquipmentProfile.Buckle);
                // 활의 쉬는 오늬가 버클에서 10cm 이내 오도록 배치
                left.Position = bucklePos + new Vector3(0f, -0.04f, 0.16f);
                right.Position = bucklePos;
                right.GripValue = 0f;
                rig.Step(ref left, ref right);
                Assert.IsFalse(rig.Gear.IsBuckleDetachHintVisible, "시위 20cm 이내에서는 가슴 버클 벗기가 꺼져야 합니다.");

                right.GripValue = 0.85f;
                rig.Step(ref left, ref right);
                Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation);

                // 3) 시위 쥐기 / 걸림 / 당김 상태에서 활을 장착 영역에 넣고 놓아도 장착 0회(H6/H7 낙하) 및 등 화살통 벗기 0회
                right.GripValue = 0f;
                left.Position = rig.HeadCenter + new Vector3(0f, -0.30f, 0.40f);
                rig.Step(ref left, ref right);

                // 등 화살통에서 화살 꺼내기 -> 시위에 걸기 -> 당김 -> 발사 시각 효과까지 확인
                right.Position = rig.Slots.World(rig.EquipmentProfile.Entrance);
                right.GripValue = 0.85f;
                WeaponFrameOutput drewArrow = rig.Step(ref left, ref right);
                Assert.AreEqual(HandState.HoldingArrow, drewArrow.RightHand.State);
                Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation);

                Vector3 restingNock = rig.Bow.transform.TransformPoint(rig.WeaponProfile.GetLocalRestingNockPosition());
                right.Position = restingNock;
                right.HasExplicitArrowPose = true;
                right.ArrowNockPosition = restingNock;
                right.ArrowForward = Vector3.forward;
                WeaponFrameOutput nocked = rig.Step(ref left, ref right);
                Assert.IsTrue(nocked.Events.HasArrowNocked);

                // 걸림 중 활을 빈 허리 장착 슬롯에 넣어도 자리 빛남 없음 (시위 손도 함께 이동해 H18 되찾기 미발생 유지)
                left.Position = rig.Slots.Center(BodySlots.Left);
                Vector3 movedRestingNock = left.Position + rig.WeaponProfile.GetLocalRestingNockPosition();
                right.Position = movedRestingNock;
                right.ArrowNockPosition = movedRestingNock;
                rig.Step(ref left, ref right);
                Assert.AreEqual(HandState.ArrowNocked, rig.Session.GetHandState(HandSide.Right));
                Assert.AreEqual(-1, rig.Gear.HighlightedSlot, "화살이 걸린 활에는 장착 자리 빛남이 없어야 합니다.");
                Assert.IsFalse(rig.Gear.IsBuckleDetachHintVisible);
                Assert.IsFalse(rig.Gear.IsBodyDetachHintVisible);

                // 당김 100% -> LongbowVisual.DrawMeters 반영 + 발사 -> PlayRelease 동작
                left.Position = rig.HeadCenter + new Vector3(0f, -0.30f, 0.45f);
                right.HasExplicitArrowPose = false;
                right.Position = left.Position + rig.WeaponProfile.GetLocalDrawnNockPosition(0.55f);
                for (int f = 0; f < 22; f++)
                {
                    rig.Step(ref left, ref right);
                }

                Assert.That(rig.Bow.DrawMeters, Is.EqualTo(0.55f).Within(0.01f));

                right.GripValue = 0f;
                WeaponFrameOutput fired = rig.Step(ref left, ref right);
                Assert.IsTrue(fired.Shot.HasShot);

                // 다시 시위만 쥔 채 활 손을 빈 허리 슬롯에서 놓기 -> 장착 0회, H6 낙하!
                right.Position = rig.Bow.transform.TransformPoint(rig.WeaponProfile.GetLocalRestingNockPosition());
                right.GripValue = 0.85f;
                rig.Step(ref left, ref right);
                Assert.AreEqual(HandState.HoldingString, rig.Session.GetHandState(HandSide.Right));

                left.Position = rig.Slots.Center(BodySlots.Left);
                left.GripValue = 0f;
                WeaponFrameOutput h6Drop = rig.Step(ref left, ref right);
                Assert.IsTrue(h6Drop.Events.HasDroppedBow);
                Assert.AreEqual(GearLocation.Ground, rig.Gear.BowLocation, "시위를 쥔 활은 장착 영역 안이어도 걸리지 않고 떨어져야 합니다.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator S10_OccludedBackQuiver_FollowsAllFiveRulesAndNeverDetachesFromShoulderReach()
        {
            RangeGearTestRig rig = new RangeGearTestRig();
            try
            {
                yield return null;

                HandFrameInput left = HandFrameInput.CreateConnected(rig.HeadCenter + new Vector3(-0.35f, -0.3f, 0.35f), Quaternion.identity, 0f);
                HandFrameInput right = HandFrameInput.CreateConnected(rig.HeadCenter + new Vector3(0.35f, -0.3f, 0.35f), Quaternion.identity, 0f);

                // 화살통을 등에 장착
                rig.GrabQuiverFromRack(HandSide.Left, ref left, ref right);
                left.Position = rig.Slots.Center(BodySlots.Back);
                left.GripValue = 0f;
                rig.Step(ref left, ref right);
                Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation);
                Assert.AreEqual(BodySlots.Back, rig.Gear.QuiverSlot);

                Vector3 entrance = rig.Slots.World(rig.EquipmentProfile.Entrance);
                Vector3 handle = rig.Slots.World(rig.EquipmentProfile.Handle);
                Vector3 buckle = rig.Slots.World(rig.EquipmentProfile.Buckle);
                Vector3 nearShoulder = rig.Slots.World(new Vector3(0.20f, 0.0f, 0.02f)); // 넓힌 입구 안
                Vector3 lowWaist = rig.Slots.World(new Vector3(0f, -0.47f, -0.20f)); // 머리 아래 45cm 이상

                // 규칙 3: 어깨 옆에서 마지막 확인 후 가려진 채 몸체 위치로 추정돼도 화살 꺼냄 (화살통 벗기 0회!)
                right.Position = nearShoulder;
                right.HasValidPosition = true;
                right.GripValue = 0f;
                rig.Step(ref left, ref right);

                right.HasValidPosition = false;
                right.HasEstimatedPosition = true;
                right.Position = handle;
                right.GripValue = 0.85f;
                WeaponFrameOutput shoulderDraw = rig.Step(ref left, ref right);
                Assert.AreEqual(HandState.HoldingArrow, shoulderDraw.RightHand.State);
                Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation, "어깨 위에서 가려진 손이 화살통을 벗기면 안 됩니다.");

                // H9 가려진 손으로 화살통에 화살 되돌려 넣기
                right.GripValue = 0f;
                WeaponFrameOutput stored = rig.Step(ref left, ref right);
                Assert.IsTrue(stored.Events.HasStoredArrowInQuiver);
                Assert.AreEqual(HandState.Empty, stored.RightHand.State);

                // 규칙 1: 허리 아래에서 사라졌어도 현재 추정 위치가 입구 안이면 화살 꺼냄
                right.HasValidPosition = true;
                right.HasEstimatedPosition = false;
                right.Position = lowWaist;
                rig.Step(ref left, ref right);

                right.HasValidPosition = false;
                right.HasEstimatedPosition = true;
                right.Position = entrance;
                right.GripValue = 0.85f;
                WeaponFrameOutput rule1 = rig.Step(ref left, ref right);
                Assert.AreEqual(HandState.HoldingArrow, rule1.RightHand.State);
                right.GripValue = 0f;
                rig.Step(ref left, ref right);

                // 규칙 2: 버클에서 마지막 확인 후 가려져 버클 밖이면 반응 없음, 버클 안이면 벗음
                right.HasValidPosition = true;
                right.HasEstimatedPosition = false;
                right.Position = buckle;
                rig.Step(ref left, ref right);

                right.HasValidPosition = false;
                right.HasEstimatedPosition = true;
                right.Position = handle;
                right.GripValue = 0.85f;
                WeaponFrameOutput rule2Miss = rig.Step(ref left, ref right);
                Assert.AreEqual(HandState.Empty, rule2Miss.RightHand.State);
                Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation);

                right.GripValue = 0f;
                rig.Step(ref left, ref right);
                right.Position = buckle;
                right.GripValue = 0.85f;
                WeaponFrameOutput rule2Hit = rig.Step(ref left, ref right);
                Assert.AreEqual(HandState.HoldingQuiver, rule2Hit.RightHand.State);
                Assert.AreEqual(GearLocation.Held, rig.Gear.QuiverLocation);

                // 다시 등에 걸고 규칙 4: 머리 아래 45cm 이상에서 가려진 뒤 몸체 범위 안이면 벗음
                right.HasValidPosition = true;
                right.HasEstimatedPosition = false;
                right.Position = rig.Slots.Center(BodySlots.Back);
                right.GripValue = 0f;
                rig.Step(ref left, ref right);
                Assert.AreEqual(GearLocation.Mounted, rig.Gear.QuiverLocation);

                right.Position = lowWaist;
                rig.Step(ref left, ref right);

                right.HasValidPosition = false;
                right.HasEstimatedPosition = true;
                right.Position = handle;
                right.GripValue = 0.85f;
                WeaponFrameOutput rule4Hit = rig.Step(ref left, ref right);
                Assert.AreEqual(HandState.HoldingQuiver, rule4Hit.RightHand.State);
                Assert.AreEqual(GearLocation.Held, rig.Gear.QuiverLocation);
            }
            finally
            {
                rig.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator Prepare_PreservesExternalCandidates_AndUsesQuiverBodySurfaceDistance()
        {
            RangeGearTestRig rig = new RangeGearTestRig();
            try
            {
                yield return null;

                // 화살통 위쪽 끝 표면(원점에서 +Y 28cm, +Z 7cm + 6cm = 13cm -> 표면에서 6cm 이내, 중심에서는 30.8cm)에서 집기 가능
                Vector3 nearTopSurface = rig.Quiver.transform.TransformPoint(new Vector3(0f, 0.28f, QuiverVisual.DiameterMeters * 0.5f + 0.06f));
                Vector3 farTopSurface = rig.Quiver.transform.TransformPoint(new Vector3(0f, 0.28f, QuiverVisual.DiameterMeters * 0.5f + 0.11f));

                HandFrameInput left = HandFrameInput.CreateConnected(farTopSurface, Quaternion.identity, 0f);
                HandFrameInput right = HandFrameInput.CreateConnected(nearTopSurface, Quaternion.identity, 0f);

                // 외부 후보(바닥 화살)를 목록에 미리 넣었을 때 Prepare가 목록을 지우지 않고 유지하는지 확인
                GrabCandidate externalArrow = new GrabCandidate(GrabCandidateKind.DroppedArrow, 999, nearTopSurface, true);
                rig.Step(ref left, ref right, extraLeftCandidate: externalArrow, extraRightCandidate: externalArrow);

                bool foundExternalOnLeft = false;
                bool foundQuiverOnLeft = false;
                for (int i = 0; i < rig.LastLeftCandidates.Count; i++)
                {
                    if (rig.LastLeftCandidates[i].TargetId == 999) foundExternalOnLeft = true;
                    if (rig.LastLeftCandidates[i].Kind == GrabCandidateKind.GroundQuiver) foundQuiverOnLeft = true;
                }

                bool foundExternalOnRight = false;
                bool foundQuiverOnRight = false;
                for (int i = 0; i < rig.LastRightCandidates.Count; i++)
                {
                    if (rig.LastRightCandidates[i].TargetId == 999) foundExternalOnRight = true;
                    if (rig.LastRightCandidates[i].Kind == GrabCandidateKind.GroundQuiver) foundQuiverOnRight = true;
                }

                Assert.IsTrue(foundExternalOnLeft, "Prepare가 외부 후보 목록을 지우면 안 됩니다.");
                Assert.IsFalse(foundQuiverOnLeft, "화살통 표면에서 11cm(>8cm) 떨어진 손에는 후보가 추가되면 안 됩니다.");
                Assert.IsTrue(foundExternalOnRight, "Prepare가 외부 후보 목록을 지우면 안 됩니다.");
                Assert.IsTrue(foundQuiverOnRight, "화살통 표면에서 6cm(<=8cm) 이내 손에는 GroundQuiver 후보가 추가되어야 합니다.");

                // 실제로 위쪽 표면 6cm 지점에서 화살통 집기 성공 확인
                right.GripValue = 0.85f;
                rig.Step(ref left, ref right);
                Assert.AreEqual(GearLocation.Held, rig.Gear.QuiverLocation);
                Assert.AreEqual(HandSide.Right, rig.Gear.QuiverHeldHand);
            }
            finally
            {
                rig.Dispose();
            }
        }
    }
}

using System.Collections;
using BowSimulator.Equipment;
using BowSimulator.Gear;
using BowSimulator.Tests.PlayMode.Gear;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Gate01Core
{
    public sealed class Gate01CoreHandoffPlayModeTests
    {
        private RangeGearTestRig _rig;

        [TearDown]
        public void DisposeRig()
        {
            _rig?.Dispose();
            _rig = null;
        }

        [UnityTest]
        public IEnumerator SimultaneousHandoff_RangeGear_BothDirections_HoldAndToggle_MountZoneInAndOut_AndSubsequentRelease()
        {
            HandSide[] giverHands = { HandSide.Left, HandSide.Right };
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };
            // 0 = Outside mount zone, 1 = Empty hip slot, 2 = Occupied hip slot (quiver mounted)
            int[] zones = { 0, 1, 2 };

            foreach (HandSide fromHand in giverHands)
            {
                HandSide toHand = fromHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                foreach (GripMode fromMode in modes)
                {
                    foreach (GripMode toMode in modes)
                    {
                        foreach (int zone in zones)
                        {
                            GripMode leftMode = fromHand == HandSide.Left ? fromMode : toMode;
                            GripMode rightMode = fromHand == HandSide.Right ? fromMode : toMode;
                            _rig = new RangeGearTestRig(leftMode: leftMode, rightMode: rightMode);
                            yield return null;

                            HandFrameInput left = HandFrameInput.CreateConnected(_rig.HeadCenter + new Vector3(-0.3f, -0.25f, 0.45f), Quaternion.identity, 0f);
                            HandFrameInput right = HandFrameInput.CreateConnected(_rig.HeadCenter + new Vector3(0.3f, -0.25f, 0.45f), Quaternion.identity, 0f);

                            int targetSlot = BodySlots.Left;
                            if (zone == 2)
                            {
                                // Mount quiver on left hip so the slot is occupied.
                                _rig.GrabQuiverFromRack(toHand, ref left, ref right);
                                SetPos(toHand, _rig.Slots.Center(targetSlot), ref left, ref right);
                                if (toMode == GripMode.Toggle)
                                {
                                    SetGrip(toHand, 0f, ref left, ref right);
                                    _rig.Step(ref left, ref right);
                                    SetGrip(toHand, 0.85f, ref left, ref right);
                                    _rig.Step(ref left, ref right);
                                    SetGrip(toHand, 0f, ref left, ref right);
                                    _rig.Step(ref left, ref right);
                                }
                                else
                                {
                                    SetGrip(toHand, 0f, ref left, ref right);
                                    _rig.Step(ref left, ref right);
                                }

                                Assert.AreEqual(GearLocation.Mounted, _rig.Gear.QuiverLocation);
                                Assert.AreEqual(targetSlot, _rig.Gear.QuiverSlot);
                            }

                            // Giver grabs bow from rack.
                            _rig.GrabBowFromRack(fromHand, ref left, ref right);
                            Assert.AreEqual(GearLocation.Held, _rig.Gear.BowLocation);
                            Assert.AreEqual(fromHand, _rig.Gear.BowHeldHand);

                            if (fromMode == GripMode.Toggle)
                            {
                                SetGrip(fromHand, 0f, ref left, ref right);
                                _rig.Step(ref left, ref right);
                            }

                            // Move both hands to handoff point (outside mount zone or inside left hip slot).
                            Vector3 handoffPoint = zone == 0
                                ? _rig.HeadCenter + new Vector3(0f, -0.20f, 0.45f)
                                : _rig.Slots.Center(targetSlot);
                            SetPos(fromHand, handoffPoint, ref left, ref right);
                            SetPos(toHand, handoffPoint + Vector3.right * 0.02f, ref left, ref right);
                            for (int i = 0; i < 12; i++)
                            {
                                _rig.Step(ref left, ref right);
                            }

                            // Simultaneous release on giver + grab on receiver.
                            SetGrip(fromHand, fromMode == GripMode.Hold ? 0f : 0.85f, ref left, ref right);
                            SetGrip(toHand, 0.85f, ref left, ref right);
                            WeaponFrameOutput handoff = _rig.Step(ref left, ref right);

                            HandVisualState toVis = toHand == HandSide.Left ? handoff.LeftHand : handoff.RightHand;
                            string tag = $"PlayMode from={fromHand}({fromMode})->to={toHand}({toMode}), zone={zone}";
                            TestContext.WriteLine(
                                $"[D4-PlayMode] {tag}: HandedOff={handoff.Events.HasBowHandedOff}, " +
                                $"BowLoc={_rig.Gear.BowLocation}, BowHeld={_rig.Gear.BowHeldHand}, " +
                                $"toState={toVis.State}, Dropped={handoff.Events.HasDroppedBow}, MountedSlot={handoff.Events.MountedBowSlotId}");

                            Assert.IsTrue(handoff.Events.HasBowHandedOff, $"Handoff must be 1 ({tag})");
                            Assert.AreEqual(HandState.HoldingBow, toVis.State, $"Receiver must hold bow ({tag})");
                            Assert.AreEqual(GearLocation.Held, _rig.Gear.BowLocation, $"Bow must remain Held ({tag})");
                            Assert.AreEqual(toHand, _rig.Gear.BowHeldHand, $"BowHeldHand must be receiver ({tag})");
                            Assert.IsFalse(handoff.Events.HasDroppedBow, $"Drop must be 0 ({tag})");
                            Assert.AreEqual(-1, handoff.Events.MountedBowSlotId, $"Mount must be 0 ({tag})");
                            Assert.AreEqual(-1, _rig.Gear.BowSlot, $"BowSlot must be -1 ({tag})");

                            // Release giver grip and confirm normal subsequent release by receiver.
                            SetGrip(fromHand, 0f, ref left, ref right);
                            SetPos(fromHand, _rig.HeadCenter + new Vector3(0f, -0.25f, 0.70f), ref left, ref right);
                            SetPos(toHand, handoffPoint, ref left, ref right);

                            if (toMode == GripMode.Toggle)
                            {
                                SetGrip(toHand, 0f, ref left, ref right);
                                WeaponFrameOutput holdFrame = _rig.Step(ref left, ref right);
                                Assert.AreEqual(GearLocation.Held, _rig.Gear.BowLocation, $"Toggle must stay held after release ({tag})");
                                Assert.IsFalse(holdFrame.Events.HasDroppedBow, $"Toggle release edge must not drop ({tag})");

                                // Next new press performs normal release.
                                SetGrip(toHand, 0.85f, ref left, ref right);
                                WeaponFrameOutput rel = _rig.Step(ref left, ref right);
                                AssertGearRelease(rel, GripMode.Toggle, zone, targetSlot, tag);
                            }
                            else
                            {
                                _rig.Step(ref left, ref right);
                                Assert.AreEqual(GearLocation.Held, _rig.Gear.BowLocation, $"Hold must stay held ({tag})");

                                SetGrip(toHand, 0f, ref left, ref right);
                                WeaponFrameOutput rel = _rig.Step(ref left, ref right);
                                AssertGearRelease(rel, GripMode.Hold, zone, targetSlot, tag);
                            }

                            _rig.Dispose();
                            _rig = null;
                        }
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator SimultaneousHandoff_RangeGear_RejectedOutsideRange_MountsOrDropsNormally()
        {
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };
            int[] zones = { 0, 1, 2 }; // 0=Outside, 1=EmptySlot, 2=OccupiedSlot

            foreach (GripMode mode in modes)
            {
                foreach (int zone in zones)
                {
                    _rig = new RangeGearTestRig(leftMode: mode, rightMode: mode);
                    yield return null;

                    HandFrameInput left = HandFrameInput.CreateConnected(_rig.HeadCenter + new Vector3(-0.3f, -0.25f, 0.45f), Quaternion.identity, 0f);
                    HandFrameInput right = HandFrameInput.CreateConnected(_rig.HeadCenter + new Vector3(0.3f, -0.25f, 0.45f), Quaternion.identity, 0f);

                    int targetSlot = BodySlots.Left;
                    if (zone == 2)
                    {
                        _rig.GrabQuiverFromRack(HandSide.Right, ref left, ref right);
                        right.Position = _rig.Slots.Center(targetSlot);
                        if (mode == GripMode.Toggle)
                        {
                            right.GripValue = 0f;
                            _rig.Step(ref left, ref right);
                            right.GripValue = 0.85f;
                            _rig.Step(ref left, ref right);
                            right.GripValue = 0f;
                            _rig.Step(ref left, ref right);
                        }
                        else
                        {
                            right.GripValue = 0f;
                            _rig.Step(ref left, ref right);
                        }
                    }

                    _rig.GrabBowFromRack(HandSide.Left, ref left, ref right);
                    if (mode == GripMode.Toggle)
                    {
                        left.GripValue = 0f;
                        _rig.Step(ref left, ref right);
                    }

                    Vector3 bowPoint = zone == 0
                        ? _rig.HeadCenter + new Vector3(0f, -0.20f, 0.45f)
                        : _rig.Slots.Center(targetSlot);
                    left.Position = bowPoint;
                    // Right hand far outside 8cm handoff range.
                    right.Position = bowPoint + Vector3.right * 0.40f;
                    for (int i = 0; i < 12; i++)
                    {
                        _rig.Step(ref left, ref right);
                    }

                    left.GripValue = mode == GripMode.Hold ? 0f : 0.85f;
                    right.GripValue = 0.85f;
                    WeaponFrameOutput rejected = _rig.Step(ref left, ref right);

                    string tag = $"PlayModeReject mode={mode}, zone={zone}";
                    Assert.IsFalse(rejected.Events.HasBowHandedOff, $"Handoff must be rejected ({tag})");
                    Assert.AreEqual(HandState.Empty, rejected.RightHand.State, $"Receiver must remain Empty ({tag})");
                    AssertGearRelease(rejected, mode, zone, targetSlot, tag);

                    _rig.Dispose();
                    _rig = null;
                }
            }
        }

        private void AssertGearRelease(WeaponFrameOutput output, GripMode mode, int zone, int slot, string tag)
        {
            if (zone == 1)
            {
                Assert.AreEqual(slot, output.Events.MountedBowSlotId, $"Expected mount ({tag})");
                Assert.AreEqual(GearLocation.Mounted, _rig.Gear.BowLocation, $"Expected Mounted ({tag})");
            }
            else if (zone == 2 && mode == GripMode.Toggle)
            {
                Assert.IsTrue(output.Events.HasToggleOccupiedMountRejected, $"Expected H22 reject ({tag})");
                Assert.AreEqual(GearLocation.Held, _rig.Gear.BowLocation, $"Expected Held on H22 ({tag})");
            }
            else
            {
                Assert.IsTrue(output.Events.HasDroppedBow, $"Expected drop ({tag})");
                Assert.AreEqual(GearLocation.Ground, _rig.Gear.BowLocation, $"Expected Ground ({tag})");
            }
        }

        private static void SetPos(HandSide side, Vector3 pos, ref HandFrameInput left, ref HandFrameInput right)
        {
            if (side == HandSide.Left) left.Position = pos;
            else right.Position = pos;
        }

        private static void SetGrip(HandSide side, float value, ref HandFrameInput left, ref HandFrameInput right)
        {
            if (side == HandSide.Left) left.GripValue = value;
            else right.GripValue = value;
        }
    }
}

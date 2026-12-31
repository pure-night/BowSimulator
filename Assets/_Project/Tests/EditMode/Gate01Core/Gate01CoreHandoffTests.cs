using System.Collections.Generic;
using BowSimulator.Tests.EditMode.Weapons;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Gate01Core
{
    public sealed class Gate01CoreHandoffTests
    {
        public enum MountZoneCase
        {
            Outside,
            EmptySlot,
            OccupiedSlot
        }

        [Test]
        public void SimultaneousHandoff_BothDirections_HoldAndToggle_MountZoneInAndOut_SucceedsWithoutDropOrMount()
        {
            HandSide[] giverHands = { HandSide.Left, HandSide.Right };
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };
            MountZoneCase[] mountZones = { MountZoneCase.Outside, MountZoneCase.EmptySlot, MountZoneCase.OccupiedSlot };

            foreach (HandSide fromHand in giverHands)
            {
                HandSide toHand = fromHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                foreach (GripMode fromMode in modes)
                {
                    foreach (GripMode toMode in modes)
                    {
                        foreach (MountZoneCase zone in mountZones)
                        {
                            GripMode leftMode = fromHand == HandSide.Left ? fromMode : toMode;
                            GripMode rightMode = fromHand == HandSide.Right ? fromMode : toMode;
                            WeaponTestHarness harness = new WeaponTestHarness(leftMode: leftMode, rightMode: rightMode);
                            try
                            {
                                Vector3 bowPos = new Vector3(0f, 1.3f, 0.3f);
                                List<GrabCandidate> fromCands = new List<GrabCandidate>
                                {
                                    new GrabCandidate(GrabCandidateKind.GroundBow, 1001, bowPos, true)
                                };
                                List<GrabCandidate> toCands = new List<GrabCandidate>();

                                HandFrameInput fromIn = HandFrameInput.CreateConnected(bowPos, Quaternion.identity, 0f, grabCandidates: fromCands);
                                HandFrameInput toIn = HandFrameInput.CreateConnected(bowPos, Quaternion.identity, 0f, grabCandidates: toCands);
                                harness.StepByRole(fromHand, fromIn, toIn);

                                // Giver grabs the bow.
                                fromIn.GripValue = 0.85f;
                                harness.StepByRole(fromHand, fromIn, toIn);
                                fromCands.Clear();
                                Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(fromHand));

                                if (fromMode == GripMode.Toggle)
                                {
                                    fromIn.GripValue = 0f;
                                    harness.StepByRole(fromHand, fromIn, toIn);
                                }

                                // Prepare simultaneous release on giver + OppositeBowGrip grab on receiver.
                                ApplyMountFlags(ref fromIn, zone, slotId: 1);
                                ApplyMountFlags(ref toIn, zone, slotId: 1);
                                toCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1001, bowPos, true));
                                fromIn.GripValue = fromMode == GripMode.Hold ? 0f : 0.85f;
                                toIn.GripValue = 0.85f;

                                WeaponFrameOutput handoffOut = harness.StepByRole(fromHand, fromIn, toIn);
                                toCands.Clear();

                                HandVisualState fromVis = fromHand == HandSide.Left ? handoffOut.LeftHand : handoffOut.RightHand;
                                HandVisualState toVis = toHand == HandSide.Left ? handoffOut.LeftHand : handoffOut.RightHand;
                                GrabCandidateKind toGrabKind = toHand == HandSide.Left
                                    ? handoffOut.Events.LeftGrabbedKind
                                    : handoffOut.Events.RightGrabbedKind;
                                GrabCandidateKind fromGrabKind = fromHand == HandSide.Left
                                    ? handoffOut.Events.LeftGrabbedKind
                                    : handoffOut.Events.RightGrabbedKind;

                                string tag = $"from={fromHand}({fromMode})->to={toHand}({toMode}), zone={zone}";
                                TestContext.WriteLine(
                                    $"[D4-EditMode] {tag}: HasBowHandedOff={handoffOut.Events.HasBowHandedOff}, " +
                                    $"toState={toVis.State}, fromState={fromVis.State}, " +
                                    $"HasDroppedBow={handoffOut.Events.HasDroppedBow}, MountedBowSlotId={handoffOut.Events.MountedBowSlotId}, " +
                                    $"ToggleOccupiedRejected={handoffOut.Events.HasToggleOccupiedMountRejected}, " +
                                    $"toGrab={toGrabKind}, fromGrab={fromGrabKind}");

                                Assert.IsTrue(handoffOut.Events.HasBowHandedOff, $"Expected handoff=1 ({tag})");
                                Assert.AreEqual(HandState.HoldingBow, toVis.State, $"Receiver must hold bow ({tag})");
                                Assert.AreEqual(
                                    fromMode == GripMode.Hold ? HandState.Empty : HandState.WaitingForNewPress,
                                    fromVis.State,
                                    $"Giver state mismatch ({tag})");
                                Assert.IsFalse(handoffOut.Events.HasDroppedBow, $"Drop must be 0 on handoff ({tag})");
                                Assert.AreEqual(-1, handoffOut.Events.MountedBowSlotId, $"Mount must be 0 on handoff ({tag})");
                                Assert.IsFalse(handoffOut.Events.HasToggleOccupiedMountRejected, $"Occupied reject must be 0 on handoff ({tag})");
                                Assert.AreEqual(GrabCandidateKind.OppositeBowGrip, toGrabKind, $"Receiver grab kind mismatch ({tag})");
                                Assert.AreEqual(GrabCandidateKind.None, fromGrabKind, $"Giver must not re-acquire ({tag})");

                                // Next frame: verify no spurious re-acquisition or drop, then verify normal release.
                                fromIn.GripValue = 0f;
                                if (toMode == GripMode.Toggle)
                                {
                                    // Releasing trigger after toggle handoff must keep bow in hand.
                                    toIn.GripValue = 0f;
                                    WeaponFrameOutput afterReleaseEdge = harness.StepByRole(fromHand, fromIn, toIn);
                                    Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(toHand), $"Toggle receiver must keep bow on release ({tag})");
                                    Assert.IsFalse(afterReleaseEdge.Events.HasDroppedBow, $"Toggle release edge must not drop ({tag})");
                                    Assert.AreEqual(-1, afterReleaseEdge.Events.MountedBowSlotId, $"Toggle release edge must not mount ({tag})");
                                    Assert.IsFalse(afterReleaseEdge.Events.HasBowHandedOff, $"No second handoff ({tag})");

                                    // Next NEW press performs normal Toggle release according to mount zone.
                                    toIn.GripValue = 0.85f;
                                    WeaponFrameOutput normalRelease = harness.StepByRole(fromHand, fromIn, toIn);
                                    AssertNormalRelease(normalRelease, toHand, GripMode.Toggle, zone, tag);
                                }
                                else
                                {
                                    // Hold receiver keeps bow while held, then releases normally when grip goes to 0.
                                    WeaponFrameOutput stillHeld = harness.StepByRole(fromHand, fromIn, toIn);
                                    Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(toHand), $"Hold receiver must keep bow while pressed ({tag})");
                                    Assert.IsFalse(stillHeld.Events.HasDroppedBow, $"Hold still pressed must not drop ({tag})");

                                    toIn.GripValue = 0f;
                                    WeaponFrameOutput normalRelease = harness.StepByRole(fromHand, fromIn, toIn);
                                    AssertNormalRelease(normalRelease, toHand, GripMode.Hold, zone, tag);
                                }
                            }
                            finally
                            {
                                harness.Dispose();
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void SimultaneousHandoff_RejectedCases_PreserveOriginalReleaseAndZeroHandoff()
        {
            HandSide[] giverHands = { HandSide.Left, HandSide.Right };
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };
            MountZoneCase[] mountZones = { MountZoneCase.Outside, MountZoneCase.EmptySlot, MountZoneCase.OccupiedSlot };

            foreach (HandSide fromHand in giverHands)
            {
                HandSide toHand = fromHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                foreach (GripMode fromMode in modes)
                {
                    foreach (GripMode toMode in modes)
                    {
                        foreach (MountZoneCase zone in mountZones)
                        {
                            GripMode leftMode = fromHand == HandSide.Left ? fromMode : toMode;
                            GripMode rightMode = fromHand == HandSide.Right ? fromMode : toMode;
                            WeaponTestHarness harness = new WeaponTestHarness(leftMode: leftMode, rightMode: rightMode);
                            try
                            {
                                Vector3 bowPos = new Vector3(0f, 1.3f, 0.3f);
                                List<GrabCandidate> fromCands = new List<GrabCandidate>
                                {
                                    new GrabCandidate(GrabCandidateKind.GroundBow, 1001, bowPos, true)
                                };
                                List<GrabCandidate> toCands = new List<GrabCandidate>();

                                HandFrameInput fromIn = HandFrameInput.CreateConnected(bowPos, Quaternion.identity, 0f, grabCandidates: fromCands);
                                HandFrameInput toIn = HandFrameInput.CreateConnected(bowPos + Vector3.right * 0.25f, Quaternion.identity, 0f, grabCandidates: toCands);
                                harness.StepByRole(fromHand, fromIn, toIn);

                                fromIn.GripValue = 0.85f;
                                harness.StepByRole(fromHand, fromIn, toIn);
                                fromCands.Clear();
                                if (fromMode == GripMode.Toggle)
                                {
                                    fromIn.GripValue = 0f;
                                    harness.StepByRole(fromHand, fromIn, toIn);
                                }

                                // Receiver out of 8cm handoff range -> handoff rejected, giver release runs normally.
                                ApplyMountFlags(ref fromIn, zone, slotId: 2);
                                ApplyMountFlags(ref toIn, zone, slotId: 2);
                                toCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1001, bowPos, isWithinRange: false));
                                fromIn.GripValue = fromMode == GripMode.Hold ? 0f : 0.85f;
                                toIn.GripValue = 0.85f;

                                WeaponFrameOutput rejected = harness.StepByRole(fromHand, fromIn, toIn);
                                toCands.Clear();

                                string tag = $"Reject-OutOfRange from={fromHand}({fromMode})->to={toHand}({toMode}), zone={zone}";
                                Assert.IsFalse(rejected.Events.HasBowHandedOff, $"Handoff must be 0 ({tag})");
                                Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(toHand), $"Receiver must stay Empty ({tag})");
                                AssertNormalRelease(rejected, fromHand, fromMode, zone, tag);
                            }
                            finally
                            {
                                harness.Dispose();
                            }
                        }
                    }
                }
            }
        }

        private static void ApplyMountFlags(ref HandFrameInput hand, MountZoneCase zone, int slotId)
        {
            hand.IsInEmptyMountSlot = zone == MountZoneCase.EmptySlot;
            hand.IsInOccupiedMountSlot = zone == MountZoneCase.OccupiedSlot;
            hand.MountSlotId = zone == MountZoneCase.Outside ? -1 : slotId;
        }

        private static void AssertNormalRelease(
            WeaponFrameOutput output,
            HandSide holderHand,
            GripMode holderMode,
            MountZoneCase zone,
            string tag)
        {
            HandVisualState holderVis = holderHand == HandSide.Left ? output.LeftHand : output.RightHand;
            if (zone == MountZoneCase.EmptySlot)
            {
                Assert.GreaterOrEqual(output.Events.MountedBowSlotId, 0, $"Expected mount in empty slot ({tag})");
                Assert.IsFalse(output.Events.HasDroppedBow, $"Must not drop in empty slot ({tag})");
                Assert.AreEqual(HandState.Empty, holderVis.State, $"Holder must be Empty after mount ({tag})");
            }
            else if (zone == MountZoneCase.OccupiedSlot && holderMode == GripMode.Toggle)
            {
                Assert.IsTrue(output.Events.HasToggleOccupiedMountRejected, $"Toggle in occupied slot must reject H22 ({tag})");
                Assert.IsFalse(output.Events.HasDroppedBow, $"Toggle in occupied slot must not drop ({tag})");
                Assert.AreEqual(-1, output.Events.MountedBowSlotId, $"Must not mount in occupied slot ({tag})");
                Assert.AreEqual(HandState.HoldingBow, holderVis.State, $"Toggle holder must keep bow ({tag})");
            }
            else
            {
                Assert.IsTrue(output.Events.HasDroppedBow, $"Expected drop ({tag})");
                Assert.AreEqual(-1, output.Events.MountedBowSlotId, $"Must not mount on drop ({tag})");
                Assert.AreEqual(HandState.Empty, holderVis.State, $"Holder must be Empty after drop ({tag})");
            }
        }
    }
}

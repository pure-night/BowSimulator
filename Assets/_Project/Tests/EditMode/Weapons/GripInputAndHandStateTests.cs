using System.Collections.Generic;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Weapons
{
    public sealed class GripInputAndHandStateTests
    {
        [Test]
        public void GripInput_RespectsPressReleaseHysteresisAndDeferredModeChange()
        {
            GripInputDetector detector = new GripInputDetector(GripMode.Hold);

            // Hysteresis band [0.40, 0.60]
            detector.Update(0.55f, false, 0.60f, 0.40f);
            Assert.IsFalse(detector.IsPressed);

            detector.Update(0.60f, false, 0.60f, 0.40f);
            Assert.IsTrue(detector.IsPressed);
            Assert.IsTrue(detector.IsGrabRequested());
            detector.LockModeForCurrentGrab();

            // Staying between 0.40 and 0.60 maintains pressed state
            detector.Update(0.45f, false, 0.60f, 0.40f);
            Assert.IsTrue(detector.IsPressed);
            Assert.IsFalse(detector.IsReleaseRequested());

            // Change mode to Toggle while still holding -> must stay Hold until released
            detector.SetConfiguredMode(GripMode.Toggle);
            Assert.AreEqual(GripMode.Hold, detector.ActiveMode);

            detector.Update(0.40f, false, 0.60f, 0.40f);
            Assert.IsFalse(detector.IsPressed);
            Assert.IsTrue(detector.IsReleaseRequested());
            detector.ClearLockedGrabMode();

            // Next grab uses Toggle
            Assert.AreEqual(GripMode.Toggle, detector.ActiveMode);
            detector.Update(0.75f, false, 0.60f, 0.40f);
            Assert.IsTrue(detector.IsGrabRequested());
            detector.LockModeForCurrentGrab();

            // Releasing button in Toggle does nothing
            detector.Update(0.10f, false, 0.60f, 0.40f);
            Assert.IsFalse(detector.IsReleaseRequested());

            // Second new press in Toggle releases
            detector.Update(0.75f, false, 0.60f, 0.40f);
            Assert.IsTrue(detector.IsReleaseRequested());
        }

        [Test]
        public void A2_All16HandNockSideGripCombinations_NockRetrieveRenockAndFire()
        {
            HandSide[] bowHands = { HandSide.Left, HandSide.Right };
            NockSide[] nockSides = { NockSide.Left, NockSide.Right };
            GripMode[] gripModes = { GripMode.Hold, GripMode.Toggle };

            int comboCount = 0;
            foreach (HandSide bowHand in bowHands)
            {
                foreach (NockSide side in nockSides)
                {
                    foreach (GripMode leftMode in gripModes)
                    {
                        foreach (GripMode rightMode in gripModes)
                        {
                            comboCount++;
                            HandSide stringHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                            GripMode stringMode = stringHand == HandSide.Left ? leftMode : rightMode;

                            WeaponTestHarness harness = new WeaponTestHarness(
                                leftMode: leftMode,
                                rightMode: rightMode);
                            try
                            {
                                Vector3 bowPos = Vector3.zero;
                                Quaternion bowRot = Quaternion.identity;
                                WeaponFrameOutput nockOut = harness.GrabBowAndNockArrow(
                                    bowHand,
                                    side,
                                    bowPos,
                                    bowRot,
                                    out HandFrameInput bowIn,
                                    out HandFrameInput strIn);

                                Assert.IsTrue(nockOut.Events.HasArrowNocked, $"Combo #{comboCount} failed to nock.");
                                Assert.AreEqual(side, nockOut.Weapon.NockSide, $"Combo #{comboCount} wrong nock side.");

                                // Retrieve arrow (move forward 8.5cm at < 5% draw)
                                Vector3 restingNock = bowPos + bowRot * harness.Profile.GetLocalRestingNockPosition();
                                strIn.Position = restingNock + Vector3.forward * 0.085f;
                                strIn.ArrowNockPosition = strIn.Position;
                                WeaponFrameOutput retrieveOut = harness.StepByRole(bowHand, bowIn, strIn);
                                Assert.IsTrue(retrieveOut.Events.HasArrowRetrieved, $"Combo #{comboCount} failed retrieve.");
                                Assert.AreEqual(HandState.HoldingArrow, harness.Session.GetHandState(stringHand));

                                // Wait 0.3s re-nock cooldown and re-nock
                                strIn.Position = restingNock;
                                strIn.ArrowNockPosition = restingNock;
                                WeaponFrameOutput renockOut = default;
                                for (int f = 0; f < 30; f++)
                                {
                                    renockOut = harness.StepByRole(bowHand, bowIn, strIn);
                                    if (renockOut.Events.HasArrowNocked)
                                    {
                                        break;
                                    }
                                }

                                Assert.IsTrue(renockOut.Events.HasArrowNocked, $"Combo #{comboCount} failed re-nock after cooldown.");
                                Assert.AreEqual(side, renockOut.Weapon.NockSide);

                                // Draw 50% and settle 0.2s alignment (N9-1 check on both sides)
                                float draw50 = 0.55f * 0.50f;
                                Vector3 drawPos = bowPos + bowRot * harness.Profile.GetLocalDrawnNockPosition(draw50);
                                strIn.Position = drawPos;
                                WeaponFrameOutput drawOut = default;
                                for (int f = 0; f < 20; f++)
                                {
                                    drawOut = harness.StepByRole(bowHand, bowIn, strIn);
                                }

                                Assert.AreEqual(HandState.Drawing, harness.Session.GetHandState(stringHand));
                                Assert.LessOrEqual(Vector3.Distance(drawOut.Weapon.NockPosition, drawPos), 0.001f);
                                Assert.LessOrEqual(Vector3.Distance(drawOut.Weapon.GripPosition, bowPos), 0.001f);

                                // Release according to string hand grip mode -> fires immediately
                                strIn.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(stringMode);
                                WeaponFrameOutput fireOut = harness.StepByRole(bowHand, bowIn, strIn);
                                Assert.IsTrue(fireOut.Shot.HasShot, $"Combo #{comboCount} failed to fire.");
                                Assert.AreEqual(24.0f, fireOut.Shot.InitialSpeedMetersPerSecond, 0.1f);
                                Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(stringHand));
                            }
                            finally
                            {
                                harness.Dispose();
                            }
                        }
                    }
                }
            }

            Assert.AreEqual(16, comboCount);
        }

        [Test]
        public void A3_BowHandoff_TenRoundTripsPreservePerHandGripModesAndEnforceEmptyReceiver()
        {
            WeaponTestHarness harness = new WeaponTestHarness(
                leftMode: GripMode.Toggle,
                rightMode: GripMode.Hold);
            try
            {
                Vector3 pos = Vector3.zero;
                Quaternion rot = Quaternion.identity;
                List<GrabCandidate> leftCands = new List<GrabCandidate>();
                List<GrabCandidate> rightCands = new List<GrabCandidate>();

                HandFrameInput left = HandFrameInput.CreateConnected(pos, rot, 0f, grabCandidates: leftCands);
                HandFrameInput right = HandFrameInput.CreateConnected(pos, rot, 0f, grabCandidates: rightCands);
                harness.Step(left, right);

                // Left (Toggle) grabs ground bow
                leftCands.Add(new GrabCandidate(GrabCandidateKind.GroundBow, 1, pos, true));
                left.GripValue = 0.85f;
                harness.Step(left, right);
                leftCands.Clear();
                Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));
                Assert.AreEqual(GripMode.Toggle, harness.Session.GetActiveGripMode(HandSide.Left));

                // Release Left trigger (Toggle stays holding!)
                left.GripValue = 0f;
                harness.Step(left, right);
                Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));

                // Non-empty receiver check: Right grabs an arrow first, cannot receive bow!
                rightCands.Add(new GrabCandidate(GrabCandidateKind.DroppedArrow, 2, pos, true));
                right.GripValue = 0.85f;
                harness.Step(left, right);
                rightCands.Clear();
                Assert.AreEqual(HandState.HoldingArrow, harness.Session.GetHandState(HandSide.Right));

                // Drop arrow from Right (Hold)
                right.GripValue = 0f;
                harness.Step(left, right);
                Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Right));

                // 10 full round-trips (Left -> Right -> Left)
                for (int trip = 0; trip < 10; trip++)
                {
                    // Transfer Left -> Right (Hold)
                    rightCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                    right.GripValue = 0.85f;
                    WeaponFrameOutput toRight = harness.Step(left, right);
                    rightCands.Clear();

                    Assert.IsTrue(toRight.Events.HasBowHandedOff, $"Trip {trip} L->R failed.");
                    Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Right));
                    Assert.AreEqual(GripMode.Hold, harness.Session.GetActiveGripMode(HandSide.Right));
                    Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Left));

                    // Transfer Right -> Left (Toggle) while Right STILL holds button -> Right becomes WaitingForNewPress!
                    leftCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                    left.GripValue = 0.85f;
                    WeaponFrameOutput toLeft = harness.Step(left, right);
                    leftCands.Clear();

                    Assert.IsTrue(toLeft.Events.HasBowHandedOff, $"Trip {trip} R->L failed.");
                    Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));
                    Assert.AreEqual(GripMode.Toggle, harness.Session.GetActiveGripMode(HandSide.Left));
                    Assert.AreEqual(HandState.WaitingForNewPress, harness.Session.GetHandState(HandSide.Right));

                    // Release both triggers: Left (Toggle) keeps holding bow, Right (Hold) clears WaitingForNewPress -> Empty
                    left.GripValue = 0f;
                    right.GripValue = 0f;
                    harness.Step(left, right);
                    Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));
                    Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Right));
                }
            }
            finally
            {
                harness.Dispose();
            }
        }

        [Test]
        public void SimultaneousHandoffAndOriginalRelease_KeepsBowWithoutDropping()
        {
            WeaponTestHarness harness = new WeaponTestHarness(leftMode: GripMode.Hold, rightMode: GripMode.Hold);
            try
            {
                Vector3 pos = Vector3.zero;
                List<GrabCandidate> leftCands = new List<GrabCandidate>();
                List<GrabCandidate> rightCands = new List<GrabCandidate>();

                HandFrameInput left = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: leftCands);
                HandFrameInput right = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: rightCands);
                harness.Step(left, right);

                leftCands.Add(new GrabCandidate(GrabCandidateKind.GroundBow, 1, pos, true));
                left.GripValue = 0.85f;
                harness.Step(left, right);
                leftCands.Clear();

                // Same frame: Left releases AND Right grabs bow grip -> handoff wins!
                left.GripValue = 0f;
                rightCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                right.GripValue = 0.85f;
                WeaponFrameOutput output = harness.Step(left, right);

                Assert.IsTrue(output.Events.HasBowHandedOff);
                Assert.IsFalse(output.Events.HasDroppedBow);
                Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Right));
            }
            finally
            {
                harness.Dispose();
            }
        }

        [Test]
        public void OccupiedMountSlot_HoldDropsNaturally_ToggleRejectsAndKeepsItem()
        {
            WeaponTestHarness harness = new WeaponTestHarness(leftMode: GripMode.Hold, rightMode: GripMode.Toggle);
            try
            {
                Vector3 pos = Vector3.zero;
                List<GrabCandidate> leftCands = new List<GrabCandidate>();
                List<GrabCandidate> rightCands = new List<GrabCandidate>();

                HandFrameInput left = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: leftCands);
                HandFrameInput right = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: rightCands);
                harness.Step(left, right);

                // Left (Hold) grabs bow, Right (Toggle) grabs quiver
                leftCands.Add(new GrabCandidate(GrabCandidateKind.GroundBow, 1, pos, true));
                rightCands.Add(new GrabCandidate(GrabCandidateKind.GroundQuiver, 2, pos, true));
                left.GripValue = 0.85f;
                right.GripValue = 0.85f;
                harness.Step(left, right);
                leftCands.Clear();
                rightCands.Clear();

                // Release Toggle button first
                right.GripValue = 0f;
                harness.Step(left, right);

                // Both inside occupied mount slot: Left (Hold) releases -> drops; Right (Toggle) presses -> rejected!
                left.IsInOccupiedMountSlot = true;
                right.IsInOccupiedMountSlot = true;
                left.GripValue = 0f;
                right.GripValue = 0.85f;
                WeaponFrameOutput output = harness.Step(left, right);

                Assert.IsTrue(output.Events.HasDroppedBow);
                Assert.AreEqual(-1, output.Events.MountedBowSlotId);
                Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Left));

                Assert.IsTrue(output.Events.HasToggleOccupiedMountRejected);
                Assert.IsFalse(output.Events.HasDroppedQuiver);
                Assert.AreEqual(HandState.HoldingQuiver, harness.Session.GetHandState(HandSide.Right));
            }
            finally
            {
                harness.Dispose();
            }
        }

        [Test]
        public void SimultaneousBothHandsGrabSameObject_RightWinsWithin1mmTieAndLoserWaits()
        {
            WeaponTestHarness harness = new WeaponTestHarness();
            try
            {
                Vector3 objPos = Vector3.zero;
                List<GrabCandidate> cands = new List<GrabCandidate>
                {
                    new GrabCandidate(GrabCandidateKind.GroundBow, 77, objPos, true)
                };

                HandFrameInput left = HandFrameInput.CreateConnected(objPos, Quaternion.identity, 0f, grabCandidates: cands);
                HandFrameInput right = HandFrameInput.CreateConnected(objPos + new Vector3(0.0005f, 0f, 0f), Quaternion.identity, 0f, grabCandidates: cands);
                harness.Step(left, right);

                left.GripValue = 0.85f;
                right.GripValue = 0.85f;
                harness.Step(left, right);

                Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Right));
                Assert.AreEqual(HandState.WaitingForNewPress, harness.Session.GetHandState(HandSide.Left));
            }
            finally
            {
                harness.Dispose();
            }
        }

        [Test]
        public void SimultaneousArrowNockAndTeleportStart_PrioritizesNockAndRejectsTeleport()
        {
            WeaponTestHarness harness = new WeaponTestHarness();
            try
            {
                Vector3 bowPos = Vector3.zero;
                Quaternion bowRot = Quaternion.identity;
                Vector3 restingNock = bowPos + bowRot * harness.Profile.GetLocalRestingNockPosition();
                Vector3 arrowStart = restingNock + Vector3.right * 0.20f;

                List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) };
                List<GrabCandidate> rCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 2, arrowStart, true) };

                HandFrameInput left = HandFrameInput.CreateConnected(bowPos, bowRot, 0f, grabCandidates: lCands);
                HandFrameInput right = HandFrameInput.CreateConnected(arrowStart, bowRot, 0f, grabCandidates: rCands);
                harness.Step(left, right);

                left.GripValue = 0.85f;
                right.GripValue = 0.85f;
                harness.Step(left, right);
                lCands.Clear();
                rCands.Clear();

                // Same frame: arrow reaches nock position AND teleport start is requested -> nock wins, teleport rejected!
                right.Position = restingNock;
                right.HasExplicitArrowPose = true;
                right.ArrowNockPosition = restingNock;
                right.ArrowForward = Vector3.forward;
                right.IsTeleportStartRequested = true;
                right.IsTeleportAiming = true;

                WeaponFrameOutput output = harness.Step(left, right);
                Assert.IsTrue(output.Events.HasArrowNocked);
                Assert.IsTrue(output.Events.HasTeleportRejected);
                Assert.IsTrue(output.Weapon.HasArrowNocked);
                Assert.IsFalse(harness.Session.CanStartTeleport);
            }
            finally
            {
                harness.Dispose();
            }
        }
    }
}

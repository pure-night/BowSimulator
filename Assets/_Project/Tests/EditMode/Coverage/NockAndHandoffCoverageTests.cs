using System.Collections.Generic;
using BowSimulator.Tests.EditMode.Weapons;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Coverage
{
    public sealed class NockAndHandoffCoverageTests
    {
        [Test]
        public void A2_CenterPlaneDeadzone_0Point5cm_SelectsBowHandSideAndUsesArrowMidpoint()
        {
            HandSide[] bowHands = { HandSide.Left, HandSide.Right };
            Quaternion[] bowRotations =
            {
                Quaternion.identity,
                Quaternion.Euler(15f, -35f, 20f)
            };

            foreach (HandSide bowHand in bowHands)
            {
                NockSide expectedBowHandSide = bowHand == HandSide.Left ? NockSide.Left : NockSide.Right;
                foreach (Quaternion bowRot in bowRotations)
                {
                    WeaponTestHarness harness = new WeaponTestHarness();
                    try
                    {
                        float deadzone = harness.Config.NockCenterPlaneDeadzoneMeters;
                        float insideOffset = deadzone - 0.0001f;
                        float outsideOffset = deadzone + 0.0001f;

                        // Within <= 0.5cm on center, bow-hand side, and opposite side -> always matches bow hand side (§3.2).
                        float[] deadzoneOffsets = { 0f, -insideOffset, insideOffset, -deadzone, deadzone };
                        foreach (float offset in deadzoneOffsets)
                        {
                            harness.Session.ResetSession();
                            WeaponFrameOutput nocked = GrabBowAndNockAtCustomPose(
                                harness,
                                bowHand,
                                new Vector3(0.2f, 1.3f, 0.1f),
                                bowRot,
                                bowRot * (Vector3.right * offset),
                                bowRot * Vector3.forward,
                                out _,
                                out _);

                            Assert.IsTrue(nocked.Events.HasArrowNocked, $"Failed to nock at center offset {offset:F4}m.");
                            Assert.AreEqual(
                                expectedBowHandSide,
                                nocked.Weapon.NockSide,
                                $"Midpoint within 0.5cm ({offset:F4}m) must follow bow hand {bowHand}.");
                        }

                        // Beyond 0.5cm -> strictly follows arrow midpoint side regardless of bow hand.
                        harness.Session.ResetSession();
                        WeaponFrameOutput leftOutside = GrabBowAndNockAtCustomPose(
                            harness,
                            bowHand,
                            Vector3.zero,
                            bowRot,
                            bowRot * (Vector3.right * -outsideOffset),
                            bowRot * Vector3.forward,
                            out _,
                            out _);
                        Assert.IsTrue(leftOutside.Events.HasArrowNocked);
                        Assert.AreEqual(NockSide.Left, leftOutside.Weapon.NockSide);

                        harness.Session.ResetSession();
                        WeaponFrameOutput rightOutside = GrabBowAndNockAtCustomPose(
                            harness,
                            bowHand,
                            Vector3.zero,
                            bowRot,
                            bowRot * (Vector3.right * outsideOffset),
                            bowRot * Vector3.forward,
                            out _,
                            out _);
                        Assert.IsTrue(rightOutside.Events.HasArrowNocked);
                        Assert.AreEqual(NockSide.Right, rightOutside.Weapon.NockSide);

                        // Nock is on left (-1.5cm), but 10-degree yaw places arrow midpoint (+6.3cm) on right -> NockSide.Right!
                        harness.Session.ResetSession();
                        Vector3 tiltedRightForward = bowRot * (Quaternion.Euler(0f, 10f, 0f) * Vector3.forward);
                        WeaponFrameOutput midpointDriven = GrabBowAndNockAtCustomPose(
                            harness,
                            bowHand,
                            Vector3.zero,
                            bowRot,
                            bowRot * (Vector3.right * -0.015f),
                            tiltedRightForward,
                            out HandFrameInput bowIn,
                            out HandFrameInput strIn);
                        Assert.IsTrue(midpointDriven.Events.HasArrowNocked);
                        Assert.AreEqual(NockSide.Right, midpointDriven.Weapon.NockSide);

                        // Side stays locked during draw even when moving string hand across center, and updates after retrieve + re-nock.
                        strIn.Position = bowRot * harness.Profile.GetLocalDrawnNockPosition(0.30f) + bowRot * (Vector3.left * 0.12f);
                        for (int f = 0; f < 20; f++)
                        {
                            WeaponFrameOutput drawOut = harness.StepByRole(bowHand, bowIn, strIn);
                            Assert.AreEqual(NockSide.Right, drawOut.Weapon.NockSide);
                        }

                        // Return to rest (<5%), settle re-arm within 6cm, retrieve, wait cooldown, then re-nock on Left side.
                        Vector3 restingNock = bowRot * harness.Profile.GetLocalRestingNockPosition();
                        strIn.Position = restingNock;
                        for (int f = 0; f < 25; f++)
                        {
                            harness.StepByRole(bowHand, bowIn, strIn);
                        }

                        strIn.Position = restingNock + bowRot * (Vector3.forward * (harness.Config.RetrieveForwardMeters + 0.005f));
                        strIn.ArrowNockPosition = strIn.Position;
                        WeaponFrameOutput retrieved = harness.StepByRole(bowHand, bowIn, strIn);
                        Assert.IsTrue(retrieved.Events.HasArrowRetrieved);

                        strIn.Position = restingNock + bowRot * (Vector3.left * 0.02f);
                        strIn.ArrowNockPosition = strIn.Position;
                        strIn.ArrowForward = bowRot * Vector3.forward;
                        harness.StepByRole(bowHand, bowIn, strIn, dt: harness.Config.RetrieveRenockCooldownSeconds - 0.01f);
                        WeaponFrameOutput renockedLeft = harness.StepByRole(bowHand, bowIn, strIn, dt: 0.011f);
                        Assert.IsTrue(renockedLeft.Events.HasArrowNocked);
                        Assert.AreEqual(NockSide.Left, renockedLeft.Weapon.NockSide);
                    }
                    finally
                    {
                        harness.Dispose();
                    }
                }
            }
        }

        [Test]
        public void A2_RetrieveRenockCooldown_BlocksInside0Point3sAndAutoRenocksWhenExpired()
        {
            HandSide[] bowHands = { HandSide.Left, HandSide.Right };
            GripMode[] gripModes = { GripMode.Hold, GripMode.Toggle };

            foreach (HandSide bowHand in bowHands)
            {
                HandSide strHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                foreach (GripMode mode in gripModes)
                {
                    WeaponTestHarness harness = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                    try
                    {
                        float cooldown = harness.Config.RetrieveRenockCooldownSeconds;
                        Vector3 bowPos = Vector3.zero;
                        Quaternion bowRot = Quaternion.identity;
                        harness.GrabBowAndNockArrow(
                            bowHand,
                            NockSide.Left,
                            bowPos,
                            bowRot,
                            out HandFrameInput bowIn,
                            out HandFrameInput strIn);

                        Vector3 restingNock = bowPos + bowRot * harness.Profile.GetLocalRestingNockPosition();

                        // Trigger retrieve by pulling forward >= RetrieveForwardMeters.
                        strIn.Position = restingNock + Vector3.forward * (harness.Config.RetrieveForwardMeters + 0.005f);
                        strIn.ArrowNockPosition = strIn.Position;
                        WeaponFrameOutput retOut = harness.StepByRole(bowHand, bowIn, strIn);
                        Assert.IsTrue(retOut.Events.HasArrowRetrieved);
                        Assert.AreEqual(HandState.HoldingArrow, harness.Session.GetHandState(strHand));

                        // Immediately place arrow back inside 4cm nock radius -> must remain blocked throughout cooldown.
                        strIn.Position = restingNock;
                        strIn.ArrowNockPosition = restingNock;
                        strIn.ArrowForward = Vector3.forward;

                        float dt80 = WeaponTestHarness.DefaultDeltaTime;
                        int blockedSteps = Mathf.FloorToInt((cooldown - 0.001f) / dt80);
                        for (int step = 0; step < blockedSteps; step++)
                        {
                            WeaponFrameOutput blocked = harness.StepByRole(bowHand, bowIn, strIn, dt: dt80);
                            Assert.IsFalse(
                                blocked.Events.HasArrowNocked,
                                $"Re-nocked too early at {(step + 1) * dt80:F4}s (< {cooldown:F2}s).");
                            Assert.AreEqual(HandState.HoldingArrow, harness.Session.GetHandState(strHand));
                        }

                        // Cross exact cooldown boundary -> auto re-nocks without new input (§3.3).
                        float remainingToBoundary = cooldown - blockedSteps * dt80;
                        WeaponFrameOutput renockOut = harness.StepByRole(
                            bowHand,
                            bowIn,
                            strIn,
                            dt: remainingToBoundary + 0.001f);
                        Assert.IsTrue(renockOut.Events.HasArrowNocked, "Expected auto re-nock once 0.3s cooldown expires.");
                        Assert.AreEqual(HandState.ArrowNocked, harness.Session.GetHandState(strHand));
                    }
                    finally
                    {
                        harness.Dispose();
                    }
                }
            }
        }

        [Test]
        public void A3_BowHandoffRejection_RejectsNonEmptyReceiversAndLoadedBow()
        {
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };

            foreach (GripMode mode in modes)
            {
                // 1. Non-empty receiver holding Arrow, Quiver, or EmbeddedArrow cannot receive bow (both normal and simultaneous bow release).
                GrabCandidateKind[] blockerKinds =
                {
                    GrabCandidateKind.DroppedArrow,
                    GrabCandidateKind.GroundQuiver,
                    GrabCandidateKind.EmbeddedArrow
                };
                HandState[] expectedReceiverStates =
                {
                    HandState.HoldingArrow,
                    HandState.HoldingQuiver,
                    HandState.HoldingEmbeddedArrow
                };

                for (int k = 0; k < blockerKinds.Length; k++)
                {
                    WeaponTestHarness harness = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                    try
                    {
                        Vector3 pos = Vector3.zero;
                        List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, pos, true) };
                        List<GrabCandidate> rCands = new List<GrabCandidate> { new GrabCandidate(blockerKinds[k], 2, pos, true) };
                        HandFrameInput left = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: lCands);
                        HandFrameInput right = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: rCands);
                        harness.Step(left, right);

                        left.GripValue = 0.85f;
                        right.GripValue = 0.85f;
                        harness.Step(left, right);
                        lCands.Clear();
                        rCands.Clear();

                        Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));
                        Assert.AreEqual(expectedReceiverStates[k], harness.Session.GetHandState(HandSide.Right));

                        if (mode == GripMode.Toggle)
                        {
                            left.GripValue = 0f;
                            right.GripValue = 0f;
                            harness.Step(left, right);
                        }

                        // Attempt handoff while receiver holds blocker item (Toggle press releases blocker in Stage 5, consumes new press, must NOT grab bow in Stage 6).
                        rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                        right.GripValue = 0.85f;
                        WeaponFrameOutput attempt = harness.Step(left, right);
                        rCands.Clear();

                        Assert.IsFalse(attempt.Events.HasBowHandedOff, $"Handoff must be rejected when receiver holds {blockerKinds[k]} ({mode}).");
                        Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));
                        Assert.AreNotEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Right));
                    }
                    finally
                    {
                        harness.Dispose();
                    }
                }

                // 2. Receiver holding empty string (HoldingString) cannot receive bow; simultaneous bow release triggers H6 drop instead of handoff.
                WeaponTestHarness stringHarness = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                try
                {
                    Vector3 pos = Vector3.zero;
                    Vector3 restNock = stringHarness.Profile.GetLocalRestingNockPosition();
                    List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, pos, true) };
                    List<GrabCandidate> rCands = new List<GrabCandidate>();
                    HandFrameInput left = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: lCands);
                    HandFrameInput right = HandFrameInput.CreateConnected(restNock, Quaternion.identity, 0f, grabCandidates: rCands);
                    stringHarness.Step(left, right);

                    left.GripValue = 0.85f;
                    stringHarness.Step(left, right);
                    lCands.Clear();
                    if (mode == GripMode.Toggle)
                    {
                        left.GripValue = 0f;
                        stringHarness.Step(left, right);
                    }

                    rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowString, 2, restNock, true));
                    right.GripValue = 0.85f;
                    stringHarness.Step(left, right);
                    rCands.Clear();
                    Assert.AreEqual(HandState.HoldingString, stringHarness.Session.GetHandState(HandSide.Right));

                    if (mode == GripMode.Toggle)
                    {
                        right.GripValue = 0f;
                        stringHarness.Step(left, right);
                    }

                    // Simultaneous bow release + OppositeBowGrip candidate on string hand -> H6 bow drop, NO handoff!
                    right.Position = pos;
                    rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                    left.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(mode);
                    WeaponFrameOutput h6Out = stringHarness.Step(left, right);
                    rCands.Clear();

                    Assert.IsFalse(h6Out.Events.HasBowHandedOff);
                    Assert.IsTrue(h6Out.Events.HasDroppedBow);
                    Assert.IsTrue(h6Out.Events.HasStringReleasedEmpty);
                    Assert.AreNotEqual(HandState.HoldingBow, stringHarness.Session.GetHandState(HandSide.Right));
                }
                finally
                {
                    stringHarness.Dispose();
                }

                // 3. Loaded bow (ArrowNocked and Drawing) rejects handoff even on simultaneous bow release (H7 drops bow & arrow).
                bool[] testDrawing = { false, true };
                foreach (bool isDrawing in testDrawing)
                {
                    WeaponTestHarness loadedHarness = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                    try
                    {
                        Vector3 bowPos = Vector3.zero;
                        loadedHarness.GrabBowAndNockArrow(
                            HandSide.Left,
                            NockSide.Left,
                            bowPos,
                            Quaternion.identity,
                            out HandFrameInput bowIn,
                            out HandFrameInput strIn);

                        if (isDrawing)
                        {
                            strIn.Position = loadedHarness.Profile.GetLocalDrawnNockPosition(0.30f);
                            for (int f = 0; f < 20; f++)
                            {
                                loadedHarness.StepByRole(HandSide.Left, bowIn, strIn);
                            }

                            Assert.AreEqual(HandState.Drawing, loadedHarness.Session.GetHandState(HandSide.Right));
                        }

                        List<GrabCandidate> rCands = new List<GrabCandidate>
                        {
                            new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, bowPos, true)
                        };
                        strIn.GrabCandidates = rCands;

                        // Normal frame with OppositeBowGrip candidate -> no handoff.
                        WeaponFrameOutput stayLoaded = loadedHarness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.IsFalse(stayLoaded.Events.HasBowHandedOff);
                        Assert.AreEqual(HandState.HoldingBow, loadedHarness.Session.GetHandState(HandSide.Left));

                        // Bow hand releases while arrow is loaded -> H7 drop, zero fires, zero handoff!
                        bowIn.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(mode);
                        WeaponFrameOutput h7Out = loadedHarness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.IsFalse(h7Out.Shot.HasShot);
                        Assert.IsFalse(h7Out.Events.HasBowHandedOff);
                        Assert.IsTrue(h7Out.Events.HasDroppedBow);
                        Assert.IsTrue(h7Out.Events.HasDroppedArrow);
                        Assert.AreNotEqual(HandState.HoldingBow, loadedHarness.Session.GetHandState(HandSide.Right));
                    }
                    finally
                    {
                        loadedHarness.Dispose();
                    }
                }
            }

            // 4. WaitingForNewPress receiver (after forced empty from handoff) cannot take bow back until button is released and pressed again.
            WeaponTestHarness waitHarness = new WeaponTestHarness(leftMode: GripMode.Hold, rightMode: GripMode.Hold);
            try
            {
                Vector3 pos = Vector3.zero;
                List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, pos, true) };
                List<GrabCandidate> rCands = new List<GrabCandidate>();
                HandFrameInput left = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: lCands);
                HandFrameInput right = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: rCands);
                waitHarness.Step(left, right);

                left.GripValue = 0.85f;
                waitHarness.Step(left, right);
                lCands.Clear();

                // Right takes bow -> Left still pressing Hold becomes WaitingForNewPress.
                rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                right.GripValue = 0.85f;
                WeaponFrameOutput toRight = waitHarness.Step(left, right);
                rCands.Clear();
                Assert.IsTrue(toRight.Events.HasBowHandedOff);
                Assert.AreEqual(HandState.WaitingForNewPress, waitHarness.Session.GetHandState(HandSide.Left));

                // Left keeps button pressed and offers OppositeBowGrip -> rejected!
                lCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                WeaponFrameOutput rejectedWhileWaiting = waitHarness.Step(left, right);
                Assert.IsFalse(rejectedWhileWaiting.Events.HasBowHandedOff);
                Assert.AreEqual(HandState.HoldingBow, waitHarness.Session.GetHandState(HandSide.Right));
                Assert.AreEqual(HandState.WaitingForNewPress, waitHarness.Session.GetHandState(HandSide.Left));
            }
            finally
            {
                waitHarness.Dispose();
            }

            // 5. Selector unit verification: allowBowHandoff=false filters out OppositeBowGrip (§2.4).
            BowInteractionConfig config = BowInteractionConfig.CreateDefault();
            try
            {
                List<GrabCandidate> candidates = new List<GrabCandidate>
                {
                    new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, Vector3.zero, true)
                };
                bool isSelected = GrabTargetSelector.TrySelectBestCandidate(
                    Vector3.zero,
                    candidates,
                    allowBowHandoff: false,
                    allowStringGrab: false,
                    allowWornQuiverRemove: false,
                    config,
                    out _,
                    out _);
                Assert.IsFalse(isSelected);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        private static WeaponFrameOutput GrabBowAndNockAtCustomPose(
            WeaponTestHarness harness,
            HandSide bowHand,
            Vector3 bowPos,
            Quaternion bowRot,
            Vector3 worldOffsetFromRestingNock,
            Vector3 arrowForward,
            out HandFrameInput bowIn,
            out HandFrameInput strIn)
        {
            HandSide strHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
            Vector3 restingNock = bowPos + bowRot * harness.Profile.GetLocalRestingNockPosition();
            Vector3 arrowStartPos = restingNock + bowRot * (Vector3.right * 0.25f);

            List<GrabCandidate> bowCands = new List<GrabCandidate>
            {
                new GrabCandidate(GrabCandidateKind.GroundBow, 10, bowPos, true)
            };
            List<GrabCandidate> strCands = new List<GrabCandidate>
            {
                new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 20, arrowStartPos, true)
            };

            bowIn = HandFrameInput.CreateConnected(bowPos, bowRot, 0f, grabCandidates: bowCands);
            strIn = HandFrameInput.CreateConnected(arrowStartPos, bowRot, 0f, grabCandidates: strCands);
            harness.StepByRole(bowHand, bowIn, strIn);

            bowIn.GripValue = 0.85f;
            strIn.GripValue = 0.85f;
            harness.StepByRole(bowHand, bowIn, strIn);
            bowCands.Clear();
            strCands.Clear();

            if (harness.Session.GetConfiguredGripMode(bowHand) == GripMode.Toggle)
            {
                bowIn.GripValue = 0f;
            }

            if (harness.Session.GetConfiguredGripMode(strHand) == GripMode.Toggle)
            {
                strIn.GripValue = 0f;
            }

            Vector3 targetNock = restingNock + worldOffsetFromRestingNock;
            strIn.Position = targetNock;
            strIn.HasExplicitArrowPose = true;
            strIn.ArrowNockPosition = targetNock;
            strIn.ArrowForward = arrowForward.normalized;
            return harness.StepByRole(bowHand, bowIn, strIn);
        }
    }
}

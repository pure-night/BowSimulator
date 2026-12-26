using System.Collections.Generic;
using BowSimulator.Tests.EditMode.Weapons;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Coverage
{
    public sealed class SafetyLockAndOcclusionCoverageTests
    {
        [Test]
        public void S1_HeadsetNotWornAndHeadsetTrackingInvalid_LockAllStatesWithZeroFiresAndFreezeUnloadedHands()
        {
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };
            int[] weaponStates = { 0, 1, 2 }; // 0=bow only, 1=nocked(<5%), 2=drawing(50%)
            bool[] testTrackingInvalidInsteadOfNotWorn = { false, true };

            foreach (bool isTrackingInvalidCase in testTrackingInvalidInsteadOfNotWorn)
            {
                foreach (GripMode mode in modes)
                {
                    foreach (int wState in weaponStates)
                    {
                        WeaponTestHarness harness = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                        try
                        {
                            Vector3 bowPos = new Vector3(0f, 1.35f, 0f);
                            HandFrameInput bowIn;
                            HandFrameInput strIn;

                            if (wState == 0)
                            {
                                List<GrabCandidate> lCands = new List<GrabCandidate>
                                {
                                    new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true)
                                };
                                bowIn = HandFrameInput.CreateConnected(bowPos, Quaternion.identity, 0f, grabCandidates: lCands);
                                strIn = HandFrameInput.CreateConnected(bowPos + Vector3.right * 0.25f, Quaternion.identity, 0f);
                                harness.Step(bowIn, strIn);
                                bowIn.GripValue = 0.85f;
                                harness.Step(bowIn, strIn);
                                lCands.Clear();
                                if (mode == GripMode.Toggle)
                                {
                                    bowIn.GripValue = 0f;
                                    harness.Step(bowIn, strIn);
                                }
                            }
                            else
                            {
                                harness.GrabBowAndNockArrow(
                                    HandSide.Left,
                                    NockSide.Left,
                                    bowPos,
                                    Quaternion.identity,
                                    out bowIn,
                                    out strIn);
                                if (wState == 2)
                                {
                                    strIn.Position = bowPos + harness.Profile.GetLocalDrawnNockPosition(0.30f);
                                    for (int f = 0; f < 20; f++)
                                    {
                                        harness.StepByRole(HandSide.Left, bowIn, strIn);
                                    }
                                }
                            }

                            bool isHeadsetWorn = isTrackingInvalidCase;
                            bool isHeadsetTrackingValid = !isTrackingInvalidCase;

                            if (wState == 0)
                            {
                                // Unloaded hands freeze at last pose while headset is removed or loses tracking (§6.5).
                                bowIn.Position = bowPos + new Vector3(0.40f, 0f, 0f);
                                WeaponFrameOutput frozenOut = harness.StepByRole(
                                    HandSide.Left,
                                    bowIn,
                                    strIn,
                                    isHeadsetWorn: isHeadsetWorn,
                                    isHeadsetTrackingValid: isHeadsetTrackingValid);

                                Assert.IsTrue(frozenOut.LeftHand.IsLocked);
                                Assert.IsTrue(frozenOut.RightHand.IsLocked);
                                Assert.IsTrue(frozenOut.Events.ShouldPauseLocomotion);
                                Assert.LessOrEqual(Vector3.Distance(frozenOut.LeftHand.VirtualPosition, bowPos), 0.001f);
                                Assert.IsFalse(frozenOut.Shot.HasShot);
                            }
                            else
                            {
                                // Simultaneous headset lock + release -> zero fires, immediate cancel (§2.1, §6.5, §6.6).
                                strIn.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(mode);
                                WeaponFrameOutput lockedOut = harness.StepByRole(
                                    HandSide.Left,
                                    bowIn,
                                    strIn,
                                    isHeadsetWorn: isHeadsetWorn,
                                    isHeadsetTrackingValid: isHeadsetTrackingValid);

                                Assert.IsFalse(lockedOut.Shot.HasShot, $"Accidental fire on headset lock (invalidTrack={isTrackingInvalidCase}, mode={mode}, wState={wState}).");
                                Assert.IsTrue(lockedOut.Events.HasAimCancelled);
                                Assert.IsTrue(lockedOut.Events.HasDroppedArrow);
                                Assert.IsTrue(lockedOut.Events.ShouldPauseLocomotion);
                            }
                        }
                        finally
                        {
                            harness.Dispose();
                        }
                    }
                }
            }

            // Overlapping causes (headset removed + tracking invalid): clearing only one keeps lock; clearing both allows 0.2s unlock (§6.5).
            WeaponTestHarness overlapHarness = new WeaponTestHarness();
            try
            {
                Vector3 bowPos = Vector3.zero;
                overlapHarness.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    bowPos,
                    Quaternion.identity,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn);
                strIn.Position = overlapHarness.Profile.GetLocalDrawnNockPosition(0.35f);
                for (int f = 0; f < 20; f++)
                {
                    overlapHarness.StepByRole(HandSide.Left, bowIn, strIn);
                }

                WeaponFrameOutput bothActive = overlapHarness.StepByRole(
                    HandSide.Left,
                    bowIn,
                    strIn,
                    isHeadsetWorn: false,
                    isHeadsetTrackingValid: false);
                Assert.IsTrue(bothActive.Weapon.IsSafetyLocked);
                Assert.AreEqual(SafetyLockCause.HeadsetOrSystem, bothActive.Weapon.ActiveLockCauses);

                // Headset worn again, but tracking still invalid -> stays locked even after 0.3s
                for (int f = 0; f < 24; f++)
                {
                    WeaponFrameOutput partialClear = overlapHarness.StepByRole(
                        HandSide.Left,
                        bowIn,
                        strIn,
                        isHeadsetWorn: true,
                        isHeadsetTrackingValid: false);
                    Assert.IsTrue(partialClear.Weapon.IsSafetyLocked);
                }

                // Both restored -> unlocks after 0.2s within 10cm
                WeaponFrameOutput unlocked = default;
                for (int f = 0; f < 16; f++)
                {
                    unlocked = overlapHarness.StepByRole(
                        HandSide.Left,
                        bowIn,
                        strIn,
                        isHeadsetWorn: true,
                        isHeadsetTrackingValid: true);
                }

                Assert.IsFalse(unlocked.Weapon.IsSafetyLocked);
            }
            finally
            {
                overlapHarness.Dispose();
            }
        }

        [Test]
        public void S1_HoldingEmptyString_AllLockCauses_ReleasesIn0Point4sAndSetsWaitingForNewPressWithoutWeaponLock()
        {
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };
            // 0=Menu, 1=HeadsetNotWorn, 2=HeadsetTrackingInvalid, 3=SystemOverlay, 4=StringHandDisconnect, 5=BowHandDisconnect
            int[] lockCauses = { 0, 1, 2, 3, 4, 5 };

            foreach (GripMode mode in modes)
            {
                foreach (int cause in lockCauses)
                {
                    WeaponTestHarness harness = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                    try
                    {
                        Vector3 bowPos = Vector3.zero;
                        Vector3 restNock = harness.Profile.GetLocalRestingNockPosition();
                        List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) };
                        List<GrabCandidate> rCands = new List<GrabCandidate>();
                        HandFrameInput bowIn = HandFrameInput.CreateConnected(bowPos, Quaternion.identity, 0f, grabCandidates: lCands);
                        HandFrameInput strIn = HandFrameInput.CreateConnected(restNock, Quaternion.identity, 0f, grabCandidates: rCands);
                        harness.Step(bowIn, strIn);

                        bowIn.GripValue = 0.85f;
                        harness.Step(bowIn, strIn);
                        lCands.Clear();
                        if (mode == GripMode.Toggle)
                        {
                            bowIn.GripValue = 0f;
                            harness.Step(bowIn, strIn);
                        }

                        // Grab empty string and draw to 50% (two-hand aligned!)
                        rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowString, 2, restNock, true));
                        strIn.GripValue = 0.85f;
                        harness.Step(bowIn, strIn);
                        rCands.Clear();
                        Assert.AreEqual(HandState.HoldingString, harness.Session.GetHandState(HandSide.Right));

                        if (mode == GripMode.Toggle)
                        {
                            strIn.GripValue = 0f;
                        }

                        strIn.Position = harness.Profile.GetLocalDrawnNockPosition(0.30f);
                        for (int f = 0; f < 20; f++)
                        {
                            harness.Step(bowIn, strIn);
                        }

                        // Trigger lock cause while holding empty string
                        bool isMenuOpen = cause == 0;
                        bool isHeadsetWorn = cause != 1;
                        bool isHeadsetTrackingValid = cause != 2;
                        bool isSystemOverlay = cause == 3;
                        if (cause == 4)
                        {
                            strIn.IsConnected = false;
                        }
                        else if (cause == 5)
                        {
                            bowIn.IsConnected = false;
                        }

                        WeaponFrameOutput lockOut = harness.Step(
                            bowIn,
                            strIn,
                            isMenuOpen: isMenuOpen,
                            isHeadsetWorn: isHeadsetWorn,
                            isHeadsetTrackingValid: isHeadsetTrackingValid,
                            isSystemOverlay: isSystemOverlay);

                        Assert.IsFalse(lockOut.Shot.HasShot);
                        Assert.IsTrue(lockOut.Events.HasStringReleasedEmpty, $"Empty string must release on lock cause={cause}, mode={mode}.");
                        Assert.AreEqual(
                            harness.Config.StringReturnCancelSeconds,
                            lockOut.Events.StringReturnDurationSeconds,
                            1e-5f,
                            "Empty string release duration must be 0.4s.");
                        Assert.IsFalse(
                            lockOut.Weapon.IsSafetyLocked,
                            "After empty string release, bow must be treated as unloaded (no 10cm/0.2s lock).");
                        Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));

                        HandState expectedStrState = mode == GripMode.Hold
                            ? HandState.WaitingForNewPress
                            : HandState.Empty;
                        Assert.AreEqual(expectedStrState, harness.Session.GetHandState(HandSide.Right));

                        // Clear lock cause and allow full tracking recovery confirm (0.1s) + recovery position blend (0.1s) (§6.3);
                        // Hold hand must still release and re-press before re-grabbing string.
                        bowIn.IsConnected = true;
                        strIn.IsConnected = true;
                        strIn.Position = restNock;
                        int recoveryFrames = Mathf.CeilToInt(harness.Config.TrackingRecoveryConfirmSeconds / WeaponTestHarness.DefaultDeltaTime)
                            + Mathf.CeilToInt(harness.Config.TrackingRecoveryBlendSeconds / WeaponTestHarness.DefaultDeltaTime);
                        for (int f = 0; f < recoveryFrames; f++)
                        {
                            harness.Step(bowIn, strIn);
                        }

                        if (mode == GripMode.Hold)
                        {
                            rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowString, 2, restNock, true));
                            harness.Step(bowIn, strIn); // Still pressed -> WaitingForNewPress blocks re-grab
                            Assert.AreEqual(HandState.WaitingForNewPress, harness.Session.GetHandState(HandSide.Right));

                            strIn.GripValue = 0f;
                            harness.Step(bowIn, strIn);
                            Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Right));

                            strIn.GripValue = 0.85f;
                            harness.Step(bowIn, strIn);
                            Assert.AreEqual(HandState.HoldingString, harness.Session.GetHandState(HandSide.Right));
                        }
                    }
                    finally
                    {
                        harness.Dispose();
                    }
                }
            }
        }

        [Test]
        public void S2_UnloadedHands_HoldAndToggle_ButtonPressedAndReleased_AcrossMenuSystemAndFullLoss()
        {
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };
            bool[] buttonPressedAtEnd = { false, true };
            int[] lockCauses = { 0, 1, 2 }; // 0=Menu, 1=SystemOverlay, 2=FullLoss(disconnect+0.1s recovery)

            foreach (GripMode mode in modes)
            {
                foreach (bool isPressedAtEnd in buttonPressedAtEnd)
                {
                    foreach (int cause in lockCauses)
                    {
                        WeaponTestHarness harness = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                        try
                        {
                            Vector3 pos = Vector3.zero;
                            List<GrabCandidate> lCands = new List<GrabCandidate>
                            {
                                new GrabCandidate(GrabCandidateKind.GroundBow, 1, pos, true)
                            };
                            List<GrabCandidate> rCands = new List<GrabCandidate>();
                            HandFrameInput left = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: lCands);
                            HandFrameInput right = HandFrameInput.CreateConnected(pos + Vector3.right * 0.3f, Quaternion.identity, 0f, grabCandidates: rCands);
                            harness.Step(left, right);

                            // Left grabs bow; Right stays Empty
                            left.GripValue = 0.85f;
                            harness.Step(left, right);
                            lCands.Clear();
                            Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));
                            Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Right));

                            if (mode == GripMode.Toggle)
                            {
                                left.GripValue = 0f;
                                harness.Step(left, right);
                            }

                            bool isMenuOpen = cause == 0;
                            bool isSystemOverlay = cause == 1;
                            if (cause == 2)
                            {
                                left.IsConnected = false;
                                right.IsConnected = false;
                            }

                            // Enter lock and toggle grip inputs during lock -> must ignore all drops/grabs while locked
                            left.IsInEmptyMountSlot = true;
                            left.MountSlotId = 3;
                            rCands.Add(new GrabCandidate(GrabCandidateKind.GroundQuiver, 2, right.Position, true));
                            left.GripValue = 0f;
                            right.GripValue = 0.85f;
                            WeaponFrameOutput duringLock1 = harness.Step(left, right, isMenuOpen: isMenuOpen, isSystemOverlay: isSystemOverlay);
                            Assert.IsFalse(duringLock1.Events.HasDroppedBow);
                            Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));
                            Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Right));

                            // Set end-of-lock button state before cause clears
                            float endGrip = isPressedAtEnd ? 0.85f : 0f;
                            left.GripValue = endGrip;
                            right.GripValue = endGrip;

                            WeaponFrameOutput endOut = default;
                            if (cause == 2)
                            {
                                // Reconnect and wait exact 0.1s recovery confirmation (8 frames at 80Hz)
                                left.IsConnected = true;
                                right.IsConnected = true;
                                for (int f = 0; f < 8; f++)
                                {
                                    endOut = harness.Step(left, right);
                                }
                            }
                            else
                            {
                                // Keep 1 frame inside lock with endGrip, then clear lock
                                harness.Step(left, right, isMenuOpen: isMenuOpen, isSystemOverlay: isSystemOverlay);
                                endOut = harness.Step(left, right, isMenuOpen: false, isSystemOverlay: false);
                            }

                            // Verify Left hand (holding unloaded bow) on first unlocked frame (§6.6)
                            if (mode == GripMode.Hold && !isPressedAtEnd)
                            {
                                Assert.IsTrue(endOut.Events.HasDroppedBow, $"Hold hand with released button must drop on lock end (cause={cause}).");
                                Assert.AreEqual(Vector3.zero, endOut.Events.BowDropVelocity);
                                Assert.AreEqual(-1, endOut.Events.MountedBowSlotId, "Lock-end Hold drop must not mount to slot.");
                                Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Left));
                            }
                            else
                            {
                                Assert.IsFalse(endOut.Events.HasDroppedBow, $"Must keep bow on lock end (mode={mode}, pressed={isPressedAtEnd}, cause={cause}).");
                                Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));

                                if (mode == GripMode.Toggle)
                                {
                                    // Toggle hand: release button if currently pressed, then a NEW press drops/mounts (§6.6).
                                    left.IsInEmptyMountSlot = false;
                                    if (isPressedAtEnd)
                                    {
                                        left.GripValue = 0f;
                                        WeaponFrameOutput stillHeld = harness.Step(left, right);
                                        Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));
                                        Assert.IsFalse(stillHeld.Events.HasDroppedBow);
                                    }

                                    left.GripValue = 0.85f;
                                    WeaponFrameOutput toggleDrop = harness.Step(left, right);
                                    Assert.IsTrue(toggleDrop.Events.HasDroppedBow, $"Toggle hand must release on new press after lock end (pressed={isPressedAtEnd}, cause={cause}).");
                                    Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Left));
                                }
                            }

                            // Verify Right hand (was Empty): if button pressed at end -> WaitingForNewPress (0 invisible grabs!)
                            if (isPressedAtEnd)
                            {
                                Assert.AreEqual(
                                    HandState.WaitingForNewPress,
                                    harness.Session.GetHandState(HandSide.Right),
                                    $"Empty hand with button held at lock end must enter WaitingForNewPress (mode={mode}, cause={cause}).");
                            }
                            else
                            {
                                Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Right));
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

        [Test]
        public void S2_LoadedToggleHand_ReconnectWithButtonPressedOrReleased_KeepsDrawAndHasZeroDelayedFire()
        {
            bool[] pressedOnReconnect = { false, true };

            foreach (bool isPressed in pressedOnReconnect)
            {
                WeaponTestHarness harness = new WeaponTestHarness(leftMode: GripMode.Toggle, rightMode: GripMode.Toggle);
                try
                {
                    Vector3 bowPos = Vector3.zero;
                    harness.GrabBowAndNockArrow(
                        HandSide.Left,
                        NockSide.Left,
                        bowPos,
                        Quaternion.identity,
                        out HandFrameInput bowIn,
                        out HandFrameInput strIn);

                    strIn.Position = harness.Profile.GetLocalDrawnNockPosition(0.40f);
                    for (int f = 0; f < 20; f++)
                    {
                        harness.StepByRole(HandSide.Left, bowIn, strIn);
                    }

                    // Disconnect string hand -> FullLoss weapon lock
                    strIn.IsConnected = false;
                    WeaponFrameOutput locked = harness.StepByRole(HandSide.Left, bowIn, strIn);
                    Assert.IsTrue(locked.Weapon.IsSafetyLocked);
                    Assert.IsFalse(locked.Shot.HasShot);

                    // Reconnect Toggle hand with button either pressed or released -> must KEEP arrow loaded (§6.6)
                    strIn.IsConnected = true;
                    strIn.GripValue = isPressed ? 0.85f : 0f;

                    // Wait 0.1s recovery confirm + 0.2s unlock hold (both hands still within 10cm)
                    WeaponFrameOutput afterUnlock = default;
                    for (int f = 0; f < 30; f++)
                    {
                        afterUnlock = harness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.IsFalse(afterUnlock.Shot.HasShot, "Delayed accidental fire occurred during Toggle unlock.");
                        Assert.IsTrue(afterUnlock.Weapon.HasArrowNocked);
                    }

                    Assert.IsFalse(afterUnlock.Weapon.IsSafetyLocked);

                    // Wait 0.2s with no new input -> still 0 delayed fires
                    for (int f = 0; f < 16; f++)
                    {
                        WeaponFrameOutput waitOut = harness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.IsFalse(waitOut.Shot.HasShot);
                    }

                    // Release button if held, then NEW press fires normally!
                    if (isPressed)
                    {
                        strIn.GripValue = 0f;
                        WeaponFrameOutput noFireOnRelease = harness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.IsFalse(noFireOnRelease.Shot.HasShot);
                    }

                    strIn.GripValue = 0.85f;
                    WeaponFrameOutput normalShot = harness.StepByRole(HandSide.Left, bowIn, strIn);
                    Assert.IsTrue(normalShot.Shot.HasShot);
                }
                finally
                {
                    harness.Dispose();
                }
            }
        }

        [Test]
        public void S4_OccludedEstimatedSpeedAbove3Mps_And30cmDeviation_BlendToHeadRelativeFallbackIn0Point1s()
        {
            BowInteractionConfig config = BowInteractionConfig.CreateDefault();
            try
            {
                float dt = WeaponTestHarness.DefaultDeltaTime; // 0.0125s
                Vector3 headPos = new Vector3(0f, 1.60f, -0.55f);
                Vector3 initialHandPos = new Vector3(0f, 1.56f, -0.50f);

                HandTrackingMonitor monitor = new HandTrackingMonitor();
                HandFrameInput hand = HandFrameInput.CreateConnected(initialHandPos, Quaternion.identity);
                monitor.Update(in hand, headPos, Quaternion.identity, isActiveLoadedHand: true, dt, config);

                // Occlude with slow estimated movement (1.6 m/s <= 3.0 m/s, within 30cm) -> tracks estimated position
                hand.HasValidPosition = false;
                hand.HasEstimatedPosition = true;
                for (int f = 1; f <= 10; f++)
                {
                    hand.Position = initialHandPos + Vector3.right * (0.015f * f); // 1.2 m/s, reaches +0.15m
                    monitor.Update(in hand, headPos, Quaternion.identity, isActiveLoadedHand: true, dt, config);
                }

                Assert.AreEqual(TrackingState.BriefOcclusion, monitor.State);
                Assert.AreEqual(initialHandPos.x + 0.15f, monitor.ResolvedPosition.x, 0.002f);

                // Spike estimated speed to 4.0 m/s (> 3.0 m/s) while staying within 30cm deviation -> blends to head-relative fallback over 0.1s!
                float posBeforeSpike = monitor.ResolvedPosition.x;
                for (int f = 1; f <= 8; f++)
                {
                    // Oscillate 0.05m per 0.0125s frame = 4.0 m/s (> 3.0 m/s), max deviation = 0.20m <= 0.30m
                    float estX = (f % 2 == 1) ? 0.20f : 0.15f;
                    hand.Position = initialHandPos + Vector3.right * estX;
                    monitor.Update(in hand, headPos, Quaternion.identity, isActiveLoadedHand: true, dt, config);

                    if (f == 1)
                    {
                        // Must NOT snap in 1 frame: blends smoothly from posBeforeSpike toward initialHandPos.x (0)
                        Assert.Greater(monitor.ResolvedPosition.x, initialHandPos.x + 0.05f);
                        Assert.Less(monitor.ResolvedPosition.x, posBeforeSpike);
                    }
                }

                // After 0.10s (8 frames), resolved position reaches head-relative fallback
                Assert.AreEqual(initialHandPos.x, monitor.ResolvedPosition.x, 0.001f);

                // Moving head moves fallback position along with head (§6.3)
                headPos += new Vector3(0.25f, 0f, 0.10f);
                hand.Position = initialHandPos + Vector3.right * 0.20f;
                monitor.Update(in hand, headPos, Quaternion.identity, isActiveLoadedHand: true, dt, config);
                Assert.AreEqual(initialHandPos.x + 0.25f, monitor.ResolvedPosition.x, 0.001f);
                Assert.AreEqual(initialHandPos.z + 0.10f, monitor.ResolvedPosition.z, 0.001f);

                // Inactive (unloaded) hand: >30cm deviation (45cm) with <=3m/s speed is NOT clamped and has no timeout (§6.3)!
                HandTrackingMonitor unloadedMonitor = new HandTrackingMonitor();
                Vector3 headStart = new Vector3(0f, 1.60f, 0f);
                HandFrameInput unloaded = HandFrameInput.CreateConnected(new Vector3(0f, 1.50f, 0.20f), Quaternion.identity);
                unloadedMonitor.Update(in unloaded, headStart, Quaternion.identity, isActiveLoadedHand: false, dt, config);

                unloaded.HasValidPosition = false;
                unloaded.HasEstimatedPosition = true;
                for (int f = 1; f <= 480; f++) // 6.0 seconds (> 5.0s!)
                {
                    float offset = Mathf.Min(0.45f, f * 0.015f); // 1.2 m/s up to 45cm (> 30cm)
                    unloaded.Position = new Vector3(offset, 1.50f, 0.20f);
                    unloadedMonitor.Update(in unloaded, headStart, Quaternion.identity, isActiveLoadedHand: false, dt, config);
                }

                Assert.AreEqual(TrackingState.BriefOcclusion, unloadedMonitor.State);
                Assert.AreEqual(0.45f, unloadedMonitor.ResolvedPosition.x, 0.002f);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void S4_BowHandOcclusion_OuterAndCheekLimits_EstimatedDraw_AndNockWhileOccluded()
        {
            // 1. Bow hand outside cheek zone (60cm from head > 35cm): 0.48s fires, 0.52s locks!
            RunBowHandOcclusionCase(
                headPos: new Vector3(0f, 1.60f, -0.55f),
                bowPos: new Vector3(0f, 1.56f, 0.05f),
                occlusionDurationSeconds: 0.48f,
                isExpectedLocked: false);

            RunBowHandOcclusionCase(
                headPos: new Vector3(0f, 1.60f, -0.55f),
                bowPos: new Vector3(0f, 1.56f, 0.05f),
                occlusionDurationSeconds: 0.52f,
                isExpectedLocked: true);

            // 2. Bow hand inside cheek zone (25cm from head <= 35cm): 4.90s fires, 5.10s locks!
            RunBowHandOcclusionCase(
                headPos: new Vector3(0f, 1.60f, -0.55f),
                bowPos: new Vector3(0f, 1.56f, -0.30f),
                occlusionDurationSeconds: 4.90f,
                isExpectedLocked: false);

            RunBowHandOcclusionCase(
                headPos: new Vector3(0f, 1.60f, -0.55f),
                bowPos: new Vector3(0f, 1.56f, -0.30f),
                occlusionDurationSeconds: 5.10f,
                isExpectedLocked: true);

            // 3. Bow hand occluded: estimated movement updates two-hand draw distance, and recovery 0.1s blend fires visible pose (§6.3).
            WeaponTestHarness drawHarness = new WeaponTestHarness();
            try
            {
                float dt = WeaponTestHarness.DefaultDeltaTime;
                Vector3 headPos = new Vector3(0f, 1.60f, -0.55f);
                Vector3 bowPos = new Vector3(0f, 1.56f, 0.05f);
                drawHarness.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    bowPos,
                    Quaternion.identity,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn,
                    dt);

                strIn.Position = bowPos + drawHarness.Profile.GetLocalDrawnNockPosition(0.30f);
                for (int f = 0; f < 20; f++)
                {
                    drawHarness.StepByRole(HandSide.Left, bowIn, strIn, dt, headPos: headPos);
                }

                // Occlude bow hand and move estimated position +10cm forward smoothly (1.0 m/s <= 3.0 m/s, 10cm <= 30cm)
                bowIn.HasValidPosition = false;
                bowIn.HasEstimatedPosition = true;
                WeaponFrameOutput estOut = default;
                for (int f = 1; f <= 16; f++) // 0.20s (< 0.50s outer limit)
                {
                    float forwardShift = Mathf.Min(0.10f, f * 0.01f);
                    bowIn.Position = bowPos + Vector3.forward * forwardShift;
                    estOut = drawHarness.StepByRole(HandSide.Left, bowIn, strIn, dt, headPos: headPos);
                }

                Assert.AreEqual(TrackingState.BriefOcclusion, estOut.LeftHand.TrackingState);
                Assert.IsFalse(estOut.Weapon.IsSafetyLocked);
                Assert.AreEqual(0.40f, estOut.Weapon.DrawDistanceMeters, 0.005f, "Draw distance should reflect occluded bow hand estimated position.");

                // Recover visibility at new position +15cm sideways -> 0.1s confirm, then release mid-0.1s blend -> fires exact visible pose!
                bowIn.HasValidPosition = true;
                bowIn.Position = bowPos + new Vector3(0.15f, 0f, 0.10f);
                for (int f = 0; f < 8; f++) // 0.10s confirm
                {
                    drawHarness.StepByRole(HandSide.Left, bowIn, strIn, dt, headPos: headPos);
                }

                // 0.05s into recovery blend (4 frames), release string hand
                for (int f = 0; f < 3; f++)
                {
                    drawHarness.StepByRole(HandSide.Left, bowIn, strIn, dt, headPos: headPos);
                }

                strIn.GripValue = 0f;
                WeaponFrameOutput recoveryShot = drawHarness.StepByRole(HandSide.Left, bowIn, strIn, dt, headPos: headPos);
                Assert.IsTrue(recoveryShot.Shot.HasShot);
                Assert.LessOrEqual(Vector3.Distance(recoveryShot.Weapon.ArrowTipPosition, recoveryShot.Shot.TipPosition), 0.0001f);
                Assert.LessOrEqual(Vector3.Angle(recoveryShot.Weapon.ArrowDirection, recoveryShot.Shot.Direction), 0.01f);
            }
            finally
            {
                drawHarness.Dispose();
            }

            // 4. Bow hand already occluded outside cheek for 1.0s BEFORE nocking -> timer starts at nock moment (0.48s fires, 0.52s locks) (§6.3).
            WeaponTestHarness preOccHarness = new WeaponTestHarness();
            try
            {
                Vector3 headPos = new Vector3(0f, 1.60f, -0.55f);
                Vector3 bowPos = new Vector3(0f, 1.56f, 0.05f);
                Vector3 restNock = bowPos + preOccHarness.Profile.GetLocalRestingNockPosition();
                Vector3 arrowStart = restNock + Vector3.right * 0.25f;

                List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) };
                List<GrabCandidate> rCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 2, arrowStart, true) };
                HandFrameInput bowIn = HandFrameInput.CreateConnected(bowPos, Quaternion.identity, 0f, grabCandidates: lCands);
                HandFrameInput strIn = HandFrameInput.CreateConnected(arrowStart, Quaternion.identity, 0f, grabCandidates: rCands);
                preOccHarness.Step(bowIn, strIn, dt: 0.02f, headPos: headPos);

                bowIn.GripValue = 0.85f;
                strIn.GripValue = 0.85f;
                preOccHarness.Step(bowIn, strIn, dt: 0.02f, headPos: headPos);
                lCands.Clear();
                rCands.Clear();

                // Occlude unloaded bow hand for 1.0s (> 0.5s!) -> must stay BriefOcclusion (no timeout when unloaded)
                bowIn.HasValidPosition = false;
                bowIn.HasEstimatedPosition = true;
                for (int f = 0; f < 50; f++)
                {
                    WeaponFrameOutput waitOut = preOccHarness.Step(bowIn, strIn, dt: 0.02f, headPos: headPos);
                    Assert.AreEqual(TrackingState.BriefOcclusion, waitOut.LeftHand.TrackingState);
                    Assert.IsFalse(waitOut.Weapon.IsSafetyLocked);
                }

                // Nock arrow while bow hand is already occluded -> timer starts from THIS nock moment!
                strIn.Position = restNock;
                strIn.HasExplicitArrowPose = true;
                strIn.ArrowNockPosition = restNock;
                strIn.ArrowForward = Vector3.forward;
                WeaponFrameOutput nocked = preOccHarness.Step(bowIn, strIn, dt: 0.02f, headPos: headPos);
                Assert.IsTrue(nocked.Events.HasArrowNocked);
                Assert.IsFalse(nocked.Weapon.IsSafetyLocked);

                // Draw and stay occluded for 0.44s more (total after nock <= 0.48s < 0.50s) -> still unlocked!
                strIn.Position = bowPos + preOccHarness.Profile.GetLocalDrawnNockPosition(0.35f);
                WeaponFrameOutput beforeLimit = default;
                for (int f = 0; f < 22; f++)
                {
                    beforeLimit = preOccHarness.Step(bowIn, strIn, dt: 0.02f, headPos: headPos);
                    Assert.IsFalse(beforeLimit.Weapon.IsSafetyLocked);
                }

                // Exceed 0.50s after nock -> now transitions to FullLoss and locks!
                WeaponFrameOutput afterLimit = default;
                for (int f = 0; f < 4; f++)
                {
                    afterLimit = preOccHarness.Step(bowIn, strIn, dt: 0.02f, headPos: headPos);
                }

                Assert.AreEqual(TrackingState.FullLoss, afterLimit.LeftHand.TrackingState);
                Assert.IsTrue(afterLimit.Weapon.IsSafetyLocked);
            }
            finally
            {
                preOccHarness.Dispose();
            }
        }

        private static void RunBowHandOcclusionCase(
            Vector3 headPos,
            Vector3 bowPos,
            float occlusionDurationSeconds,
            bool isExpectedLocked)
        {
            WeaponTestHarness harness = new WeaponTestHarness();
            try
            {
                harness.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    bowPos,
                    Quaternion.identity,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn);

                strIn.Position = bowPos + harness.Profile.GetLocalDrawnNockPosition(0.40f);
                for (int f = 0; f < 20; f++)
                {
                    harness.StepByRole(HandSide.Left, bowIn, strIn, headPos: headPos);
                }

                bowIn.HasValidPosition = false;
                bowIn.HasEstimatedPosition = true;
                float dt = 0.02f;
                int steps = Mathf.RoundToInt(occlusionDurationSeconds / dt);
                WeaponFrameOutput lastOut = default;
                for (int s = 0; s < steps; s++)
                {
                    lastOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: dt, headPos: headPos);
                }

                if (isExpectedLocked)
                {
                    Assert.AreEqual(TrackingState.FullLoss, lastOut.LeftHand.TrackingState);
                    Assert.IsTrue(lastOut.Weapon.IsSafetyLocked);
                    strIn.GripValue = 0f;
                    WeaponFrameOutput blockedShot = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.01f, headPos: headPos);
                    Assert.IsFalse(blockedShot.Shot.HasShot);
                }
                else
                {
                    Assert.AreEqual(TrackingState.BriefOcclusion, lastOut.LeftHand.TrackingState);
                    Assert.IsFalse(lastOut.Weapon.IsSafetyLocked);
                    strIn.GripValue = 0f;
                    WeaponFrameOutput okShot = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.01f, headPos: headPos);
                    Assert.IsTrue(okShot.Shot.HasShot, $"Bow hand occluded {occlusionDurationSeconds:F2}s should still fire.");
                }
            }
            finally
            {
                harness.Dispose();
            }
        }
    }
}

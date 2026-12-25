using System.Collections.Generic;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Weapons
{
    public sealed class TrackingAndSafetyLockTests
    {
        [Test]
        public void S4_OneFrameFlickerPreservesOccludedPoseUntilConfirmedThenBlends()
        {
            var config = BowInteractionConfig.CreateDefault();
            try
            {
                var monitor = new HandTrackingMonitor();
                var hand = HandFrameInput.CreateConnected(Vector3.zero, Quaternion.identity);
                void Step() => monitor.Update(hand, Vector3.zero, Quaternion.identity, true, 0.02f, config);
                Step();
                hand.HasValidPosition = false;
                Step();
                hand.Position = Vector3.right * 0.2f;
                hand.HasValidPosition = true;
                Step();
                Assert.AreEqual(Vector3.zero, monitor.ResolvedPosition);
                hand.HasValidPosition = false;
                Step();
                Assert.That(monitor.OcclusionElapsedSeconds, Is.EqualTo(0.06f).Within(0.00001f));
                hand.HasValidPosition = true;
                for (int i = 0; i < 5; i++) Step();
                Assert.AreEqual(TrackingState.Normal, monitor.State);
                Assert.Less(monitor.ResolvedPosition.x, 0.001f);
                Step();
                Assert.That(monitor.ResolvedPosition.x, Is.InRange(0.001f, 0.05f));
                for (int i = 0; i < 4; i++) Step();
                Assert.That(monitor.ResolvedPosition.x, Is.EqualTo(0.2f).Within(0.0001f));
            }
            finally { Object.DestroyImmediate(config); }
        }

        [TestCase(0.40f)]
        [TestCase(0.10f)]
        public void S4_OutsideCheekTimeoutIncludesUnconfirmedVisibility(float deviation)
        {
            var config = BowInteractionConfig.CreateDefault();
            try
            {
                var monitor = new HandTrackingMonitor();
                var hand = HandFrameInput.CreateConnected(Vector3.forward, Quaternion.identity);
                monitor.Update(hand, Vector3.zero, Quaternion.identity, true, 0.01f, config);
                hand.HasValidPosition = false;
                hand.HasEstimatedPosition = true;
                hand.Position += Vector3.right * deviation;
                for (int i = 0; i < 24; i++)
                {
                    hand.HasValidPosition = i % 4 == 3;
                    monitor.Update(hand, Vector3.zero, Quaternion.identity, true, 0.02f, config);
                }
                Assert.AreEqual(TrackingState.BriefOcclusion, monitor.State);
                if (deviation > 0.3f) Assert.Less(monitor.ResolvedPosition.x, 0.001f);
                hand.HasValidPosition = false;
                monitor.Update(hand, Vector3.zero, Quaternion.identity, true, 0.03f, config);
                Assert.AreEqual(TrackingState.FullLoss, monitor.State);
            }
            finally { Object.DestroyImmediate(config); }
        }

        [Test]
        public void S1_AllLockCausesWeaponStatesAndGripModes_ZeroAccidentalFires()
        {
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };
            int[] weaponStates = { 0, 1, 2 }; // 0=no arrow, 1=nocked(<5%), 2=drawing(50%)
            int[] causes = { 0, 1, 2 }; // 0=Menu, 1=FullLoss(disconnect), 2=SystemOverlay

            foreach (GripMode mode in modes)
            {
                foreach (int wState in weaponStates)
                {
                    foreach (int cause in causes)
                    {
                        WeaponTestHarness harness = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                        try
                        {
                            Vector3 bowPos = Vector3.zero;
                            Quaternion bowRot = Quaternion.identity;
                            HandFrameInput bowIn;
                            HandFrameInput strIn;

                            if (wState == 0)
                            {
                                List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) };
                                bowIn = HandFrameInput.CreateConnected(bowPos, bowRot, 0f, grabCandidates: lCands);
                                strIn = HandFrameInput.CreateConnected(bowPos + Vector3.back * 0.2f, bowRot, 0f);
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
                                harness.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowPos, bowRot, out bowIn, out strIn);
                                if (wState == 2)
                                {
                                    strIn.Position = harness.Profile.GetLocalDrawnNockPosition(0.30f);
                                    for (int f = 0; f < 20; f++)
                                    {
                                        harness.StepByRole(HandSide.Left, bowIn, strIn);
                                    }
                                }
                            }

                            // Trigger lock cause + simultaneous release attempt
                            bool menu = cause == 0;
                            bool sys = cause == 2;
                            if (cause == 1)
                            {
                                strIn.IsConnected = false;
                            }

                            strIn.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(mode);
                            WeaponFrameOutput lockedStep = harness.StepByRole(
                                HandSide.Left,
                                bowIn,
                                strIn,
                                isMenuOpen: menu,
                                isSystemOverlay: sys);

                            Assert.IsFalse(lockedStep.Shot.HasShot, $"Accidental fire! mode={mode}, wState={wState}, cause={cause}");
                            if (wState >= 1 && (menu || sys))
                            {
                                Assert.IsTrue(lockedStep.Events.HasAimCancelled, $"Expected cancel on simultaneous lock+release. mode={mode}, wState={wState}, cause={cause}");
                                Assert.IsTrue(lockedStep.Events.HasDroppedArrow);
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
        public void S1_DisconnectAndButtonDropOrdering_SameFrameAndReconnectCancel_ZeroFires()
        {
            // Case A: Same frame disconnect + button drop -> 0 fires, stays locked, reconnect with Hold=0 cancels without firing!
            WeaponTestHarness harness = new WeaponTestHarness(leftMode: GripMode.Hold, rightMode: GripMode.Hold);
            try
            {
                harness.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    Vector3.zero,
                    Quaternion.identity,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn);

                strIn.Position = harness.Profile.GetLocalDrawnNockPosition(0.40f);
                for (int f = 0; f < 20; f++)
                {
                    harness.StepByRole(HandSide.Left, bowIn, strIn);
                }

                // Same frame: disconnect AND button drops to 0 -> must lock without firing!
                strIn.IsConnected = false;
                strIn.GripValue = 0f;
                WeaponFrameOutput discOut = harness.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsFalse(discOut.Shot.HasShot);
                Assert.IsTrue(discOut.Weapon.IsSafetyLocked);
                Assert.IsTrue(discOut.Weapon.HasArrowNocked);

                // Reconnect with Hold button still 0 -> cancels immediately, 0 fires!
                strIn.IsConnected = true;
                strIn.GripValue = 0f;
                WeaponFrameOutput reconnOut = harness.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsFalse(reconnOut.Shot.HasShot);
                Assert.IsTrue(reconnOut.Events.HasAimCancelled);
                Assert.IsTrue(reconnOut.Events.HasDroppedArrow);
            }
            finally
            {
                harness.Dispose();
            }

            // Case B: Button drop 1 frame BEFORE disconnect -> normal fire on that frame!
            WeaponTestHarness beforeHarness = new WeaponTestHarness(leftMode: GripMode.Hold, rightMode: GripMode.Hold);
            try
            {
                beforeHarness.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    Vector3.zero,
                    Quaternion.identity,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn);

                strIn.Position = beforeHarness.Profile.GetLocalDrawnNockPosition(0.40f);
                for (int f = 0; f < 20; f++)
                {
                    beforeHarness.StepByRole(HandSide.Left, bowIn, strIn);
                }

                // Frame N: connected, button drops -> fires immediately (0ms)!
                strIn.GripValue = 0f;
                WeaponFrameOutput fireOut = beforeHarness.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsTrue(fireOut.Shot.HasShot);

                // Frame N+1: disconnects
                strIn.IsConnected = false;
                WeaponFrameOutput afterOut = beforeHarness.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsFalse(afterOut.Shot.HasShot);
            }
            finally
            {
                beforeHarness.Dispose();
            }
        }

        [Test]
        public void S2_InputsDuringLock_NoDelayedFireAndNoInvisibleGrab()
        {
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };
            foreach (GripMode mode in modes)
            {
                // Subtest 1: Release string during lock -> cancel; re-grabbing during lock ignored
                WeaponTestHarness harness = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                try
                {
                    harness.GrabBowAndNockArrow(
                        HandSide.Left,
                        NockSide.Left,
                        Vector3.zero,
                        Quaternion.identity,
                        out HandFrameInput bowIn,
                        out HandFrameInput strIn);

                    strIn.Position = harness.Profile.GetLocalDrawnNockPosition(0.35f);
                    for (int f = 0; f < 20; f++)
                    {
                        harness.StepByRole(HandSide.Left, bowIn, strIn);
                    }

                    // Lock via menu
                    harness.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: true);

                    // Release string during lock -> immediately cancels
                    strIn.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(mode);
                    WeaponFrameOutput cancelOut = harness.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: true);
                    Assert.IsFalse(cancelOut.Shot.HasShot);
                    Assert.IsTrue(cancelOut.Events.HasAimCancelled);
                    Assert.IsFalse(cancelOut.Weapon.HasArrowNocked);

                    // Attempt to re-grab while still locked -> ignored
                    List<GrabCandidate> rCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 10, strIn.Position, true) };
                    strIn.GrabCandidates = rCands;
                    strIn.GripValue = 0f;
                    harness.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: true);
                    strIn.GripValue = 0.85f;
                    harness.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: true);
                    Assert.AreNotEqual(HandState.HoldingArrow, harness.Session.GetHandState(HandSide.Right));

                    // Close menu while still holding grip -> WaitingForNewPress (no invisible grab!)
                    harness.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: false);
                    Assert.AreEqual(HandState.WaitingForNewPress, harness.Session.GetHandState(HandSide.Right));
                }
                finally
                {
                    harness.Dispose();
                }

                // Subtest 2: Release bow hand during lock -> bow & arrow drop, both WaitingForNewPress
                WeaponTestHarness bowReleaseHarness = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                try
                {
                    bowReleaseHarness.GrabBowAndNockArrow(
                        HandSide.Left,
                        NockSide.Left,
                        Vector3.zero,
                        Quaternion.identity,
                        out HandFrameInput bowIn,
                        out HandFrameInput strIn);

                    strIn.Position = bowReleaseHarness.Profile.GetLocalDrawnNockPosition(0.35f);
                    for (int f = 0; f < 20; f++)
                    {
                        bowReleaseHarness.StepByRole(HandSide.Left, bowIn, strIn);
                    }

                    bowReleaseHarness.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: true);
                    bowIn.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(mode);
                    WeaponFrameOutput bowCancel = bowReleaseHarness.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: true);
                    Assert.IsFalse(bowCancel.Shot.HasShot);
                    Assert.IsTrue(bowCancel.Events.HasDroppedBow);
                    Assert.IsTrue(bowCancel.Events.HasDroppedArrow);
                }
                finally
                {
                    bowReleaseHarness.Dispose();
                }
            }
        }

        [Test]
        public void S3_MenuOpenClose_ZeroDropsDuringTenPressCycles_AndHoldDropWithoutMountOnClose()
        {
            WeaponTestHarness harness = new WeaponTestHarness(leftMode: GripMode.Hold, rightMode: GripMode.Hold);
            try
            {
                Vector3 pos = Vector3.zero;
                List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, pos, true) };
                List<GrabCandidate> rCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundQuiver, 2, pos, true) };

                HandFrameInput left = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: lCands);
                HandFrameInput right = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: rCands);
                harness.Step(left, right);

                left.GripValue = 0.85f;
                right.GripValue = 0.85f;
                harness.Step(left, right);
                lCands.Clear();
                rCands.Clear();

                Assert.AreEqual(HandState.HoldingBow, harness.Session.GetHandState(HandSide.Left));
                Assert.AreEqual(HandState.HoldingQuiver, harness.Session.GetHandState(HandSide.Right));

                // Open menu and press/release grip 10 times -> 0 drops while menu is open!
                left.IsInEmptyMountSlot = true;
                left.MountSlotId = 5;
                for (int i = 0; i < 10; i++)
                {
                    left.GripValue = 0f;
                    right.GripValue = 0f;
                    WeaponFrameOutput openRel = harness.Step(left, right, isMenuOpen: true);
                    Assert.IsFalse(openRel.Events.HasDroppedBow);
                    Assert.IsFalse(openRel.Events.HasDroppedQuiver);
                    Assert.IsTrue(openRel.LeftHand.HasPendingHoldDropWarning);

                    left.GripValue = 0.85f;
                    right.GripValue = 0.85f;
                    WeaponFrameOutput openPress = harness.Step(left, right, isMenuOpen: true);
                    Assert.IsFalse(openPress.Events.HasDroppedBow);
                    Assert.IsFalse(openPress.Events.HasDroppedQuiver);
                    Assert.IsFalse(openPress.LeftHand.HasPendingHoldDropWarning);
                }

                // Leave Left grip released when closing menu -> drops once at current pos, 0 mounts!
                left.GripValue = 0f;
                right.GripValue = 0.85f;
                harness.Step(left, right, isMenuOpen: true);

                WeaponFrameOutput closeOut = harness.Step(left, right, isMenuOpen: false);
                Assert.IsTrue(closeOut.Events.HasDroppedBow);
                Assert.AreEqual(-1, closeOut.Events.MountedBowSlotId, "Must NOT mount to slot on menu-close Hold drop.");
                Assert.IsFalse(closeOut.Events.HasDroppedQuiver);
                Assert.AreEqual(HandState.HoldingQuiver, harness.Session.GetHandState(HandSide.Right));
            }
            finally
            {
                harness.Dispose();
            }
        }

        [Test]
        public void S4_CheekZoneOcclusion_FiresUpTo4Point9s_LocksAt5Point1s()
        {
            float[] allowedDurations = { 0.1f, 1.0f, 4.9f };
            foreach (float occDuration in allowedDurations)
            {
                WeaponTestHarness harness = new WeaponTestHarness();
                try
                {
                    Vector3 headPos = new Vector3(0f, 1.6f, -0.55f);
                    Vector3 bowPos = new Vector3(0f, 1.56f, 0f);
                    harness.GrabBowAndNockArrow(
                        HandSide.Left,
                        NockSide.Left,
                        bowPos,
                        Quaternion.identity,
                        out HandFrameInput bowIn,
                        out HandFrameInput strIn);

                    // Pull to cheek (distance from headPos <= 35cm)
                    Vector3 cheekDrawPos = bowPos + harness.Profile.GetLocalDrawnNockPosition(0.50f);
                    Assert.LessOrEqual(Vector3.Distance(cheekDrawPos, headPos), 0.35f);
                    strIn.Position = cheekDrawPos;
                    for (int f = 0; f < 20; f++)
                    {
                        harness.StepByRole(HandSide.Left, bowIn, strIn, headPos: headPos);
                    }

                    // Occlude string hand for `occDuration` seconds
                    strIn.HasValidPosition = false;
                    strIn.HasEstimatedPosition = true;
                    float dt = 0.05f;
                    int steps = Mathf.RoundToInt(occDuration / dt);
                    WeaponFrameOutput lastOut = default;
                    for (int s = 0; s < steps; s++)
                    {
                        lastOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: dt, headPos: headPos);
                        Assert.IsFalse(lastOut.Weapon.IsSafetyLocked, $"Locked early at {(s + 1) * dt:F2}s");
                    }

                    Assert.AreEqual(TrackingState.BriefOcclusion, lastOut.RightHand.TrackingState);

                    // Release during brief occlusion -> fires normally!
                    strIn.GripValue = 0f;
                    WeaponFrameOutput fireOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.01f, headPos: headPos);
                    Assert.IsTrue(fireOut.Shot.HasShot, $"Should fire after {occDuration}s cheek occlusion.");
                }
                finally
                {
                    harness.Dispose();
                }
            }

            // 5.1s cheek occlusion -> locks, 0 fires!
            WeaponTestHarness lockHarness = new WeaponTestHarness();
            try
            {
                Vector3 headPos = new Vector3(0f, 1.6f, -0.55f);
                Vector3 bowPos = new Vector3(0f, 1.56f, 0f);
                lockHarness.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    bowPos,
                    Quaternion.identity,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn);

                strIn.Position = bowPos + lockHarness.Profile.GetLocalDrawnNockPosition(0.50f);
                for (int f = 0; f < 20; f++)
                {
                    lockHarness.StepByRole(HandSide.Left, bowIn, strIn, headPos: headPos);
                }

                strIn.HasValidPosition = false;
                strIn.HasEstimatedPosition = true;
                WeaponFrameOutput out51 = default;
                for (int s = 0; s < 102; s++) // 102 * 0.05s = 5.1s
                {
                    out51 = lockHarness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.05f, headPos: headPos);
                }

                Assert.AreEqual(TrackingState.FullLoss, out51.RightHand.TrackingState);
                Assert.IsTrue(out51.Weapon.IsSafetyLocked);

                strIn.GripValue = 0f;
                WeaponFrameOutput releaseLocked = lockHarness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.01f, headPos: headPos);
                Assert.IsFalse(releaseLocked.Shot.HasShot);
            }
            finally
            {
                lockHarness.Dispose();
            }
        }

        [Test]
        public void S5_BowHandReleasedFirstOrSameFrame_ZeroFiresAndStringHandWaitsForNewPress()
        {
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };
            foreach (GripMode mode in modes)
            {
                // 1. Bow hand released first -> 0 fires, both drop, string hand WaitingForNewPress
                WeaponTestHarness h1 = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                try
                {
                    h1.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, Vector3.zero, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                    strIn.Position = h1.Profile.GetLocalDrawnNockPosition(0.40f);
                    for (int f = 0; f < 20; f++)
                    {
                        h1.StepByRole(HandSide.Left, bowIn, strIn);
                    }

                    bowIn.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(mode);
                    WeaponFrameOutput out1 = h1.StepByRole(HandSide.Left, bowIn, strIn);
                    Assert.IsFalse(out1.Shot.HasShot);
                    Assert.IsTrue(out1.Events.HasDroppedBow);
                    Assert.IsTrue(out1.Events.HasDroppedArrow);
                    if (mode == GripMode.Hold)
                    {
                        Assert.AreEqual(HandState.WaitingForNewPress, h1.Session.GetHandState(HandSide.Right));
                    }
                    else
                    {
                        Assert.AreEqual(HandState.Empty, h1.Session.GetHandState(HandSide.Right));
                    }
                }
                finally
                {
                    h1.Dispose();
                }

                // 2. Both hands released same frame -> 0 fires, both drop
                WeaponTestHarness h2 = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                try
                {
                    h2.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, Vector3.zero, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                    strIn.Position = h2.Profile.GetLocalDrawnNockPosition(0.40f);
                    for (int f = 0; f < 20; f++)
                    {
                        h2.StepByRole(HandSide.Left, bowIn, strIn);
                    }

                    bowIn.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(mode);
                    strIn.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(mode);
                    WeaponFrameOutput out2 = h2.StepByRole(HandSide.Left, bowIn, strIn);
                    Assert.IsFalse(out2.Shot.HasShot);
                    Assert.IsTrue(out2.Events.HasDroppedBow);
                    Assert.IsTrue(out2.Events.HasDroppedArrow);
                }
                finally
                {
                    h2.Dispose();
                }

                // 3. String hand released 1 frame earlier -> fires normally!
                WeaponTestHarness h3 = new WeaponTestHarness(leftMode: mode, rightMode: mode);
                try
                {
                    h3.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, Vector3.zero, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                    strIn.Position = h3.Profile.GetLocalDrawnNockPosition(0.40f);
                    for (int f = 0; f < 20; f++)
                    {
                        h3.StepByRole(HandSide.Left, bowIn, strIn);
                    }

                    strIn.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(mode);
                    WeaponFrameOutput fireOut = h3.StepByRole(HandSide.Left, bowIn, strIn);
                    Assert.IsTrue(fireOut.Shot.HasShot);

                    bowIn.GripValue = WeaponTestHarness.GetReleaseGripValueForMode(mode);
                    WeaponFrameOutput dropBowOut = h3.StepByRole(HandSide.Left, bowIn, strIn);
                    Assert.IsTrue(dropBowOut.Events.HasDroppedBow);
                }
                finally
                {
                    h3.Dispose();
                }
            }
        }

        [Test]
        public void S9_LockReleaseRequiresBothHandsWithin10cmFor0Point2s_AndCancelResumesBowImmediately()
        {
            WeaponTestHarness harness = new WeaponTestHarness();
            try
            {
                Vector3 bowPos = Vector3.zero;
                harness.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowPos, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                Vector3 drawPos = harness.Profile.GetLocalDrawnNockPosition(0.40f);
                strIn.Position = drawPos;
                for (int f = 0; f < 20; f++)
                {
                    harness.StepByRole(HandSide.Left, bowIn, strIn);
                }

                // Lock via menu
                harness.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: true);

                // Case 1: Only bow hand within 10cm, string hand 20cm away -> stays locked!
                bowIn.Position = bowPos + new Vector3(0.05f, 0f, 0f);
                strIn.Position = drawPos + new Vector3(0.20f, 0f, 0f);
                WeaponFrameOutput bowOnly = default;
                for (int f = 0; f < 30; f++)
                {
                    bowOnly = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f, isMenuOpen: false);
                }

                Assert.IsTrue(bowOnly.Weapon.IsSafetyLocked);

                // Case 2: Only string hand within 10cm, bow hand 20cm away -> stays locked!
                bowIn.Position = bowPos + new Vector3(0.20f, 0f, 0f);
                strIn.Position = drawPos + new Vector3(0.05f, 0f, 0f);
                WeaponFrameOutput strOnly = default;
                for (int f = 0; f < 30; f++)
                {
                    strOnly = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f, isMenuOpen: false);
                }

                Assert.IsTrue(strOnly.Weapon.IsSafetyLocked);

                // Case 3: Both hands within 10cm -> stays locked before 0.2s, unlocks at 0.2s!
                bowIn.Position = bowPos + new Vector3(0.05f, 0f, 0f);
                strIn.Position = drawPos + new Vector3(0.05f, 0f, 0f);
                WeaponFrameOutput before02 = default;
                for (int f = 0; f < 9; f++) // 0.18s
                {
                    before02 = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f, isMenuOpen: false);
                }

                Assert.IsTrue(before02.Weapon.IsSafetyLocked);

                WeaponFrameOutput at02 = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f, isMenuOpen: false);
                Assert.IsFalse(at02.Weapon.IsSafetyLocked);
            }
            finally
            {
                harness.Dispose();
            }

            // Releasing string hand during lock immediately cancels realignment and resumes bow in 0.1s!
            WeaponTestHarness cancelHarness = new WeaponTestHarness();
            try
            {
                Vector3 bowPos = Vector3.zero;
                cancelHarness.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowPos, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                Vector3 drawPos = cancelHarness.Profile.GetLocalDrawnNockPosition(0.40f);
                strIn.Position = drawPos;
                for (int f = 0; f < 20; f++)
                {
                    cancelHarness.StepByRole(HandSide.Left, bowIn, strIn);
                }

                cancelHarness.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: true);

                // Move bow hand 30cm away (outside 10cm!) and release string hand while menu is still open
                bowIn.Position = new Vector3(0.30f, 0f, 0f);
                strIn.GripValue = 0f;
                WeaponFrameOutput cancelOut = cancelHarness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f, isMenuOpen: true);
                Assert.IsFalse(cancelOut.Weapon.IsSafetyLocked);
                Assert.IsFalse(cancelOut.LeftHand.RequiresRealignment);

                // After 0.1s, bow follows bow hand at 0.30m even while menu stays open (§6.6)
                WeaponFrameOutput resumed = default;
                for (int f = 0; f < 6; f++)
                {
                    resumed = cancelHarness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f, isMenuOpen: true);
                }

                Assert.LessOrEqual(Vector3.Distance(resumed.Weapon.GripPosition, bowIn.Position), 0.001f);
            }
            finally
            {
                cancelHarness.Dispose();
            }
        }
    }
}

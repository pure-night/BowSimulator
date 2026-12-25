using System.Collections.Generic;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Weapons
{
    public sealed class LatchedWeaponExtensionTests
    {
        private static WeaponTestHarness CreateF2Harness(int personalMaxDrawCm = 55)
        {
            return new WeaponTestHarness(
                profile: F2TestProfileFactory.CreateLatchedTestProfile(),
                config: BowInteractionConfig.CreateDefault(),
                loadingProcedure: new F2LatchedLoadingProcedure(),
                fireSignal: new F2TriggerFireSignal(),
                personalMaxDrawCm: personalMaxDrawCm);
        }

        private static void SetupGripAndCockToRatio(
            WeaponTestHarness harness,
            float targetRatio,
            out HandFrameInput gripIn,
            out HandFrameInput drawIn)
        {
            Vector3 gripPos = Vector3.zero;
            Quaternion gripRot = Quaternion.identity;
            Vector3 restingNock = gripPos + gripRot * harness.Profile.GetLocalRestingNockPosition();

            List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, gripPos, true) };
            List<GrabCandidate> rCands = new List<GrabCandidate>();

            gripIn = HandFrameInput.CreateConnected(gripPos, gripRot, 0f, grabCandidates: lCands);
            drawIn = HandFrameInput.CreateConnected(restingNock, gripRot, 0f, grabCandidates: rCands);
            harness.Step(gripIn, drawIn);

            // Grab weapon with Left hand
            gripIn.GripValue = 0.85f;
            harness.Step(gripIn, drawIn);
            lCands.Clear();

            // Grab string with Right hand
            rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowString, 2, restingNock, true));
            drawIn.GripValue = 0.85f;
            harness.Step(gripIn, drawIn);
            rCands.Clear();

            // Draw to targetRatio of personal scaled 40cm draw
            float maxDraw = harness.Session.PersonalDrawSettings.ComputeWeaponMaxDrawMeters(harness.Profile);
            drawIn.Position = gripPos + gripRot * harness.Profile.GetLocalDrawnNockPosition(maxDraw * targetRatio);
            for (int f = 0; f < 5; f++)
            {
                harness.Step(gripIn, drawIn);
            }
        }

        [Test]
        public void F2_1_Cock100LatchReleaseLoadArrowFireSignal_FiresExactlyOneShotAt57Point7mps()
        {
            int[] personalSettings = { 45, 55, 70 };
            foreach (int cm in personalSettings)
            {
                WeaponTestHarness harness = CreateF2Harness(cm);
                try
                {
                    SetupGripAndCockToRatio(harness, 1.0f, out HandFrameInput gripIn, out HandFrameInput drawIn);
                    Assert.IsTrue(harness.Session.LoadingProcedure.IsTensionLatched);

                    // Release drawing hand -> stays latched!
                    drawIn.GripValue = 0f;
                    drawIn.Position = new Vector3(0.6f, 0f, 0f);
                    harness.Step(gripIn, drawIn);
                    Assert.IsTrue(harness.Session.LoadingProcedure.IsTensionLatched);
                    Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Right));

                    // Load arrow onto latched weapon
                    List<GrabCandidate> rCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 3, drawIn.Position, true) };
                    drawIn.GrabCandidates = rCands;
                    drawIn.GripValue = 0.85f;
                    WeaponFrameOutput loadOut = harness.Step(gripIn, drawIn);
                    rCands.Clear();
                    Assert.IsTrue(loadOut.Events.HasArrowNocked);
                    Assert.IsTrue(harness.Session.LoadingProcedure.HasLoadedProjectile);
                    Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Right));

                    // Move other hand > 50cm away and send 1 fire signal
                    drawIn.GripValue = 0f;
                    drawIn.Position = new Vector3(0.75f, 0f, 0f);
                    WeaponFrameOutput shotOut = harness.Step(gripIn, drawIn, externalFireSignal: true);
                    Assert.IsTrue(shotOut.Shot.HasShot);
                    Assert.AreEqual(57.735f, shotOut.Shot.InitialSpeedMetersPerSecond, 0.1f, "F2 speed must be 57.7m/s regardless of personal draw.");
                    Assert.AreEqual(50.0f, shotOut.Shot.EnergyJoules, 0.05f);
                    Assert.AreEqual(Vector3.forward, shotOut.Shot.Direction);
                }
                finally
                {
                    harness.Dispose();
                }
            }
        }

        [Test]
        public void F2_2_Draw80PercentAndRelease_DoesNotLatchAndZeroFires()
        {
            WeaponTestHarness harness = CreateF2Harness();
            try
            {
                SetupGripAndCockToRatio(harness, 0.80f, out HandFrameInput gripIn, out HandFrameInput drawIn);
                Assert.IsFalse(harness.Session.LoadingProcedure.IsTensionLatched);

                drawIn.GripValue = 0f;
                WeaponFrameOutput relOut = harness.Step(gripIn, drawIn);
                Assert.IsFalse(relOut.Shot.HasShot);
                Assert.IsFalse(harness.Session.LoadingProcedure.IsTensionLatched);
            }
            finally
            {
                harness.Dispose();
            }
        }

        [Test]
        public void F2_3_LoadArrowBeforeLatching_RejectedAndArrowRemainsInHand()
        {
            WeaponTestHarness harness = CreateF2Harness();
            try
            {
                Vector3 gripPos = Vector3.zero;
                List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, gripPos, true) };
                List<GrabCandidate> rCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 2, gripPos, true) };

                HandFrameInput gripIn = HandFrameInput.CreateConnected(gripPos, Quaternion.identity, 0f, grabCandidates: lCands);
                HandFrameInput arrowIn = HandFrameInput.CreateConnected(gripPos, Quaternion.identity, 0f, grabCandidates: rCands);
                harness.Step(gripIn, arrowIn);

                gripIn.GripValue = 0.85f;
                arrowIn.GripValue = 0.85f;
                WeaponFrameOutput attempt = harness.Step(gripIn, arrowIn);
                Assert.IsFalse(attempt.Events.HasArrowNocked);
                Assert.IsFalse(harness.Session.LoadingProcedure.HasLoadedProjectile);
                Assert.AreEqual(HandState.HoldingArrow, harness.Session.GetHandState(HandSide.Right));
            }
            finally
            {
                harness.Dispose();
            }
        }

        [Test]
        public void F2_4_LatchedWithoutArrowFireSignal_ZeroFiresKeepsLatchAndDoesNotQueueSignal()
        {
            WeaponTestHarness harness = CreateF2Harness();
            try
            {
                SetupGripAndCockToRatio(harness, 1.0f, out HandFrameInput gripIn, out HandFrameInput drawIn);
                drawIn.GripValue = 0f;
                harness.Step(gripIn, drawIn);

                // Fire signal without arrow -> 0 fires, latch remains, signal discarded
                WeaponFrameOutput dryFire = harness.Step(gripIn, drawIn, externalFireSignal: true);
                Assert.IsFalse(dryFire.Shot.HasShot);
                Assert.IsTrue(harness.Session.LoadingProcedure.IsTensionLatched);

                // Now load arrow with NO new fire signal -> still 0 fires!
                WeaponFrameOutput loadOut = harness.Step(gripIn, drawIn, externalLoadRequested: true);
                Assert.IsTrue(loadOut.Events.HasArrowNocked);
                Assert.IsFalse(loadOut.Shot.HasShot);

                WeaponFrameOutput nextOut = harness.Step(gripIn, drawIn, externalFireSignal: false);
                Assert.IsFalse(nextOut.Shot.HasShot);
            }
            finally
            {
                harness.Dispose();
            }
        }

        [Test]
        public void F2_5_F2_6_F2_7_SafetyLockAcrossAllThreeCauses_BlocksTenSignalsAndUnlocksWithGripHandOnly()
        {
            int[] lockCauses = { 0, 1, 2 }; // 0=Menu, 1=GripHandFullLoss, 2=SystemOverlay
            foreach (int cause in lockCauses)
            {
                WeaponTestHarness harness = CreateF2Harness();
                try
                {
                    SetupGripAndCockToRatio(harness, 1.0f, out HandFrameInput gripIn, out HandFrameInput otherIn);
                    otherIn.GripValue = 0f;
                    otherIn.Position = new Vector3(0.60f, 0f, 0f); // > 50cm away!
                    harness.Step(gripIn, otherIn);

                    // Load arrow
                    harness.Step(gripIn, otherIn, externalLoadRequested: true);
                    Assert.IsTrue(harness.Session.LoadingProcedure.HasLoadedProjectile);
                    Assert.AreEqual(HandState.Empty, harness.Session.GetHandState(HandSide.Right));

                    // F2-5: Apply lock cause and send 10 fire signals -> 0 fires, latch & arrow preserved
                    bool menu = cause == 0;
                    bool sys = cause == 2;
                    if (cause == 1)
                    {
                        gripIn.IsConnected = false;
                    }

                    for (int s = 0; s < 10; s++)
                    {
                        WeaponFrameOutput lockedShot = harness.Step(
                            gripIn,
                            otherIn,
                            isMenuOpen: menu,
                            isSystemOverlay: sys,
                            externalFireSignal: true);
                        Assert.IsFalse(lockedShot.Shot.HasShot, $"F2-5 fired during lock cause {cause}.");
                        Assert.IsTrue(lockedShot.Weapon.IsSafetyLocked);
                        Assert.IsTrue(harness.Session.LoadingProcedure.IsTensionLatched);
                        Assert.IsTrue(harness.Session.LoadingProcedure.HasLoadedProjectile);
                    }

                    // F2-6: End lock cause; reconnect grip if cause==1 (0.1s visible recovery)
                    gripIn.IsConnected = true;
                    gripIn.Position = new Vector3(0.20f, 0f, 0f); // > 10cm away from frozen (0,0,0)!
                    otherIn.Position = new Vector3(0.80f, 0f, 0f); // Keep other hand > 50cm away the whole time!

                    // 1.0s outside 10cm -> MUST stay locked!
                    WeaponFrameOutput farOut = default;
                    for (int f = 0; f < 55; f++) // 1.1s (covers 0.1s recovery + 1.0s far)
                    {
                        farOut = harness.Step(gripIn, otherIn, dt: 0.02f);
                        Assert.IsFalse(farOut.Shot.HasShot);
                    }

                    Assert.IsTrue(farOut.Weapon.IsSafetyLocked, $"F2-6 unlocked while grip hand > 10cm (cause {cause}).");

                    // Move ONLY grip hand within 10cm for 0.2s (other hand stays 80cm away!) -> unlocks!
                    gripIn.Position = new Vector3(0.05f, 0f, 0f);
                    WeaponFrameOutput unlockOut = default;
                    for (int f = 0; f < 10; f++) // 0.20s
                    {
                        unlockOut = harness.Step(gripIn, otherIn, dt: 0.02f);
                        Assert.IsFalse(unlockOut.Shot.HasShot);
                    }

                    Assert.IsFalse(unlockOut.Weapon.IsSafetyLocked, $"F2-6 failed to unlock with grip hand only (cause {cause}).");

                    // Wait 1.0s with no new signal -> 0 fires!
                    for (int f = 0; f < 50; f++)
                    {
                        WeaponFrameOutput waitOut = harness.Step(gripIn, otherIn, dt: 0.02f, externalFireSignal: false);
                        Assert.IsFalse(waitOut.Shot.HasShot, $"F2-6 delayed fire during 1s wait (cause {cause}).");
                    }

                    // Send 1 new fire signal -> fires exactly 1 arrow at 57.7m/s!
                    WeaponFrameOutput finalShot = harness.Step(gripIn, otherIn, dt: 0.02f, externalFireSignal: true);
                    Assert.IsTrue(finalShot.Shot.HasShot, $"F2-6 failed final shot after unlock (cause {cause}).");
                    Assert.AreEqual(57.735f, finalShot.Shot.InitialSpeedMetersPerSecond, 0.1f);
                }
                finally
                {
                    harness.Dispose();
                }
            }
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using BowSimulator.Tests.PlayMode.Weapons;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Coverage
{
    public sealed class SafetyLockAndOcclusionCoveragePlayModeTests
    {
        [UnityTest]
        public IEnumerator S1_HeadsetRemovedTrackingLostAndEmptyStringLock_EndToEndInPlayMode()
        {
            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(
                obstacleQuery: new PhysicsWeaponObstacleQuery());
            try
            {
                yield return new WaitForFixedUpdate();

                Vector3 bowPos = new Vector3(190f, 25f, 110f);

                // 1. Headset removed (isHeadsetWorn=false) and tracking invalid (isHeadsetTrackingValid=false) on drawn bow -> 0 fires!
                bool[] testTrackingInvalid = { false, true };
                foreach (bool isTrackingInvalid in testTrackingInvalid)
                {
                    driver.Controller.Session.ResetSession();
                    driver.FiredShots.Clear();
                    driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowPos, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                    strIn.Position = bowPos + driver.Profile.GetLocalDrawnNockPosition(0.45f);
                    for (int f = 0; f < 20; f++)
                    {
                        driver.Step(bowIn, strIn);
                    }

                    // Release string on exact frame headset lock begins -> 0 fires, cancels aim
                    strIn.GripValue = 0f;
                    WeaponFrameOutput lockedOut = driver.Step(
                        bowIn,
                        strIn,
                        isHeadsetWorn: isTrackingInvalid,
                        isHeadsetTrackingValid: !isTrackingInvalid);
                    Assert.IsFalse(lockedOut.Shot.HasShot);
                    Assert.AreEqual(0, driver.FiredShots.Count);
                    Assert.IsTrue(lockedOut.Events.HasAimCancelled);
                    Assert.IsTrue(lockedOut.Events.HasDroppedArrow);
                    Assert.IsTrue(lockedOut.Events.ShouldPauseLocomotion);
                }

                // 2. Empty string held (HoldingString, aligned draw) -> headset removed releases string in 0.4s, sets WaitingForNewPress, no weapon lock
                driver.Controller.Session.ResetSession();
                driver.FiredShots.Clear();
                Vector3 restNock = bowPos + driver.Profile.GetLocalRestingNockPosition();
                List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) };
                List<GrabCandidate> rCands = new List<GrabCandidate>();
                HandFrameInput left = HandFrameInput.CreateConnected(bowPos, Quaternion.identity, 0f, grabCandidates: lCands);
                HandFrameInput right = HandFrameInput.CreateConnected(restNock, Quaternion.identity, 0f, grabCandidates: rCands);
                driver.Step(left, right);

                left.GripValue = 0.85f;
                driver.Step(left, right);
                lCands.Clear();

                rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowString, 2, restNock, true));
                right.GripValue = 0.85f;
                driver.Step(left, right);
                rCands.Clear();
                Assert.AreEqual(HandState.HoldingString, driver.Controller.Session.GetHandState(HandSide.Right));

                right.Position = bowPos + driver.Profile.GetLocalDrawnNockPosition(0.35f);
                for (int f = 0; f < 20; f++)
                {
                    driver.Step(left, right);
                }

                WeaponFrameOutput emptyStrLock = driver.Step(left, right, isHeadsetWorn: false);
                Assert.IsFalse(emptyStrLock.Shot.HasShot);
                Assert.AreEqual(0, driver.FiredShots.Count);
                Assert.IsTrue(emptyStrLock.Events.HasStringReleasedEmpty);
                Assert.AreEqual(driver.Config.StringReturnCancelSeconds, emptyStrLock.Events.StringReturnDurationSeconds, 1e-5f);
                Assert.IsFalse(emptyStrLock.Weapon.IsSafetyLocked);
                Assert.AreEqual(HandState.WaitingForNewPress, driver.Controller.Session.GetHandState(HandSide.Right));
            }
            finally
            {
                driver.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator S2_ToggleUnloadedResumeAcrossMenuSystemAndFullLoss_InPlayMode()
        {
            // Causes: 0=Menu, 1=SystemOverlay, 2=FullLoss(disconnect + 0.1s confirm)
            int[] causes = { 0, 1, 2 };
            bool[] pressedAtEndOptions = { false, true };

            foreach (int cause in causes)
            {
                foreach (bool isPressedAtEnd in pressedAtEndOptions)
                {
                    PlayModeWeaponDriver driver = new PlayModeWeaponDriver(
                        leftMode: GripMode.Toggle,
                        rightMode: GripMode.Toggle);
                    try
                    {
                        yield return null;

                        Vector3 pos = new Vector3(195f, 25f, 110f);
                        List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, pos, true) };
                        List<GrabCandidate> rCands = new List<GrabCandidate>();
                        HandFrameInput left = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: lCands);
                        HandFrameInput right = HandFrameInput.CreateConnected(pos + Vector3.right * 0.35f, Quaternion.identity, 0f, grabCandidates: rCands);
                        driver.Step(left, right);

                        // Left (Toggle) grabs bow; Right stays Empty
                        left.GripValue = 0.85f;
                        driver.Step(left, right);
                        lCands.Clear();
                        left.GripValue = 0f;
                        driver.Step(left, right);
                        Assert.AreEqual(HandState.HoldingBow, driver.Controller.Session.GetHandState(HandSide.Left));

                        bool isMenuOpen = cause == 0;
                        bool isSystemOverlay = cause == 1;
                        if (cause == 2)
                        {
                            left.IsConnected = false;
                            right.IsConnected = false;
                        }

                        // Press grip during lock -> ignored (no drop, no grab)
                        rCands.Add(new GrabCandidate(GrabCandidateKind.GroundQuiver, 2, right.Position, true));
                        left.GripValue = 0.85f;
                        right.GripValue = 0.85f;
                        WeaponFrameOutput lockedStep = driver.Step(left, right, isMenuOpen: isMenuOpen, isSystemOverlay: isSystemOverlay);
                        Assert.IsFalse(lockedStep.Events.HasDroppedBow);
                        Assert.AreEqual(HandState.HoldingBow, driver.Controller.Session.GetHandState(HandSide.Left));
                        Assert.AreEqual(HandState.Empty, driver.Controller.Session.GetHandState(HandSide.Right));

                        // End lock with target button state
                        float endGrip = isPressedAtEnd ? 0.85f : 0f;
                        left.GripValue = endGrip;
                        right.GripValue = endGrip;

                        WeaponFrameOutput resumed = default;
                        if (cause == 2)
                        {
                            left.IsConnected = true;
                            right.IsConnected = true;
                            for (int f = 0; f < 8; f++)
                            {
                                resumed = driver.Step(left, right);
                            }
                        }
                        else
                        {
                            driver.Step(left, right, isMenuOpen: isMenuOpen, isSystemOverlay: isSystemOverlay);
                            resumed = driver.Step(left, right, isMenuOpen: false, isSystemOverlay: false);
                        }

                        // Toggle hand MUST keep holding bow regardless of button state at lock end (§6.6)
                        Assert.IsFalse(resumed.Events.HasDroppedBow);
                        Assert.AreEqual(HandState.HoldingBow, driver.Controller.Session.GetHandState(HandSide.Left));

                        // Empty Right hand with button held enters WaitingForNewPress (no invisible grab!)
                        Assert.AreEqual(
                            isPressedAtEnd ? HandState.WaitingForNewPress : HandState.Empty,
                            driver.Controller.Session.GetHandState(HandSide.Right));

                        // Release if pressed, then next NEW press drops bow
                        if (isPressedAtEnd)
                        {
                            left.GripValue = 0f;
                            WeaponFrameOutput stillHeld = driver.Step(left, right);
                            Assert.IsFalse(stillHeld.Events.HasDroppedBow);
                            Assert.AreEqual(HandState.HoldingBow, driver.Controller.Session.GetHandState(HandSide.Left));
                        }

                        left.GripValue = 0.85f;
                        WeaponFrameOutput dropped = driver.Step(left, right);
                        Assert.IsTrue(dropped.Events.HasDroppedBow);
                        Assert.AreEqual(HandState.Empty, driver.Controller.Session.GetHandState(HandSide.Left));
                    }
                    finally
                    {
                        driver.Dispose();
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator S4_BowHandOcclusionAndEstimatedSpeedFallback_WithRealPhysicsQuery_InPlayMode()
        {
            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(
                obstacleQuery: new PhysicsWeaponObstacleQuery());
            try
            {
                yield return new WaitForFixedUpdate();

                float dt = PlayModeWeaponDriver.FixedDeltaTime; // 0.0125s
                Vector3 headPos = new Vector3(200f, 26.60f, 119.45f);
                Vector3 bowOuterPos = new Vector3(200f, 26.56f, 120.05f); // 60cm from head (> 35cm outer zone)

                // 1. Bow hand outside cheek: 0.45s occlusion fires, 0.525s locks
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowOuterPos, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                strIn.Position = bowOuterPos + driver.Profile.GetLocalDrawnNockPosition(0.40f);
                for (int f = 0; f < 20; f++)
                {
                    driver.Step(bowIn, strIn, dt, headPos: headPos);
                }

                bowIn.HasValidPosition = false;
                bowIn.HasEstimatedPosition = true;
                for (int f = 0; f < 36; f++) // 0.45s < 0.50s
                {
                    WeaponFrameOutput o = driver.Step(bowIn, strIn, dt, headPos: headPos);
                    Assert.IsFalse(o.Weapon.IsSafetyLocked);
                }

                strIn.GripValue = 0f;
                WeaponFrameOutput bowOuterShot = driver.Step(bowIn, strIn, dt, headPos: headPos);
                Assert.IsTrue(bowOuterShot.Shot.HasShot);
                Assert.AreEqual(1, driver.FiredShots.Count);

                // Reset and exceed 0.50s outer limit on bow hand -> FullLoss lock, 0 fires
                driver.Controller.Session.ResetSession();
                driver.FiredShots.Clear();
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowOuterPos, Quaternion.identity, out bowIn, out strIn);
                strIn.Position = bowOuterPos + driver.Profile.GetLocalDrawnNockPosition(0.40f);
                for (int f = 0; f < 20; f++)
                {
                    driver.Step(bowIn, strIn, dt, headPos: headPos);
                }

                bowIn.HasValidPosition = false;
                bowIn.HasEstimatedPosition = true;
                WeaponFrameOutput bowLocked = default;
                for (int f = 0; f < 42; f++) // 0.525s > 0.50s
                {
                    bowLocked = driver.Step(bowIn, strIn, dt, headPos: headPos);
                }

                Assert.AreEqual(TrackingState.FullLoss, bowLocked.LeftHand.TrackingState);
                Assert.IsTrue(bowLocked.Weapon.IsSafetyLocked);

                strIn.GripValue = 0f;
                WeaponFrameOutput bowBlockedShot = driver.Step(bowIn, strIn, dt, headPos: headPos);
                Assert.IsFalse(bowBlockedShot.Shot.HasShot);
                Assert.AreEqual(0, driver.FiredShots.Count);

                // 1b. Bow hand inside cheek zone (25cm from head <= 35cm): 4.9s fires, 5.1s locks
                Vector3 bowCheekPos = new Vector3(200f, 26.56f, 119.70f); // 25.3cm from headPos
                Assert.LessOrEqual(Vector3.Distance(bowCheekPos, headPos), 0.35f);
                driver.Controller.Session.ResetSession();
                driver.FiredShots.Clear();
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowCheekPos, Quaternion.identity, out bowIn, out strIn);
                strIn.Position = bowCheekPos + driver.Profile.GetLocalDrawnNockPosition(0.40f);
                for (int f = 0; f < 20; f++)
                {
                    driver.Step(bowIn, strIn, dt, headPos: headPos);
                }

                bowIn.HasValidPosition = false;
                bowIn.HasEstimatedPosition = true;
                for (int f = 0; f < 98; f++) // 4.90s <= 5.0s
                {
                    WeaponFrameOutput o = driver.Step(bowIn, strIn, dt: 0.05f, headPos: headPos);
                    Assert.IsFalse(o.Weapon.IsSafetyLocked);
                }

                strIn.GripValue = 0f;
                WeaponFrameOutput bowCheekShot = driver.Step(bowIn, strIn, dt: 0.01f, headPos: headPos);
                Assert.IsTrue(bowCheekShot.Shot.HasShot);
                Assert.AreEqual(1, driver.FiredShots.Count);

                // 2. Occluded string hand estimated speed > 3m/s falls back to head-relative over 0.1s, then fires visible pose
                driver.Controller.Session.ResetSession();
                driver.FiredShots.Clear();
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowOuterPos, Quaternion.identity, out bowIn, out strIn);
                Vector3 cheekDrawPos = bowOuterPos + driver.Profile.GetLocalDrawnNockPosition(0.50f);
                Assert.LessOrEqual(Vector3.Distance(cheekDrawPos, headPos), 0.35f);
                strIn.Position = cheekDrawPos;
                for (int f = 0; f < 20; f++)
                {
                    driver.Step(bowIn, strIn, dt, headPos: headPos);
                }

                // Occlude string hand and slowly move +12cm sideways (1.2 m/s <= 3.0 m/s)
                strIn.HasValidPosition = false;
                strIn.HasEstimatedPosition = true;
                WeaponFrameOutput slowEst = default;
                for (int f = 1; f <= 10; f++)
                {
                    strIn.Position = cheekDrawPos + Vector3.right * (0.012f * f);
                    slowEst = driver.Step(bowIn, strIn, dt, headPos: headPos);
                }

                Assert.AreEqual(TrackingState.BriefOcclusion, slowEst.RightHand.TrackingState);
                Assert.AreEqual(cheekDrawPos.x + 0.12f, slowEst.RightHand.ActualPosition.x, 0.005f);

                // Spike estimated speed to 4.0 m/s (> 3.0 m/s) within 30cm -> blends back to cheekDrawPos over 0.10s (8 frames)
                WeaponFrameOutput spikeOut = default;
                for (int f = 1; f <= 8; f++)
                {
                    float xOff = (f % 2 == 1) ? 0.17f : 0.12f; // 0.05m / 0.0125s = 4.0 m/s
                    strIn.Position = cheekDrawPos + Vector3.right * xOff;
                    spikeOut = driver.Step(bowIn, strIn, dt, headPos: headPos);
                    if (f == 1)
                    {
                        Assert.Greater(spikeOut.RightHand.ActualPosition.x, cheekDrawPos.x + 0.04f);
                    }
                }

                Assert.AreEqual(cheekDrawPos.x, spikeOut.RightHand.ActualPosition.x, 0.002f);

                // Release while still within cheek 5s limit -> fires exact visible pose!
                strIn.GripValue = 0f;
                WeaponFrameOutput shotOut = driver.Step(bowIn, strIn, dt, headPos: headPos);
                Assert.IsTrue(shotOut.Shot.HasShot);
                Assert.AreEqual(1, driver.FiredShots.Count);
                Assert.LessOrEqual(Vector3.Distance(shotOut.Weapon.ArrowTipPosition, driver.FiredShots[0].TipPosition), 0.0001f);
                Assert.LessOrEqual(Vector3.Angle(shotOut.Weapon.ArrowDirection, driver.FiredShots[0].Direction), 0.01f);
            }
            finally
            {
                driver.Dispose();
            }
        }
    }
}

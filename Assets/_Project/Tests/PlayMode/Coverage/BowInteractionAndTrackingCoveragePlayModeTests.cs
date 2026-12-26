using System.Collections;
using System.Collections.Generic;
using BowSimulator.Tests.PlayMode.Weapons;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Coverage
{
    public sealed class BowInteractionAndTrackingCoveragePlayModeTests
    {
        [UnityTest]
        public IEnumerator A2_CenterPlaneDeadzoneAnd0Point3sRenockCooldown_InPlayMode()
        {
            HandSide[] bowHands = { HandSide.Left, HandSide.Right };
            foreach (HandSide bowHand in bowHands)
            {
                PlayModeWeaponDriver driver = new PlayModeWeaponDriver();
                try
                {
                    yield return null;

                    HandSide strHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                    NockSide expectedBowHandSide = bowHand == HandSide.Left ? NockSide.Left : NockSide.Right;
                    Vector3 bowPos = new Vector3(140f, 20f, 10f);
                    Vector3 restNock = bowPos + driver.Profile.GetLocalRestingNockPosition();
                    Vector3 arrowStart = restNock + Vector3.right * 0.25f;

                    List<GrabCandidate> bowCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) };
                    List<GrabCandidate> strCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 2, arrowStart, true) };
                    HandFrameInput bowIn = HandFrameInput.CreateConnected(bowPos, Quaternion.identity, 0f, grabCandidates: bowCands);
                    HandFrameInput strIn = HandFrameInput.CreateConnected(arrowStart, Quaternion.identity, 0f, grabCandidates: strCands);
                    driver.StepByRole(bowHand, bowIn, strIn);

                    bowIn.GripValue = 0.85f;
                    strIn.GripValue = 0.85f;
                    driver.StepByRole(bowHand, bowIn, strIn);
                    bowCands.Clear();
                    strCands.Clear();

                    // Place midpoint 0.45cm on opposite side (within 0.5cm deadzone) -> must match bow hand side (§3.2).
                    float oppositeSign = bowHand == HandSide.Left ? 1f : -1f;
                    float withinDeadzone = driver.Config.NockCenterPlaneDeadzoneMeters - 0.0005f;
                    Vector3 deadzoneNock = restNock + Vector3.right * (oppositeSign * withinDeadzone);
                    strIn.Position = deadzoneNock;
                    strIn.HasExplicitArrowPose = true;
                    strIn.ArrowNockPosition = deadzoneNock;
                    strIn.ArrowForward = Vector3.forward;

                    WeaponFrameOutput nocked = driver.StepByRole(bowHand, bowIn, strIn);
                    Assert.IsTrue(nocked.Events.HasArrowNocked);
                    Assert.AreEqual(expectedBowHandSide, nocked.Weapon.NockSide);

                    // Retrieve arrow
                    strIn.Position = restNock + Vector3.forward * (driver.Config.RetrieveForwardMeters + 0.005f);
                    strIn.ArrowNockPosition = strIn.Position;
                    WeaponFrameOutput retOut = driver.StepByRole(bowHand, bowIn, strIn);
                    Assert.IsTrue(retOut.Events.HasArrowRetrieved);
                    Assert.AreEqual(HandState.HoldingArrow, driver.Controller.Session.GetHandState(strHand));

                    // Return inside nock zone on opposite side (> 0.5cm) -> blocked until 0.3s cooldown expires (§3.3).
                    Vector3 oppositeNock = restNock + Vector3.right * (oppositeSign * (driver.Config.NockCenterPlaneDeadzoneMeters + 0.01f));
                    strIn.Position = oppositeNock;
                    strIn.ArrowNockPosition = oppositeNock;

                    float cooldown = driver.Config.RetrieveRenockCooldownSeconds;
                    float dt = PlayModeWeaponDriver.FixedDeltaTime;
                    int blockedSteps = Mathf.FloorToInt((cooldown - 0.001f) / dt);
                    for (int f = 0; f < blockedSteps; f++)
                    {
                        WeaponFrameOutput blocked = driver.StepByRole(bowHand, bowIn, strIn, dt: dt);
                        Assert.IsFalse(blocked.Events.HasArrowNocked, "Re-nocked before 0.3s cooldown finished.");
                    }

                    float remain = cooldown - blockedSteps * dt;
                    WeaponFrameOutput renocked = driver.StepByRole(bowHand, bowIn, strIn, dt: remain + 0.001f);
                    Assert.IsTrue(renocked.Events.HasArrowNocked);
                    NockSide expectedOppositeSide = bowHand == HandSide.Left ? NockSide.Right : NockSide.Left;
                    Assert.AreEqual(expectedOppositeSide, renocked.Weapon.NockSide);
                }
                finally
                {
                    driver.Dispose();
                }
            }
        }

        [UnityTest]
        public IEnumerator A3_BowHandoffRejection_ArrowQuiverStringAndLoadedBow_InPlayMode()
        {
            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(leftMode: GripMode.Hold, rightMode: GripMode.Toggle);
            try
            {
                yield return null;

                Vector3 pos = new Vector3(145f, 20f, 10f);
                List<GrabCandidate> lCands = new List<GrabCandidate>();
                List<GrabCandidate> rCands = new List<GrabCandidate>();
                HandFrameInput left = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: lCands);
                HandFrameInput right = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: rCands);
                driver.Step(left, right);

                // Left grabs bow; Right grabs quiver -> handoff rejected
                lCands.Add(new GrabCandidate(GrabCandidateKind.GroundBow, 1, pos, true));
                rCands.Add(new GrabCandidate(GrabCandidateKind.GroundQuiver, 2, pos, true));
                left.GripValue = 0.85f;
                right.GripValue = 0.85f;
                driver.Step(left, right);
                lCands.Clear();
                rCands.Clear();
                right.GripValue = 0f;
                driver.Step(left, right);

                Assert.AreEqual(HandState.HoldingBow, driver.Controller.Session.GetHandState(HandSide.Left));
                Assert.AreEqual(HandState.HoldingQuiver, driver.Controller.Session.GetHandState(HandSide.Right));

                rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                right.GripValue = 0.85f; // Toggle releases quiver, consumes new press, must NOT receive bow
                WeaponFrameOutput quiverReject = driver.Step(left, right);
                rCands.Clear();
                Assert.IsFalse(quiverReject.Events.HasBowHandedOff);
                Assert.AreEqual(HandState.HoldingBow, driver.Controller.Session.GetHandState(HandSide.Left));

                // Right grabs empty string -> handoff rejected even when Left releases bow (H6 drops bow)
                right.GripValue = 0f;
                driver.Step(left, right);
                Vector3 restNock = pos + driver.Profile.GetLocalRestingNockPosition();
                right.Position = restNock;
                rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowString, 3, restNock, true));
                right.GripValue = 0.85f;
                driver.Step(left, right);
                rCands.Clear();
                Assert.AreEqual(HandState.HoldingString, driver.Controller.Session.GetHandState(HandSide.Right));

                right.Position = pos;
                right.GripValue = 0f;
                driver.Step(left, right);
                rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                left.GripValue = 0f;
                WeaponFrameOutput stringReject = driver.Step(left, right);
                rCands.Clear();
                Assert.IsFalse(stringReject.Events.HasBowHandedOff);
                Assert.IsTrue(stringReject.Events.HasDroppedBow);
                Assert.IsTrue(stringReject.Events.HasStringReleasedEmpty);

                // Loaded bow (nocked arrow) -> handoff rejected, bow release drops bow + arrow (H7)
                driver.Controller.Session.ResetSession();
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, pos, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                strIn.GrabCandidates = rCands;
                bowIn.GripValue = 0f;
                WeaponFrameOutput loadedReject = driver.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsFalse(loadedReject.Events.HasBowHandedOff);
                Assert.IsFalse(loadedReject.Shot.HasShot);
                Assert.IsTrue(loadedReject.Events.HasDroppedBow);
                Assert.IsTrue(loadedReject.Events.HasDroppedArrow);
            }
            finally
            {
                driver.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator A4_UnalignedStatesRotationAndDrawingMoveRotate_WithRealPhysicsObstacleQuery_InPlayMode()
        {
            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(
                obstacleQuery: new PhysicsWeaponObstacleQuery());
            try
            {
                yield return new WaitForFixedUpdate();

                float dt = PlayModeWeaponDriver.FixedDeltaTime;
                Vector3 basePos = new Vector3(160f, 30f, 60f);

                // 1. All four unaligned states (Empty, HoldingBow, HoldingArrow, HoldingQuiver): 2m/s + 360 deg/s
                HandState[] states = { HandState.Empty, HandState.HoldingBow, HandState.HoldingArrow, HandState.HoldingQuiver };
                foreach (HandState state in states)
                {
                    driver.Controller.Session.ResetSession();
                    List<GrabCandidate> lCands = new List<GrabCandidate>();
                    HandFrameInput left = HandFrameInput.CreateConnected(basePos, Quaternion.identity, 0f, grabCandidates: lCands);
                    HandFrameInput right = HandFrameInput.CreateConnected(basePos + Vector3.right * 0.4f, Quaternion.identity, 0f);
                    driver.Step(left, right, dt);

                    if (state != HandState.Empty)
                    {
                        GrabCandidateKind kind = state == HandState.HoldingBow
                            ? GrabCandidateKind.GroundBow
                            : state == HandState.HoldingArrow
                                ? GrabCandidateKind.DroppedArrow
                                : GrabCandidateKind.GroundQuiver;
                        lCands.Add(new GrabCandidate(kind, 1, basePos, true));
                        left.GripValue = 0.85f;
                        driver.Step(left, right, dt);
                        lCands.Clear();
                    }

                    Assert.AreEqual(state, driver.Controller.Session.GetHandState(HandSide.Left));

                    for (int f = 1; f <= 20; f++)
                    {
                        float t = f * dt;
                        left.Position = basePos + new Vector3(2.0f * t, 0f, 0f);
                        left.Rotation = Quaternion.Euler(0f, 360f * t, 0f);
                        right.Position = basePos + new Vector3(0.4f + 2.0f * t, 0f, 0f);
                        right.Rotation = left.Rotation;

                        WeaponFrameOutput outUnaligned = driver.Step(left, right, dt);
                        Assert.LessOrEqual(Vector3.Distance(outUnaligned.LeftHand.VirtualPosition, left.Position), 0.001f);
                        Assert.LessOrEqual(Quaternion.Angle(outUnaligned.LeftHand.VirtualRotation, left.Rotation), 0.1f);
                        Assert.IsFalse(outUnaligned.LeftHand.IsGhostControllerVisible);
                    }
                }

                // 2. Drawing state with real physics query: 2m/s movement + 360 deg/s rotation -> both hands <= 1mm
                driver.Controller.Session.ResetSession();
                Vector3 localDraw = driver.Profile.GetLocalDrawnNockPosition(0.35f);
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, basePos, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                strIn.Position = basePos + localDraw;
                for (int f = 0; f < 20; f++)
                {
                    driver.StepByRole(HandSide.Left, bowIn, strIn, dt);
                }

                for (int f = 1; f <= 30; f++)
                {
                    float t = f * dt;
                    Quaternion yaw = Quaternion.Euler(0f, 360f * t, 0f);
                    Vector3 bowWorld = basePos + Vector3.forward * (2.0f * t) + yaw * new Vector3(0f, 0f, 0.30f);
                    Vector3 strWorld = bowWorld + yaw * localDraw;
                    bowIn.Position = bowWorld;
                    bowIn.Rotation = yaw;
                    strIn.Position = strWorld;
                    strIn.Rotation = yaw;

                    WeaponFrameOutput drawOut = driver.StepByRole(HandSide.Left, bowIn, strIn, dt);
                    Assert.LessOrEqual(Vector3.Distance(drawOut.LeftHand.VirtualPosition, bowWorld), 0.001f);
                    Assert.LessOrEqual(Vector3.Distance(drawOut.RightHand.VirtualPosition, strWorld), 0.001f);
                    Assert.IsFalse(drawOut.LeftHand.IsGhostControllerVisible);
                    Assert.IsFalse(drawOut.RightHand.IsGhostControllerVisible);
                }
            }
            finally
            {
                driver.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator A5_GhostController0Point1sFade_RealPhysicsWallAndOverdraw_InPlayMode()
        {
            Vector3 origin = new Vector3(170f, 25f, 80f);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "A5_GhostFadeWall";
            // Wall front face at origin.z + 0.10m
            wall.transform.position = origin + new Vector3(0f, 0f, 0.20f);
            wall.transform.localScale = new Vector3(2f, 2f, 0.20f);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();

            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(
                obstacleQuery: new PhysicsWeaponObstacleQuery());
            try
            {
                float dt = PlayModeWeaponDriver.FixedDeltaTime; // 0.0125s -> 8 frames = 0.10s

                // 1. Real physics wall blocks empty left hand (radius 4cm + 2mm skin -> stops at +0.058m)
                HandFrameInput left = HandFrameInput.CreateConnected(origin, Quaternion.identity, 0f);
                HandFrameInput right = HandFrameInput.CreateConnected(origin + Vector3.right * 0.4f, Quaternion.identity, 0f);
                WeaponFrameOutput startOut = driver.Step(left, right, dt);
                Assert.AreEqual(0f, startOut.LeftHand.GhostControllerAlpha, 1e-5f);

                // Push actual hand to +0.12m (offset = 0.062m > 0.05m) -> 0 -> 1 fade over 8 frames (0.10s)
                left.Position = origin + new Vector3(0f, 0f, 0.12f);
                WeaponFrameOutput wallOut = default;
                for (int f = 1; f <= 8; f++)
                {
                    wallOut = driver.Step(left, right, dt);
                    Assert.IsTrue(wallOut.LeftHand.IsGhostControllerVisible);
                    Assert.Greater(wallOut.LeftHand.HandOffsetMeters, driver.Config.GhostShowOffsetMeters);
                    Assert.AreEqual(f * 0.125f, wallOut.LeftHand.GhostControllerAlpha, 1e-3f, $"Wall fade-in mismatch at frame {f}.");
                }

                Assert.AreEqual(1.0f, wallOut.LeftHand.GhostControllerAlpha, 1e-4f);

                // Pull hand free from wall to +0.04m (offset = 0m < 0.03m) -> 1 -> 0 fade over 8 frames (0.10s)
                left.Position = origin + new Vector3(0f, 0f, 0.04f);
                for (int f = 1; f <= 8; f++)
                {
                    wallOut = driver.Step(left, right, dt);
                    Assert.IsFalse(wallOut.LeftHand.IsGhostControllerVisible);
                    Assert.AreEqual(1f - f * 0.125f, wallOut.LeftHand.GhostControllerAlpha, 1e-3f, $"Wall fade-out mismatch at frame {f}.");
                }

                Assert.AreEqual(0.0f, wallOut.LeftHand.GhostControllerAlpha, 1e-4f);

                // 2. Over-draw beyond 55cm triggers 0.10s fade in & out without wall blocking
                wall.transform.position = origin + new Vector3(0f, 0f, 20f);
                Physics.SyncTransforms();
                yield return new WaitForFixedUpdate();

                driver.Controller.Session.ResetSession();
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, origin, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                strIn.Position = origin + driver.Profile.GetLocalDrawnNockPosition(0.55f);
                int settleFrames = Mathf.CeilToInt(driver.Config.AlignmentBlendSeconds / dt)
                    + Mathf.CeilToInt(driver.Config.GhostFadeDurationSeconds / dt);
                WeaponFrameOutput settledOut = default;
                for (int f = 0; f < settleFrames; f++)
                {
                    settledOut = driver.StepByRole(HandSide.Left, bowIn, strIn, dt);
                }

                Assert.IsFalse(settledOut.RightHand.IsGhostControllerVisible);
                Assert.AreEqual(0f, settledOut.RightHand.GhostControllerAlpha, 1e-4f);

                strIn.Position = origin + driver.Profile.GetLocalDrawnNockPosition(0.61f); // +6cm over-draw
                for (int f = 1; f <= 8; f++)
                {
                    WeaponFrameOutput overIn = driver.StepByRole(HandSide.Left, bowIn, strIn, dt);
                    Assert.IsTrue(overIn.RightHand.IsGhostControllerVisible);
                    Assert.IsFalse(overIn.Weapon.IsWallBlocked);
                    Assert.AreEqual(f * 0.125f, overIn.RightHand.GhostControllerAlpha, 1e-3f);
                }

                strIn.Position = origin + driver.Profile.GetLocalDrawnNockPosition(0.57f); // +2cm (< 3cm)
                for (int f = 1; f <= 8; f++)
                {
                    WeaponFrameOutput overOut = driver.StepByRole(HandSide.Left, bowIn, strIn, dt);
                    Assert.IsFalse(overOut.RightHand.IsGhostControllerVisible);
                    Assert.AreEqual(1f - f * 0.125f, overOut.RightHand.GhostControllerAlpha, 1e-3f);
                }
            }
            finally
            {
                driver.Dispose();
                Object.Destroy(wall);
            }
        }

        [UnityTest]
        public IEnumerator N9_4_And_N9_10_EdgeAlignmentAndMidRecoveryVisiblePosePrecision_InPlayMode()
        {
            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(
                obstacleQuery: new PhysicsWeaponObstacleQuery());
            try
            {
                yield return new WaitForFixedUpdate();

                float dt = PlayModeWeaponDriver.FixedDeltaTime;
                Vector3 bowPos = new Vector3(180f, 25f, 100f);
                Vector3 restNock = bowPos + driver.Profile.GetLocalRestingNockPosition();

                // Part 1 (N9-4): Nock at 3.95cm radius + 34.5 deg angle edge, pull past 5% at 80Hz -> <= 4 deg/frame, 0 retrieves
                Vector3 arrowStart = restNock + Vector3.right * 0.25f;
                List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) };
                List<GrabCandidate> rCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 2, arrowStart, true) };
                HandFrameInput bowIn = HandFrameInput.CreateConnected(bowPos, Quaternion.identity, 0f, grabCandidates: lCands);
                HandFrameInput strIn = HandFrameInput.CreateConnected(arrowStart, Quaternion.identity, 0f, grabCandidates: rCands);
                driver.Step(bowIn, strIn, dt);

                bowIn.GripValue = 0.85f;
                strIn.GripValue = 0.85f;
                driver.Step(bowIn, strIn, dt);
                lCands.Clear();
                rCands.Clear();

                float behind = 0.018f;
                float radial = Mathf.Sqrt(0.0395f * 0.0395f - behind * behind);
                Vector3 edgeNock = restNock + Vector3.right * radial - Vector3.forward * behind;
                strIn.Position = edgeNock;
                strIn.HasExplicitArrowPose = true;
                strIn.ArrowNockPosition = edgeNock;
                strIn.ArrowForward = (Quaternion.Euler(0f, 34.5f, 0f) * Vector3.forward).normalized;

                WeaponFrameOutput nocked = driver.Step(bowIn, strIn, dt);
                Assert.IsTrue(nocked.Events.HasArrowNocked);

                strIn.Position = restNock + Vector3.right * radial - Vector3.forward * (0.55f * 0.08f);
                Quaternion prevRot = nocked.Weapon.BowRotation;
                for (int f = 0; f < 25; f++)
                {
                    WeaponFrameOutput alignOut = driver.Step(bowIn, strIn, dt);
                    Assert.IsFalse(alignOut.Events.HasArrowRetrieved);
                    Assert.LessOrEqual(Quaternion.Angle(prevRot, alignOut.Weapon.BowRotation), 4.0f);
                    prevRot = alignOut.Weapon.BowRotation;
                }

                Assert.AreEqual(HandState.Drawing, driver.Controller.Session.GetHandState(HandSide.Right));

                // Part 2 (N9-10): Full draw -> lock -> opposite 9cm offset -> unlock -> release at exact 0.05s -> exact match to visible pose
                Vector3 fullDrawPos = bowPos + driver.Profile.GetLocalDrawnNockPosition(0.55f);
                strIn.Position = fullDrawPos;
                for (int f = 0; f < 20; f++)
                {
                    driver.Step(bowIn, strIn, dt);
                }

                WeaponFrameOutput locked = driver.Step(bowIn, strIn, dt, isMenuOpen: true);
                Assert.IsTrue(locked.Weapon.IsSafetyLocked);

                bowIn.Position = bowPos + new Vector3(0.09f, 0f, 0f);
                strIn.Position = fullDrawPos + new Vector3(-0.09f, 0f, 0f);

                bool hasUnlocked = false;
                for (int f = 1; f <= 20; f++)
                {
                    WeaponFrameOutput step = driver.Step(bowIn, strIn, dt, isMenuOpen: false);
                    if (!step.Weapon.IsSafetyLocked)
                    {
                        Assert.AreEqual(16, f);
                        Assert.IsTrue(step.Weapon.IsRecoveringPose);
                        hasUnlocked = true;
                        break;
                    }
                }

                Assert.IsTrue(hasUnlocked);

                // Frames 2 and 3 of 0.1s recovery blend (0.025s, 0.0375s)
                for (int b = 2; b <= 3; b++)
                {
                    WeaponFrameOutput mid = driver.Step(bowIn, strIn, dt);
                    Assert.IsTrue(mid.Weapon.IsRecoveringPose);
                    Assert.IsFalse(mid.Events.HasArrowRetrieved);
                }

                // Frame 4 (exact 0.05s): release -> OnArrowFired event matches release-frame Weapon pose to <= 0.1mm & <= 0.01 deg!
                strIn.GripValue = 0f;
                WeaponFrameOutput shotOut = driver.Step(bowIn, strIn, dt);
                Assert.IsTrue(shotOut.Shot.HasShot);
                Assert.AreEqual(1, driver.FiredShots.Count);
                Assert.IsFalse(shotOut.Events.HasArrowRetrieved);

                ArrowShotResult fired = driver.FiredShots[0];
                Assert.LessOrEqual(Vector3.Distance(shotOut.Weapon.ArrowTipPosition, fired.TipPosition), 0.0001f);
                Assert.LessOrEqual(Vector3.Distance(shotOut.Weapon.NockPosition, fired.NockPosition), 0.0001f);
                Assert.LessOrEqual(Vector3.Angle(shotOut.Weapon.ArrowDirection, fired.Direction), 0.01f);
                Assert.AreEqual(shotOut.Weapon.PredictedSpeedMetersPerSecond, fired.InitialSpeedMetersPerSecond, 0.001f);
                Assert.Greater(Vector3.Distance(fired.NockPosition, locked.Weapon.NockPosition), 0.02f);
                Assert.Greater(Vector3.Distance(fired.NockPosition, strIn.Position), 0.02f);
            }
            finally
            {
                driver.Dispose();
            }
        }
    }
}

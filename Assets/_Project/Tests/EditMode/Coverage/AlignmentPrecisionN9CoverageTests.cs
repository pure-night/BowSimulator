using System.Collections.Generic;
using BowSimulator.Tests.EditMode.Weapons;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Coverage
{
    public sealed class AlignmentPrecisionN9CoverageTests
    {
        private static readonly int[] DrawSettingsCm = { 45, 55, 70 };

        [Test]
        public void N9_4_NockRangeEdge_4cmRadiusAnd35DegAngle_At80Hz_MaxStepAtMost4DegAndZeroRetrieves()
        {
            Vector3[] lateralDirections =
            {
                Vector3.right,
                Vector3.left,
                Vector3.up,
                Vector3.down,
                new Vector3(1f, 1f, 0f).normalized
            };
            Vector3[] tiltAxes =
            {
                Vector3.up,
                Vector3.down,
                Vector3.left,
                Vector3.right,
                new Vector3(-1f, 1f, 0f).normalized
            };

            float dt80 = WeaponTestHarness.DefaultDeltaTime;

            foreach (int cm in DrawSettingsCm)
            {
                float maxDraw = cm * 0.01f;
                for (int d = 0; d < lateralDirections.Length; d++)
                {
                    WeaponTestHarness harness = new WeaponTestHarness(personalMaxDrawCm: cm);
                    try
                    {
                        Vector3 bowPos = Vector3.zero;
                        Quaternion bowRot = Quaternion.identity;
                        Vector3 restingNock = bowPos + bowRot * harness.Profile.GetLocalRestingNockPosition();

                        float behindLimit = Mathf.Min(
                            harness.Config.NockMaxBehindMeters,
                            maxDraw * BowInteractionConfig.FixedNockMaxBehindDrawRatio);
                        float behind = behindLimit - 0.001f;
                        float edgeRadius = harness.Config.NockSnapRadiusMeters - 0.0005f; // 3.95cm <= 4cm
                        float radial = Mathf.Sqrt(Mathf.Max(0f, edgeRadius * edgeRadius - behind * behind));

                        Vector3 edgeNockPos = restingNock + lateralDirections[d] * radial - Vector3.forward * behind;
                        Vector3 edgeArrowForward = (Quaternion.AngleAxis(harness.Config.NockMaxAngleDegrees - 0.5f, tiltAxes[d]) * Vector3.forward).normalized;

                        // Setup bow in left hand and arrow in right hand, then move arrow to nock envelope edge.
                        Vector3 arrowStart = restingNock + Vector3.right * 0.25f;
                        List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) };
                        List<GrabCandidate> rCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 2, arrowStart, true) };
                        HandFrameInput bowIn = HandFrameInput.CreateConnected(bowPos, bowRot, 0f, grabCandidates: lCands);
                        HandFrameInput strIn = HandFrameInput.CreateConnected(arrowStart, bowRot, 0f, grabCandidates: rCands);
                        harness.Step(bowIn, strIn, dt80);

                        bowIn.GripValue = 0.85f;
                        strIn.GripValue = 0.85f;
                        harness.Step(bowIn, strIn, dt80);
                        lCands.Clear();
                        rCands.Clear();

                        strIn.Position = edgeNockPos;
                        strIn.HasExplicitArrowPose = true;
                        strIn.ArrowNockPosition = edgeNockPos;
                        strIn.ArrowForward = edgeArrowForward;
                        WeaponFrameOutput nocked = harness.Step(bowIn, strIn, dt80);
                        Assert.IsTrue(nocked.Events.HasArrowNocked, $"Failed to nock at envelope edge dir={d}, cm={cm}.");
                        Assert.AreEqual(HandState.ArrowNocked, harness.Session.GetHandState(HandSide.Right));

                        // Pull back past 5% draw from the nock envelope edge at 80Hz -> <= 4 deg/frame, 0 retrieves, enters Drawing.
                        float drawPast5 = maxDraw * 0.08f;
                        strIn.Position = restingNock + lateralDirections[d] * radial - Vector3.forward * drawPast5;

                        Quaternion prevRot = nocked.Weapon.BowRotation;
                        bool hasEnteredDrawing = false;
                        for (int f = 0; f < 25; f++)
                        {
                            WeaponFrameOutput stepOut = harness.Step(bowIn, strIn, dt80);
                            Assert.IsFalse(stepOut.Events.HasArrowRetrieved, $"Unexpected retrieve at edge dir={d}, cm={cm}, frame={f}.");
                            float stepDeg = Quaternion.Angle(prevRot, stepOut.Weapon.BowRotation);
                            Assert.LessOrEqual(stepDeg, 4.0f, $"Bow alignment step {stepDeg:F3} deg exceeded 4 deg/frame (cm={cm}, dir={d}, f={f}).");
                            prevRot = stepOut.Weapon.BowRotation;
                            if (harness.Session.GetHandState(HandSide.Right) == HandState.Drawing)
                            {
                                hasEnteredDrawing = true;
                            }
                        }

                        Assert.IsTrue(hasEnteredDrawing, $"Failed to enter Drawing from nock edge (cm={cm}, dir={d}).");
                    }
                    finally
                    {
                        harness.Dispose();
                    }
                }
            }
        }

        [Test]
        public void N9_10_LockUnlockWithOpposite9cmOffsets_Exact0Point1sBlendAndPrecisionVisiblePoseFireAt0Point05s()
        {
            float[] drawFractions = { 0.50f, 1.00f };
            float dt80 = WeaponTestHarness.DefaultDeltaTime; // 0.0125s -> 8 frames = 0.10s, 4 frames = 0.05s

            foreach (int cm in DrawSettingsCm)
            {
                foreach (float frac in drawFractions)
                {
                    // Subtest A: Hold through full 0.10s recovery blend -> verifies exact 0.1s duration, monotonic interpolation, 0 retrieves, <= 1mm convergence.
                    WeaponTestHarness fullBlendHarness = new WeaponTestHarness(personalMaxDrawCm: cm);
                    try
                    {
                        Vector3 bowPos = Vector3.zero;
                        Vector3 drawPos = fullBlendHarness.Profile.GetLocalDrawnNockPosition(cm * 0.01f * frac);
                        SetupLockedOpposite9cmState(
                            fullBlendHarness,
                            bowPos,
                            drawPos,
                            dt80,
                            out HandFrameInput bowIn,
                            out HandFrameInput strIn,
                            out WeaponFrameOutput lockedOut);

                        WeaponFrameOutput firstUnlocked = StepUntilFirstUnlock(fullBlendHarness, bowIn, strIn, dt80, out int holdFrames);
                        Assert.AreEqual(16, holdFrames, "Expected unlock on exact 0.20s (16 frames at 80Hz).");
                        Assert.IsFalse(firstUnlocked.Weapon.IsSafetyLocked);
                        Assert.IsTrue(firstUnlocked.Weapon.IsRecoveringPose);
                        Assert.IsFalse(firstUnlocked.Events.HasArrowRetrieved);

                        float prevGripDistToTarget = Vector3.Distance(lockedOut.Weapon.GripPosition, bowIn.Position);
                        float firstGripDistToTarget = Vector3.Distance(firstUnlocked.Weapon.GripPosition, bowIn.Position);
                        Assert.Less(firstGripDistToTarget, prevGripDistToTarget);
                        Assert.Greater(firstGripDistToTarget, 0.05f, "Grip should not snap on unlock frame.");
                        prevGripDistToTarget = firstGripDistToTarget;

                        // Frames 2..7 of 0.10s blend (0.025s..0.0875s): still blending, monotonically approaching target, 0 retrieves
                        for (int b = 2; b <= 7; b++)
                        {
                            WeaponFrameOutput mid = fullBlendHarness.StepByRole(HandSide.Left, bowIn, strIn, dt80);
                            Assert.IsTrue(mid.Weapon.IsRecoveringPose, $"Expected recovery blend active at frame {b}/8.");
                            Assert.IsFalse(mid.Events.HasArrowRetrieved);
                            float curDist = Vector3.Distance(mid.Weapon.GripPosition, bowIn.Position);
                            Assert.Less(curDist, prevGripDistToTarget);
                            prevGripDistToTarget = curDist;
                        }

                        // Frame 8 (0.1000s): blend completes, converges within 1mm of target aligned pose
                        // (§3.4: when opposite 9cm offsets at 100% draw exceed personal max draw, nock clamps along the grip-to-string line at max draw).
                        WeaponFrameOutput completed = fullBlendHarness.StepByRole(HandSide.Left, bowIn, strIn, dt80);
                        Assert.IsFalse(completed.Weapon.IsRecoveringPose, "Expected 0.1s recovery blend to finish at frame 8 (0.10s).");
                        Assert.IsFalse(completed.Events.HasArrowRetrieved);
                        Assert.LessOrEqual(Vector3.Distance(completed.Weapon.GripPosition, bowIn.Position), 0.001f);

                        float maxDrawMeters = cm * 0.01f;
                        float actualTwoHandDraw = BowAlignmentSolver.ComputeTwoHandDrawDistance(
                            bowIn.Position,
                            strIn.Position,
                            fullBlendHarness.Profile);
                        if (actualTwoHandDraw <= maxDrawMeters + 1e-5f)
                        {
                            Assert.LessOrEqual(Vector3.Distance(completed.Weapon.NockPosition, strIn.Position), 0.001f);
                        }
                        else
                        {
                            Assert.AreEqual(maxDrawMeters, completed.Weapon.DrawDistanceMeters, 0.001f);
                            float maxGripToNock = fullBlendHarness.Profile.GetLocalDrawnNockPosition(maxDrawMeters).magnitude;
                            Vector3 expectedClampedNock = bowIn.Position + (strIn.Position - bowIn.Position).normalized * maxGripToNock;
                            Assert.LessOrEqual(Vector3.Distance(completed.Weapon.NockPosition, expectedClampedNock), 0.001f);
                        }
                    }
                    finally
                    {
                        fullBlendHarness.Dispose();
                    }

                    // Subtest B: Release at exact 0.05s into 0.10s recovery -> shot matches release-frame visible pose to <= 0.1mm & <= 0.01 deg!
                    WeaponTestHarness midShotHarness = new WeaponTestHarness(personalMaxDrawCm: cm);
                    try
                    {
                        Vector3 bowPos = Vector3.zero;
                        Vector3 drawPos = midShotHarness.Profile.GetLocalDrawnNockPosition(cm * 0.01f * frac);
                        SetupLockedOpposite9cmState(
                            midShotHarness,
                            bowPos,
                            drawPos,
                            dt80,
                            out HandFrameInput bowIn,
                            out HandFrameInput strIn,
                            out WeaponFrameOutput lockedOut);

                        WeaponFrameOutput firstUnlocked = StepUntilFirstUnlock(midShotHarness, bowIn, strIn, dt80, out _);
                        Assert.IsTrue(firstUnlocked.Weapon.IsRecoveringPose);

                        // Advance frames 2 and 3 (0.025s, 0.0375s)
                        for (int b = 2; b <= 3; b++)
                        {
                            WeaponFrameOutput step = midShotHarness.StepByRole(HandSide.Left, bowIn, strIn, dt80);
                            Assert.IsTrue(step.Weapon.IsRecoveringPose);
                            Assert.IsFalse(step.Events.HasArrowRetrieved);
                        }

                        // Frame 4 (exact 0.0500s): release string hand -> fires exact release-frame visible pose!
                        strIn.GripValue = 0f;
                        WeaponFrameOutput shotOut = midShotHarness.StepByRole(HandSide.Left, bowIn, strIn, dt80);

                        Assert.IsTrue(shotOut.Shot.HasShot, $"Expected 1 shot at 0.05s recovery (cm={cm}, frac={frac}).");
                        Assert.IsFalse(shotOut.Events.HasArrowRetrieved);

                        // Sub-millimeter & sub-0.01-degree match against same-frame visible weapon pose (§3.7, §6.6, N9-10)
                        Assert.LessOrEqual(
                            Vector3.Distance(shotOut.Weapon.ArrowTipPosition, shotOut.Shot.TipPosition),
                            0.0001f,
                            "Shot tip position must match visible release-frame tip position within 0.1mm.");
                        Assert.LessOrEqual(
                            Vector3.Distance(shotOut.Weapon.NockPosition, shotOut.Shot.NockPosition),
                            0.0001f,
                            "Shot nock position must match visible release-frame nock position within 0.1mm.");
                        Assert.LessOrEqual(
                            Vector3.Angle(shotOut.Weapon.ArrowDirection, shotOut.Shot.Direction),
                            0.01f,
                            "Shot direction must match visible release-frame direction within 0.01 deg.");
                        Assert.AreEqual(shotOut.Weapon.DrawRatio, shotOut.Shot.DrawRatio, 0.0001f);
                        Assert.AreEqual(shotOut.Weapon.PredictedSpeedMetersPerSecond, shotOut.Shot.InitialSpeedMetersPerSecond, 0.001f);

                        // Confirm fired pose is genuinely mid-blend (neither frozen lock pose nor final target pose)
                        Assert.Greater(
                            Vector3.Distance(shotOut.Shot.NockPosition, lockedOut.Weapon.NockPosition),
                            0.02f,
                            "Shot nock pose must have progressed beyond frozen lock pose by 0.05s.");
                        Assert.Greater(
                            Vector3.Distance(shotOut.Shot.NockPosition, strIn.Position),
                            0.02f,
                            "Shot nock pose must not have snapped to final target pose by 0.05s.");
                    }
                    finally
                    {
                        midShotHarness.Dispose();
                    }
                }
            }
        }

        private static void SetupLockedOpposite9cmState(
            WeaponTestHarness harness,
            Vector3 bowPos,
            Vector3 drawPos,
            float dt,
            out HandFrameInput bowIn,
            out HandFrameInput strIn,
            out WeaponFrameOutput lockedOut)
        {
            harness.GrabBowAndNockArrow(
                HandSide.Left,
                NockSide.Left,
                bowPos,
                Quaternion.identity,
                out bowIn,
                out strIn,
                dt);

            strIn.Position = drawPos;
            for (int f = 0; f < 20; f++)
            {
                harness.StepByRole(HandSide.Left, bowIn, strIn, dt);
            }

            lockedOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt, isMenuOpen: true);
            Assert.IsTrue(lockedOut.Weapon.IsSafetyLocked);

            // Offset both hands 9cm in opposite directions (within 10cm release radius)
            bowIn.Position = bowPos + new Vector3(0.09f, 0f, 0f);
            strIn.Position = drawPos + new Vector3(-0.09f, 0f, 0f);
        }

        private static WeaponFrameOutput StepUntilFirstUnlock(
            WeaponTestHarness harness,
            HandFrameInput bowIn,
            HandFrameInput strIn,
            float dt,
            out int framesTaken)
        {
            framesTaken = 0;
            WeaponFrameOutput output = default;
            for (int f = 1; f <= 25; f++)
            {
                output = harness.StepByRole(HandSide.Left, bowIn, strIn, dt, isMenuOpen: false);
                framesTaken = f;
                if (!output.Weapon.IsSafetyLocked)
                {
                    return output;
                }
            }

            Assert.Fail("Weapon safety lock did not unlock within 25 frames at 80Hz.");
            return output;
        }
    }
}

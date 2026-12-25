using System.Collections.Generic;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Weapons
{
    public sealed class BowAlignmentAndN9Tests
    {
        private static readonly int[] DrawSettingsCm = { 45, 55, 70 };

        [Test]
        public void A4_UnobstructedVirtualHand_MatchesActualWithin1mm_StationaryMovingAndRotating()
        {
            WeaponTestHarness harness = new WeaponTestHarness();
            try
            {
                float dt = 1f / 80f;
                Vector3 bowPos = Vector3.zero;
                Quaternion bowRot = Quaternion.identity;

                // Unaligned empty hands: 2m/s movement + 360 deg/s rotation -> position <= 1mm, rotation <= 0.1 deg
                for (int i = 0; i < 40; i++)
                {
                    float t = i * dt;
                    Vector3 lPos = new Vector3(2.0f * t, 1.2f, 0f);
                    Vector3 rPos = new Vector3(2.0f * t, 1.2f, -0.3f);
                    Quaternion lRot = Quaternion.Euler(0f, 360f * t, 0f);
                    Quaternion rRot = Quaternion.Euler(360f * t, 0f, 0f);

                    WeaponFrameOutput outUnaligned = harness.Step(
                        HandFrameInput.CreateConnected(lPos, lRot),
                        HandFrameInput.CreateConnected(rPos, rRot),
                        dt);

                    Assert.LessOrEqual(Vector3.Distance(outUnaligned.LeftHand.VirtualPosition, lPos), 0.001f);
                    Assert.LessOrEqual(Vector3.Distance(outUnaligned.RightHand.VirtualPosition, rPos), 0.001f);
                    Assert.LessOrEqual(Quaternion.Angle(outUnaligned.LeftHand.VirtualRotation, lRot), 0.1f);
                    Assert.LessOrEqual(Quaternion.Angle(outUnaligned.RightHand.VirtualRotation, rRot), 0.1f);
                }

                // Drawing state: 2m/s movement after alignment settles -> bow grip & string nock <= 1mm
                harness.Session.ResetSession();
                harness.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    bowPos,
                    bowRot,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn,
                    dt);

                Vector3 relDraw = harness.Profile.GetLocalDrawnNockPosition(0.30f);
                strIn.Position = bowPos + relDraw;
                for (int i = 0; i < 20; i++)
                {
                    harness.StepByRole(HandSide.Left, bowIn, strIn, dt);
                }

                for (int i = 0; i < 30; i++)
                {
                    bowPos += Vector3.right * (2.0f * dt);
                    bowIn.Position = bowPos;
                    strIn.Position = bowPos + relDraw;
                    WeaponFrameOutput drawOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt);
                    Assert.LessOrEqual(Vector3.Distance(drawOut.LeftHand.VirtualPosition, bowIn.Position), 0.001f);
                    Assert.LessOrEqual(Vector3.Distance(drawOut.RightHand.VirtualPosition, strIn.Position), 0.001f);
                }
            }
            finally
            {
                harness.Dispose();
            }
        }

        [Test]
        public void N9_1_FiveAimAnglesTwoSidesThreeDraws_AlignWithin1mmAnd0Point1Deg()
        {
            Quaternion[] aimOrientations =
            {
                Quaternion.identity,
                Quaternion.Euler(-45f, 0f, 0f),
                Quaternion.Euler(45f, 0f, 0f),
                Quaternion.Euler(-90f, 0f, 0f), // Straight up
                Quaternion.Euler(90f, 0f, 0f)   // Straight down
            };
            NockSide[] sides = { NockSide.Left, NockSide.Right };
            float[] drawFractions = { 0.10f, 0.50f, 1.00f };

            foreach (int cm in DrawSettingsCm)
            {
                foreach (Quaternion aimRot in aimOrientations)
                {
                    foreach (NockSide side in sides)
                    {
                        foreach (float frac in drawFractions)
                        {
                            WeaponTestHarness harness = new WeaponTestHarness(personalMaxDrawCm: cm);
                            try
                            {
                                Vector3 bowPos = new Vector3(0.2f, 1.3f, 0.1f);
                                harness.GrabBowAndNockArrow(
                                    HandSide.Left,
                                    side,
                                    bowPos,
                                    aimRot,
                                    out HandFrameInput bowIn,
                                    out HandFrameInput strIn);

                                float expectedDraw = (cm * 0.01f) * frac;
                                Vector3 targetStrPos = bowPos + aimRot * harness.Profile.GetLocalDrawnNockPosition(expectedDraw);
                                strIn.Position = targetStrPos;

                                WeaponFrameOutput output = default;
                                for (int f = 0; f < 20; f++)
                                {
                                    output = harness.StepByRole(HandSide.Left, bowIn, strIn);
                                }

                                Assert.LessOrEqual(Vector3.Distance(output.Weapon.NockPosition, targetStrPos), 0.001f);
                                Assert.LessOrEqual(Vector3.Distance(output.Weapon.GripPosition, bowPos), 0.001f);
                                Assert.AreEqual(expectedDraw, output.Weapon.DrawDistanceMeters, 0.001f);

                                Vector3 expectedArrowDir = (output.Weapon.RestPosition - output.Weapon.NockPosition).normalized;
                                float arrowAngleErr = Vector3.Angle(output.Weapon.ArrowDirection, expectedArrowDir);
                                Assert.LessOrEqual(arrowAngleErr, 0.1f);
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
        public void N9_2_WristPitchAndYawUpTo60Deg_DoesNotChangeAimDrawOrShowGhostOrBlock()
        {
            foreach (int cm in DrawSettingsCm)
            {
                WeaponTestHarness harness = new WeaponTestHarness(personalMaxDrawCm: cm);
                try
                {
                    Vector3 bowPos = Vector3.zero;
                    Quaternion baseRot = Quaternion.identity;
                    harness.GrabBowAndNockArrow(
                        HandSide.Left,
                        NockSide.Left,
                        bowPos,
                        baseRot,
                        out HandFrameInput bowIn,
                        out HandFrameInput strIn);

                    float drawMeters = cm * 0.01f * 0.70f;
                    Vector3 stringPos = bowPos + baseRot * harness.Profile.GetLocalDrawnNockPosition(drawMeters);
                    strIn.Position = stringPos;

                    WeaponFrameOutput baseline = default;
                    for (int f = 0; f < 20; f++)
                    {
                        baseline = harness.StepByRole(HandSide.Left, bowIn, strIn);
                    }

                    Vector3 twoHandAxis = (stringPos - bowPos).normalized;
                    Vector3 perpAxis1 = Vector3.right;
                    Vector3 perpAxis2 = Vector3.Cross(twoHandAxis, perpAxis1).normalized;

                    Vector3[] axes = { perpAxis1, perpAxis2 };
                    float[] angles = { -60f, -30f, 30f, 60f };

                    foreach (Vector3 axis in axes)
                    {
                        foreach (float angle in angles)
                        {
                            bowIn.Rotation = Quaternion.AngleAxis(angle, axis) * baseRot;
                            WeaponFrameOutput bentOut = harness.StepByRole(HandSide.Left, bowIn, strIn);

                            float dirDelta = Vector3.Angle(baseline.Weapon.ArrowDirection, bentOut.Weapon.ArrowDirection);
                            Assert.LessOrEqual(dirDelta, 0.1f, $"Arrow dir changed by {dirDelta} deg at {angle} deg wrist bend.");
                            Assert.AreEqual(baseline.Weapon.DrawDistanceMeters, bentOut.Weapon.DrawDistanceMeters, 0.001f);
                            Assert.IsFalse(bentOut.LeftHand.IsGhostControllerVisible);
                            Assert.IsFalse(bentOut.RightHand.IsGhostControllerVisible);
                            Assert.IsFalse(bentOut.Weapon.IsWallBlocked);
                        }
                    }
                }
                finally
                {
                    harness.Dispose();
                }
            }
        }

        [Test]
        public void N9_3_WristRollPlusMinus90AndZenithNadirSweep_NoFlipAndRollMatchesWithin1Deg()
        {
            foreach (int cm in DrawSettingsCm)
            {
                WeaponTestHarness harness = new WeaponTestHarness(personalMaxDrawCm: cm);
                try
                {
                    Vector3 bowPos = Vector3.zero;
                    Quaternion baseRot = Quaternion.identity;
                    harness.GrabBowAndNockArrow(
                        HandSide.Left,
                        NockSide.Left,
                        bowPos,
                        baseRot,
                        out HandFrameInput bowIn,
                        out HandFrameInput strIn);

                    float drawMeters = cm * 0.01f * 0.70f;
                    Vector3 localNock = harness.Profile.GetLocalDrawnNockPosition(drawMeters);
                    strIn.Position = bowPos + baseRot * localNock;
                    for (int f = 0; f < 20; f++)
                    {
                        harness.StepByRole(HandSide.Left, bowIn, strIn);
                    }

                    // Roll +/-90 deg around two-hand line
                    Vector3 twoHandAxis = (strIn.Position - bowPos).normalized;
                    float[] rolls = { -90f, -45f, 45f, 90f, 0f };
                    foreach (float roll in rolls)
                    {
                        Quaternion rolledRot = Quaternion.AngleAxis(roll, twoHandAxis) * baseRot;
                        bowIn.Rotation = rolledRot;
                        WeaponFrameOutput rollOut = harness.StepByRole(HandSide.Left, bowIn, strIn);

                        Vector3 expectedUp = rolledRot * Vector3.up;
                        Vector3 actualUp = rollOut.Weapon.BowRotation * Vector3.up;
                        Assert.LessOrEqual(Vector3.Angle(expectedUp, actualUp), 1.0f);
                    }

                    // Sweep both hands smoothly through straight up (-90 pitch) and straight down (+90 pitch)
                    Quaternion prevBowRot = baseRot;
                    Quaternion prevHandRot = baseRot;
                    for (int step = 0; step <= 180; step++)
                    {
                        float pitch = -110f + step * (220f / 180f);
                        Quaternion handRot = Quaternion.Euler(pitch, 0f, 25f);
                        bowIn.Rotation = handRot;
                        strIn.Position = bowPos + handRot * localNock;
                        WeaponFrameOutput sweepOut = harness.StepByRole(HandSide.Left, bowIn, strIn);

                        if (step > 0)
                        {
                            float handDelta = Quaternion.Angle(prevHandRot, handRot);
                            float bowDelta = Quaternion.Angle(prevBowRot, sweepOut.Weapon.BowRotation);
                            Assert.LessOrEqual(bowDelta, handDelta + 1.0f, $"Bow flipped at pitch {pitch}: bowDelta={bowDelta}, handDelta={handDelta}");
                        }

                        prevHandRot = handRot;
                        prevBowRot = sweepOut.Weapon.BowRotation;
                    }
                }
                finally
                {
                    harness.Dispose();
                }
            }
        }

        [Test]
        public void N9_4_PullPast5PercentFromRetrieveEdgeAt80Hz_MaxBowStepAtMost4DegAndZeroRetrieves()
        {
            Vector3[] edgeOffsets =
            {
                new Vector3(0.079f, 0f, 0f),
                new Vector3(-0.079f, 0f, 0f),
                new Vector3(0f, 0.079f, 0f),
                new Vector3(0f, -0.079f, 0f)
            };

            foreach (int cm in DrawSettingsCm)
            {
                foreach (Vector3 offset in edgeOffsets)
                {
                    WeaponTestHarness harness = new WeaponTestHarness(personalMaxDrawCm: cm);
                    try
                    {
                        Vector3 bowPos = Vector3.zero;
                        Quaternion bowRot = Quaternion.identity;
                        harness.GrabBowAndNockArrow(
                            HandSide.Left,
                            NockSide.Left,
                            bowPos,
                            bowRot,
                            out HandFrameInput bowIn,
                            out HandFrameInput strIn);

                        Vector3 restingNock = bowPos + bowRot * harness.Profile.GetLocalRestingNockPosition();
                        // Move right to retrieve edge (7.9cm) at < 5%
                        strIn.Position = restingNock + offset;
                        WeaponFrameOutput preOut = harness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.IsFalse(preOut.Events.HasArrowRetrieved);
                        Assert.AreEqual(HandState.ArrowNocked, harness.Session.GetHandState(HandSide.Right));

                        // Pull back past 5% draw
                        float drawPast5 = cm * 0.01f * 0.06f;
                        strIn.Position = restingNock + offset - Vector3.forward * drawPast5;

                        Quaternion prevRot = preOut.Weapon.BowRotation;
                        bool enteredDrawing = false;
                        for (int f = 0; f < 25; f++)
                        {
                            WeaponFrameOutput stepOut = harness.StepByRole(HandSide.Left, bowIn, strIn, 1f / 80f);
                            Assert.IsFalse(stepOut.Events.HasArrowRetrieved, "Unexpected retrieve during alignment.");
                            float stepAngle = Quaternion.Angle(prevRot, stepOut.Weapon.BowRotation);
                            Assert.LessOrEqual(stepAngle, 4.0f, $"Bow step {stepAngle} deg exceeded 4 deg/frame.");
                            prevRot = stepOut.Weapon.BowRotation;
                            if (harness.Session.GetHandState(HandSide.Right) == HandState.Drawing)
                            {
                                enteredDrawing = true;
                            }
                        }

                        Assert.IsTrue(enteredDrawing);
                    }
                    finally
                    {
                        harness.Dispose();
                    }
                }
            }
        }

        [Test]
        public void N9_5_RetrieveDirectionsAndSuppressionDuringDrawOrBentWristReturn()
        {
            Vector3[] fiveDirections =
            {
                Vector3.forward * 0.081f,
                Vector3.left * 0.081f,
                Vector3.right * 0.081f,
                Vector3.up * 0.081f,
                Vector3.down * 0.081f
            };

            foreach (int cm in DrawSettingsCm)
            {
                // 1. All five directions at < 5% trigger retrieve
                foreach (Vector3 dir in fiveDirections)
                {
                    WeaponTestHarness harness = new WeaponTestHarness(personalMaxDrawCm: cm);
                    try
                    {
                        harness.GrabBowAndNockArrow(
                            HandSide.Left,
                            NockSide.Left,
                            Vector3.zero,
                            Quaternion.identity,
                            out HandFrameInput bowIn,
                            out HandFrameInput strIn);

                        Vector3 restingNock = harness.Profile.GetLocalRestingNockPosition();
                        strIn.Position = restingNock + dir;
                        WeaponFrameOutput outStep = harness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.IsTrue(outStep.Events.HasArrowRetrieved, $"Expected retrieve for offset {dir}.");
                    }
                    finally
                    {
                        harness.Dispose();
                    }
                }

                // 2. At >= 5%, moving 20cm sideways -> 0 retrieves
                WeaponTestHarness drawHarness = new WeaponTestHarness(personalMaxDrawCm: cm);
                try
                {
                    drawHarness.GrabBowAndNockArrow(
                        HandSide.Left,
                        NockSide.Left,
                        Vector3.zero,
                        Quaternion.identity,
                        out HandFrameInput bowIn,
                        out HandFrameInput strIn);

                    float draw30 = cm * 0.01f * 0.30f;
                    strIn.Position = drawHarness.Profile.GetLocalDrawnNockPosition(draw30);
                    for (int f = 0; f < 20; f++)
                    {
                        drawHarness.StepByRole(HandSide.Left, bowIn, strIn);
                    }

                    strIn.Position += Vector3.right * 0.20f;
                    for (int f = 0; f < 10; f++)
                    {
                        WeaponFrameOutput outSide = drawHarness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.IsFalse(outSide.Events.HasArrowRetrieved);
                    }

                    // 3. Return from Drawing with wrist bent 40 deg -> 0 retrieves!
                    bowIn.Rotation = Quaternion.Euler(0f, 40f, 0f);
                    strIn.Position = drawHarness.Profile.GetLocalDrawnNockPosition(0.01f); // < 5%
                    for (int f = 0; f < 30; f++)
                    {
                        WeaponFrameOutput outReturn = drawHarness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.IsFalse(outReturn.Events.HasArrowRetrieved, "Bent wrist return must not trigger retrieve.");
                    }

                    Assert.AreEqual(HandState.ArrowNocked, drawHarness.Session.GetHandState(HandSide.Right));
                }
                finally
                {
                    drawHarness.Dispose();
                }
            }
        }

        [Test]
        public void N9_6_NockEligibleGridAt5mmSpacing_NeverExceeds4Point2PercentDraw()
        {
            foreach (int cm in DrawSettingsCm)
            {
                WeaponProfile profile = WeaponProfile.CreateDefaultLongbow();
                BowInteractionConfig config = BowInteractionConfig.CreateDefault();
                try
                {
                    float maxDraw = cm * 0.01f;
                    Vector3 restingNock = profile.GetLocalRestingNockPosition();
                    float maxObservedRatio = 0f;

                    for (int ix = -8; ix <= 8; ix++)
                    {
                        for (int iy = -8; iy <= 8; iy++)
                        {
                            for (int iz = -8; iz <= 8; iz++)
                            {
                                Vector3 candidatePos = restingNock + new Vector3(ix * 0.005f, iy * 0.005f, iz * 0.005f);
                                bool canNock = BowAlignmentSolver.CanNockArrow(
                                    Vector3.zero,
                                    Quaternion.identity,
                                    candidatePos,
                                    Vector3.forward,
                                    maxDraw,
                                    profile,
                                    config);

                                if (canNock)
                                {
                                    float nockedDraw = BowAlignmentSolver.ComputeNockedTargetDrawDistance(
                                        Vector3.zero,
                                        Quaternion.identity,
                                        candidatePos,
                                        maxDraw,
                                        profile);
                                    float ratio = nockedDraw / maxDraw;
                                    if (ratio > maxObservedRatio)
                                    {
                                        maxObservedRatio = ratio;
                                    }

                                    Assert.LessOrEqual(ratio, 0.042f + 1e-4f, $"Nock ratio {ratio:P2} exceeded 4.2% at {candidatePos}.");
                                    Assert.Less(ratio, 0.05f);
                                }
                            }
                        }
                    }

                    Assert.Greater(maxObservedRatio, 0f);
                }
                finally
                {
                    Object.DestroyImmediate(profile);
                    Object.DestroyImmediate(config);
                }
            }
        }

        [Test]
        public void N9_7_Sweep180ToFrontAndBackPlus5PercentBoundaryOscillation_NoFlipFireDropOrIdleChange()
        {
            float[] sweepDistances = { 0.40f, 0.71f, 1.00f };

            foreach (int cm in DrawSettingsCm)
            {
                foreach (float dist in sweepDistances)
                {
                    WeaponTestHarness harness = new WeaponTestHarness(personalMaxDrawCm: cm);
                    try
                    {
                        Vector3 bowPos = Vector3.zero;
                        Quaternion bowRot = Quaternion.identity;
                        harness.GrabBowAndNockArrow(
                            HandSide.Left,
                            NockSide.Left,
                            bowPos,
                            bowRot,
                            out HandFrameInput bowIn,
                            out HandFrameInput strIn);

                        // Move to behind bow at distance `dist`
                        float h = harness.Profile.RestHeightMeters;
                        float horiz = Mathf.Sqrt(Mathf.Max(0.0001f, dist * dist - h * h));
                        strIn.Position = new Vector3(0f, h, -horiz);
                        for (int f = 0; f < 20; f++)
                        {
                            harness.StepByRole(HandSide.Left, bowIn, strIn);
                        }

                        // Sweep sideways to 180 deg (front of bow) and back to 0 deg
                        bool reachedArrowNockedAtFront = false;
                        for (int deg = 0; deg <= 180; deg += 5)
                        {
                            float rad = deg * Mathf.Deg2Rad;
                            strIn.Position = new Vector3(Mathf.Sin(rad) * horiz, h, -Mathf.Cos(rad) * horiz);
                            WeaponFrameOutput stepOut = harness.StepByRole(HandSide.Left, bowIn, strIn);
                            Assert.IsFalse(stepOut.Shot.HasShot);
                            Assert.IsFalse(stepOut.Events.HasDroppedArrow);
                            Assert.GreaterOrEqual(Vector3.Dot(stepOut.Weapon.BowRotation * Vector3.forward, Vector3.forward), 0.45f,
                                $"Bow flipped toward player at {deg} deg, dist={dist}m.");

                            if (deg == 180 && harness.Session.GetHandState(HandSide.Right) == HandState.ArrowNocked)
                            {
                                reachedArrowNockedAtFront = true;
                            }
                        }

                        Assert.IsTrue(reachedArrowNockedAtFront);

                        // Sweep back from 180 deg to 0 deg
                        for (int deg = 180; deg >= 0; deg -= 5)
                        {
                            float rad = deg * Mathf.Deg2Rad;
                            strIn.Position = new Vector3(Mathf.Sin(rad) * horiz, h, -Mathf.Cos(rad) * horiz);
                            WeaponFrameOutput stepOut = harness.StepByRole(HandSide.Left, bowIn, strIn);
                            Assert.IsFalse(stepOut.Shot.HasShot);
                            Assert.IsFalse(stepOut.Events.HasDroppedArrow);
                        }

                        Assert.AreEqual(HandState.Drawing, harness.Session.GetHandState(HandSide.Right));
                    }
                    finally
                    {
                        harness.Dispose();
                    }
                }

                // 5% boundary +/-2mm oscillation for 5s + stationary stability check
                WeaponTestHarness oscHarness = new WeaponTestHarness(personalMaxDrawCm: cm);
                try
                {
                    oscHarness.GrabBowAndNockArrow(
                        HandSide.Left,
                        NockSide.Left,
                        Vector3.zero,
                        Quaternion.identity,
                        out HandFrameInput bowIn,
                        out HandFrameInput strIn);

                    float boundaryDraw = cm * 0.01f * 0.05f;
                    for (int f = 0; f < 400; f++)
                    {
                        float osc = Mathf.Sin(f * 0.25f) * 0.002f;
                        strIn.Position = oscHarness.Profile.GetLocalDrawnNockPosition(boundaryDraw + osc);
                        WeaponFrameOutput outOsc = oscHarness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.IsFalse(outOsc.Shot.HasShot);
                        Assert.IsFalse(outOsc.Events.HasDroppedArrow);
                    }

                    // Hold hands stationary -> 0 state changes
                    HandState settledState = oscHarness.Session.GetHandState(HandSide.Right);
                    for (int f = 0; f < 40; f++)
                    {
                        oscHarness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.AreEqual(settledState, oscHarness.Session.GetHandState(HandSide.Right));
                    }
                }
                finally
                {
                    oscHarness.Dispose();
                }
            }
        }

        [Test]
        public void N9_8_EmptyStringDraw_MatchesNockedPoseAndDrawWithZeroFires()
        {
            float[] fracs = { 0.10f, 0.50f, 1.00f };
            foreach (int cm in DrawSettingsCm)
            {
                foreach (float frac in fracs)
                {
                    WeaponTestHarness nockedHarness = new WeaponTestHarness(personalMaxDrawCm: cm);
                    WeaponTestHarness emptyHarness = new WeaponTestHarness(personalMaxDrawCm: cm);
                    try
                    {
                        Vector3 bowPos = Vector3.zero;
                        Quaternion bowRot = Quaternion.Euler(10f, -15f, 5f);
                        float drawMeters = cm * 0.01f * frac;
                        Vector3 strTarget = bowPos + bowRot * nockedHarness.Profile.GetLocalDrawnNockPosition(drawMeters) + new Vector3(0.05f, 0.03f, 0f);

                        // Setup nocked bow
                        nockedHarness.GrabBowAndNockArrow(
                            HandSide.Left,
                            NockSide.Left,
                            bowPos,
                            bowRot,
                            out HandFrameInput nBow,
                            out HandFrameInput nStr);
                        nStr.Position = strTarget;

                        // Setup empty string bow
                        Vector3 restingNock = bowPos + bowRot * emptyHarness.Profile.GetLocalRestingNockPosition();
                        List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) };
                        List<GrabCandidate> rCands = new List<GrabCandidate>();
                        HandFrameInput eBow = HandFrameInput.CreateConnected(bowPos, bowRot, 0f, grabCandidates: lCands);
                        HandFrameInput eStr = HandFrameInput.CreateConnected(restingNock, bowRot, 0f, grabCandidates: rCands);
                        emptyHarness.Step(eBow, eStr);

                        eBow.GripValue = 0.85f;
                        emptyHarness.Step(eBow, eStr);
                        lCands.Clear();

                        rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowString, 2, restingNock, true));
                        eStr.GripValue = 0.85f;
                        emptyHarness.Step(eBow, eStr);
                        rCands.Clear();
                        Assert.AreEqual(HandState.HoldingString, emptyHarness.Session.GetHandState(HandSide.Right));

                        eStr.Position = strTarget;

                        WeaponFrameOutput nOut = default;
                        WeaponFrameOutput eOut = default;
                        for (int f = 0; f < 25; f++)
                        {
                            nOut = nockedHarness.StepByRole(HandSide.Left, nBow, nStr);
                            eOut = emptyHarness.Step(eBow, eStr);
                        }

                        Assert.AreEqual(nOut.Weapon.DrawDistanceMeters, eOut.Weapon.DrawDistanceMeters, 0.001f);
                        Assert.LessOrEqual(Vector3.Distance(nOut.Weapon.NockPosition, eOut.Weapon.NockPosition), 0.001f);
                        Assert.LessOrEqual(Quaternion.Angle(nOut.Weapon.BowRotation, eOut.Weapon.BowRotation), 0.1f);

                        // Release empty string -> 0 fires!
                        eStr.GripValue = 0f;
                        WeaponFrameOutput releaseEmpty = emptyHarness.Step(eBow, eStr);
                        Assert.IsFalse(releaseEmpty.Shot.HasShot);
                        Assert.IsTrue(releaseEmpty.Events.HasStringReleasedEmpty);
                    }
                    finally
                    {
                        nockedHarness.Dispose();
                        emptyHarness.Dispose();
                    }
                }
            }
        }

        [Test]
        public void N9_10_LockUnlockWithOpposite9cmOffsets_Blends0Point1sNoRetrieveAndFiresVisiblePoseAt0Point05s()
        {
            float[] fracs = { 0.50f, 1.00f };
            foreach (int cm in DrawSettingsCm)
            {
                foreach (float frac in fracs)
                {
                    WeaponTestHarness harness = new WeaponTestHarness(personalMaxDrawCm: cm);
                    try
                    {
                        Vector3 bowPos = Vector3.zero;
                        Quaternion bowRot = Quaternion.identity;
                        harness.GrabBowAndNockArrow(
                            HandSide.Left,
                            NockSide.Left,
                            bowPos,
                            bowRot,
                            out HandFrameInput bowIn,
                            out HandFrameInput strIn);

                        float drawMeters = cm * 0.01f * frac;
                        Vector3 drawPos = bowPos + bowRot * harness.Profile.GetLocalDrawnNockPosition(drawMeters);
                        strIn.Position = drawPos;
                        for (int f = 0; f < 20; f++)
                        {
                            harness.StepByRole(HandSide.Left, bowIn, strIn);
                        }

                        // Trigger safety lock (menu open)
                        WeaponFrameOutput lockedOut = harness.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: true);
                        Assert.IsTrue(lockedOut.Weapon.IsSafetyLocked);

                        // Move hands 9cm in opposite directions (within 10cm release radius) and close menu
                        bowIn.Position = bowPos + new Vector3(0.09f, 0f, 0f);
                        strIn.Position = drawPos + new Vector3(-0.09f, 0f, 0f);

                        // Hold for 0.2s to unlock
                        WeaponFrameOutput unlockOut = default;
                        for (int f = 0; f < 17; f++)
                        {
                            unlockOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: 1f / 80f, isMenuOpen: false);
                        }

                        Assert.IsFalse(unlockOut.Weapon.IsSafetyLocked, "Should unlock after 0.2s within 10cm.");

                        // Step 0.05s into the 0.1s recovery blend -> no retrieve, and releasing fires at visible pose
                        WeaponFrameOutput midBlend = default;
                        for (int f = 0; f < 4; f++)
                        {
                            midBlend = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.0125f);
                            Assert.IsFalse(midBlend.Events.HasArrowRetrieved);
                        }

                        Assert.IsTrue(midBlend.Weapon.IsRecoveringPose);
                        Vector3 expectedTipBeforeRelease = midBlend.Weapon.ArrowTipPosition;
                        Vector3 expectedDirBeforeRelease = midBlend.Weapon.ArrowDirection;

                        strIn.GripValue = 0f;
                        WeaponFrameOutput shotOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.0125f);
                        Assert.IsTrue(shotOut.Shot.HasShot);
                        Assert.LessOrEqual(Vector3.Angle(expectedDirBeforeRelease, shotOut.Shot.Direction), 3.0f);
                        Assert.LessOrEqual(Vector3.Distance(expectedTipBeforeRelease, shotOut.Shot.TipPosition), 0.05f);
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

using System.Collections.Generic;
using BowSimulator.Tests.EditMode.Weapons;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Coverage
{
    public sealed class TrackingPoseAndGhostFadeCoverageTests
    {
        private static readonly int[] DrawSettingsCm = { 45, 55, 70 };

        [Test]
        public void A4_UnalignedStates_EmptyBowArrowQuiver_MatchPosition1mmAndRotation0Point1Deg()
        {
            HandState[] states =
            {
                HandState.Empty,
                HandState.HoldingBow,
                HandState.HoldingArrow,
                HandState.HoldingQuiver
            };

            float dt = WeaponTestHarness.DefaultDeltaTime;

            foreach (HandState targetState in states)
            {
                WeaponTestHarness harness = new WeaponTestHarness();
                try
                {
                    Vector3 baseLeft = new Vector3(0f, 1.3f, 0f);
                    Vector3 baseRight = new Vector3(0.35f, 1.3f, 0f);
                    List<GrabCandidate> lCands = new List<GrabCandidate>();
                    HandFrameInput left = HandFrameInput.CreateConnected(baseLeft, Quaternion.identity, 0f, grabCandidates: lCands);
                    HandFrameInput right = HandFrameInput.CreateConnected(baseRight, Quaternion.identity, 0f);
                    harness.Step(left, right, dt);

                    if (targetState != HandState.Empty)
                    {
                        GrabCandidateKind kind = targetState == HandState.HoldingBow
                            ? GrabCandidateKind.GroundBow
                            : targetState == HandState.HoldingArrow
                                ? GrabCandidateKind.DroppedArrow
                                : GrabCandidateKind.GroundQuiver;
                        lCands.Add(new GrabCandidate(kind, 1, baseLeft, true));
                        left.GripValue = 0.85f;
                        harness.Step(left, right, dt);
                        lCands.Clear();
                    }

                    Assert.AreEqual(targetState, harness.Session.GetHandState(HandSide.Left));

                    // Stationary, 2m/s movement, 360 deg/s rotation, and combined 2m/s + 360 deg/s
                    for (int phase = 0; phase < 4; phase++)
                    {
                        for (int frame = 0; frame < 30; frame++)
                        {
                            float t = frame * dt;
                            Vector3 posDelta = (phase == 1 || phase == 3)
                                ? new Vector3(2.0f * t, 0f, 0f)
                                : Vector3.zero;
                            Quaternion rot = (phase == 2 || phase == 3)
                                ? Quaternion.AngleAxis(360f * t, new Vector3(0.2f, 1f, 0.3f).normalized)
                                : Quaternion.Euler(12f, -25f, 8f);

                            left.Position = baseLeft + posDelta;
                            left.Rotation = rot;
                            right.Position = baseRight + posDelta;
                            right.Rotation = rot;

                            WeaponFrameOutput output = harness.Step(left, right, dt);
                            Assert.LessOrEqual(
                                Vector3.Distance(output.LeftHand.VirtualPosition, left.Position),
                                0.001f,
                                $"Position mismatch in {targetState}, phase {phase}.");
                            Assert.LessOrEqual(
                                Quaternion.Angle(output.LeftHand.VirtualRotation, left.Rotation),
                                0.1f,
                                $"Rotation mismatch in {targetState}, phase {phase}.");
                            Assert.IsFalse(output.LeftHand.IsGhostControllerVisible);
                            Assert.AreEqual(0f, output.LeftHand.GhostControllerAlpha, 1e-5f);

                            if (targetState == HandState.HoldingBow)
                            {
                                Assert.LessOrEqual(Vector3.Distance(output.Weapon.GripPosition, left.Position), 0.001f);
                                Assert.LessOrEqual(Quaternion.Angle(output.Weapon.BowRotation, left.Rotation), 0.1f);
                            }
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
        public void A4_DrawingState_Stationary2MpsMoveAnd360DegPerSecRotation_MatchesBothHandsWithin1mm()
        {
            float dt = WeaponTestHarness.DefaultDeltaTime;
            Vector3[] moveDirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };

            foreach (int cm in DrawSettingsCm)
            {
                WeaponTestHarness harness = new WeaponTestHarness(personalMaxDrawCm: cm);
                try
                {
                    Vector3 pivot = new Vector3(0f, 1.35f, 0f);
                    Quaternion initialRot = Quaternion.identity;
                    float drawMeters = cm * 0.01f * 0.55f;
                    Vector3 localNock = harness.Profile.GetLocalDrawnNockPosition(drawMeters);

                    harness.GrabBowAndNockArrow(
                        HandSide.Left,
                        NockSide.Left,
                        pivot,
                        initialRot,
                        out HandFrameInput bowIn,
                        out HandFrameInput strIn,
                        dt);

                    strIn.Position = pivot + initialRot * localNock;
                    for (int f = 0; f < 20; f++)
                    {
                        harness.StepByRole(HandSide.Left, bowIn, strIn, dt);
                    }

                    Assert.AreEqual(HandState.Drawing, harness.Session.GetHandState(HandSide.Right));

                    // 1. Stationary check
                    WeaponFrameOutput stationary = harness.StepByRole(HandSide.Left, bowIn, strIn, dt);
                    Assert.LessOrEqual(Vector3.Distance(stationary.LeftHand.VirtualPosition, bowIn.Position), 0.001f);
                    Assert.LessOrEqual(Vector3.Distance(stationary.RightHand.VirtualPosition, strIn.Position), 0.001f);

                    // 2. 2m/s movement in all 4 horizontal directions
                    foreach (Vector3 dir in moveDirs)
                    {
                        for (int f = 0; f < 20; f++)
                        {
                            pivot += dir * (2.0f * dt);
                            bowIn.Position = pivot;
                            strIn.Position = pivot + bowIn.Rotation * localNock;
                            WeaponFrameOutput movingOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt);

                            Assert.LessOrEqual(Vector3.Distance(movingOut.LeftHand.VirtualPosition, bowIn.Position), 0.001f);
                            Assert.LessOrEqual(Vector3.Distance(movingOut.RightHand.VirtualPosition, strIn.Position), 0.001f);
                            Assert.LessOrEqual(Vector3.Distance(movingOut.Weapon.GripPosition, bowIn.Position), 0.001f);
                            Assert.LessOrEqual(Vector3.Distance(movingOut.Weapon.NockPosition, strIn.Position), 0.001f);
                            Assert.IsFalse(movingOut.LeftHand.IsGhostControllerVisible);
                            Assert.IsFalse(movingOut.RightHand.IsGhostControllerVisible);
                        }
                    }

                    // 3. 360 deg/s rotation + 2m/s translation combined while drawing
                    Vector3 rotOrigin = pivot;
                    for (int f = 1; f <= 40; f++)
                    {
                        float t = f * dt;
                        Quaternion bodyYaw = Quaternion.Euler(0f, 360f * t, 0f);
                        Vector3 translatedPivot = rotOrigin + Vector3.right * (2.0f * t);
                        Vector3 bowWorld = translatedPivot + bodyYaw * new Vector3(0f, 0f, 0.35f);
                        Vector3 strWorld = bowWorld + bodyYaw * localNock;

                        bowIn.Position = bowWorld;
                        bowIn.Rotation = bodyYaw;
                        strIn.Position = strWorld;
                        strIn.Rotation = bodyYaw;

                        WeaponFrameOutput rotatingOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt);
                        Assert.LessOrEqual(
                            Vector3.Distance(rotatingOut.LeftHand.VirtualPosition, bowWorld),
                            0.001f,
                            $"Bow hand virtual pos diverged during 360 deg/s draw rotation (cm={cm}, frame={f}).");
                        Assert.LessOrEqual(
                            Vector3.Distance(rotatingOut.RightHand.VirtualPosition, strWorld),
                            0.001f,
                            $"String hand virtual pos diverged during 360 deg/s draw rotation (cm={cm}, frame={f}).");
                        Assert.IsFalse(rotatingOut.LeftHand.IsGhostControllerVisible);
                        Assert.IsFalse(rotatingOut.RightHand.IsGhostControllerVisible);
                    }
                }
                finally
                {
                    harness.Dispose();
                }
            }
        }

        [Test]
        public void A5_GhostController_FadeInAndFadeOutTake0Point1s_WithSmoothMidFadeReversalAndZeroWristFalsePositive()
        {
            BowInteractionConfig config = BowInteractionConfig.CreateDefault();
            try
            {
                GhostControllerTracker tracker = new GhostControllerTracker();
                float fadeDuration = config.GhostFadeDurationSeconds;
                float dt = WeaponTestHarness.DefaultDeltaTime; // 0.0125s -> 8 frames = exact 0.10s
                int expectedFrames = Mathf.RoundToInt(fadeDuration / dt);
                Assert.AreEqual(8, expectedFrames);

                // Fade in (> 5cm): linear ramp from 0 to 1 over exact 0.1s
                float prevAlpha = 0f;
                for (int f = 1; f <= expectedFrames; f++)
                {
                    tracker.Update(config.GhostShowOffsetMeters + 0.005f, dt, config);
                    Assert.IsTrue(tracker.IsVisible);
                    Assert.Greater(tracker.Alpha, prevAlpha);
                    float expectedAlpha = Mathf.Clamp01((f * dt) / fadeDuration);
                    Assert.AreEqual(expectedAlpha, tracker.Alpha, 1e-4f, $"Fade-in alpha mismatch at frame {f}.");
                    if (f < expectedFrames)
                    {
                        Assert.Less(tracker.Alpha, 1.0f);
                    }

                    prevAlpha = tracker.Alpha;
                }

                Assert.AreEqual(1.0f, tracker.Alpha, 1e-5f);

                // Inside hysteresis band (4cm): remains fully visible at alpha = 1
                tracker.Update(0.04f, dt, config);
                Assert.IsTrue(tracker.IsVisible);
                Assert.AreEqual(1.0f, tracker.Alpha, 1e-5f);

                // Fade out (< 3cm): linear ramp from 1 to 0 over exact 0.1s
                prevAlpha = 1.0f;
                for (int f = 1; f <= expectedFrames; f++)
                {
                    tracker.Update(config.GhostHideOffsetMeters - 0.005f, dt, config);
                    Assert.IsFalse(tracker.IsVisible);
                    Assert.Less(tracker.Alpha, prevAlpha);
                    float expectedAlpha = Mathf.Clamp01(1f - (f * dt) / fadeDuration);
                    Assert.AreEqual(expectedAlpha, tracker.Alpha, 1e-4f, $"Fade-out alpha mismatch at frame {f}.");
                    if (f < expectedFrames)
                    {
                        Assert.Greater(tracker.Alpha, 0.0f);
                    }

                    prevAlpha = tracker.Alpha;
                }

                Assert.AreEqual(0.0f, tracker.Alpha, 1e-5f);

                // Mid-fade reversal: fade in for 0.05s (alpha = 0.5), then reverse -> reaches 0 in 0.05s without jump
                for (int f = 0; f < 4; f++)
                {
                    tracker.Update(config.GhostShowOffsetMeters + 0.01f, dt, config);
                }

                Assert.AreEqual(0.5f, tracker.Alpha, 1e-4f);
                for (int f = 1; f <= 4; f++)
                {
                    tracker.Update(config.GhostHideOffsetMeters - 0.01f, dt, config);
                    Assert.AreEqual(0.5f - f * 0.125f, tracker.Alpha, 1e-4f);
                }

                Assert.AreEqual(0.0f, tracker.Alpha, 1e-5f);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }

            // End-to-end session verification: over-draw triggers 0.1s fade in & out; 60-deg wrist bend triggers 0 alpha.
            WeaponTestHarness harness = new WeaponTestHarness();
            try
            {
                float dt = WeaponTestHarness.DefaultDeltaTime;
                Vector3 bowPos = Vector3.zero;
                harness.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    bowPos,
                    Quaternion.identity,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn,
                    dt);

                // Settle at full draw (55cm)
                strIn.Position = harness.Profile.GetLocalDrawnNockPosition(0.55f);
                for (int f = 0; f < 20; f++)
                {
                    harness.StepByRole(HandSide.Left, bowIn, strIn, dt);
                }

                // Wrist bend alone up to 60 deg -> alpha remains 0
                bowIn.Rotation = Quaternion.Euler(0f, 60f, 0f);
                for (int f = 0; f < 10; f++)
                {
                    WeaponFrameOutput bentOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt);
                    Assert.IsFalse(bentOut.LeftHand.IsGhostControllerVisible);
                    Assert.AreEqual(0f, bentOut.LeftHand.GhostControllerAlpha, 1e-5f);
                }

                bowIn.Rotation = Quaternion.identity;
                harness.StepByRole(HandSide.Left, bowIn, strIn, dt);

                // Over-draw by +6cm (> 5cm) -> fades 0 -> 1 over 8 frames (0.1s)
                strIn.Position = harness.Profile.GetLocalDrawnNockPosition(0.61f);
                WeaponFrameOutput fadeInOut = default;
                for (int f = 1; f <= 8; f++)
                {
                    fadeInOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt);
                    Assert.IsTrue(fadeInOut.RightHand.IsGhostControllerVisible);
                    Assert.AreEqual(f * 0.125f, fadeInOut.RightHand.GhostControllerAlpha, 1e-3f);
                }

                // Return to +2cm (< 3cm) -> fades 1 -> 0 over 8 frames (0.1s)
                strIn.Position = harness.Profile.GetLocalDrawnNockPosition(0.57f);
                WeaponFrameOutput fadeOutOut = default;
                for (int f = 1; f <= 8; f++)
                {
                    fadeOutOut = harness.StepByRole(HandSide.Left, bowIn, strIn, dt);
                    Assert.IsFalse(fadeOutOut.RightHand.IsGhostControllerVisible);
                    Assert.AreEqual(1f - f * 0.125f, fadeOutOut.RightHand.GhostControllerAlpha, 1e-3f);
                }

                Assert.AreEqual(0f, fadeOutOut.RightHand.GhostControllerAlpha, 1e-5f);
            }
            finally
            {
                harness.Dispose();
            }
        }
    }
}

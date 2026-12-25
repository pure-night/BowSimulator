using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Weapons
{
    public sealed class WeaponProfileAndCurveTests
    {
        [Test]
        public void A10_PersonalMaxDraw_ScalesAndProducesSameFullSpeedAcross45_55_70Cm()
        {
            int[] validCmValues = { 45, 55, 70 };
            foreach (int cm in validCmValues)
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

                    float maxDraw = cm * 0.01f;
                    strIn.Position = bowPos + bowRot * harness.Profile.GetLocalDrawnNockPosition(maxDraw);
                    for (int i = 0; i < 20; i++)
                    {
                        harness.StepByRole(HandSide.Left, bowIn, strIn);
                    }

                    strIn.GripValue = 0f;
                    WeaponFrameOutput shotOutput = harness.StepByRole(HandSide.Left, bowIn, strIn);
                    Assert.IsTrue(shotOutput.Shot.HasShot, $"Expected shot at {cm}cm max draw.");
                    Assert.AreEqual(48.0f, shotOutput.Shot.InitialSpeedMetersPerSecond, 0.05f, $"Full draw speed mismatch at {cm}cm.");
                    Assert.AreEqual(34.56f, shotOutput.Shot.EnergyJoules, 0.05f, $"Full draw energy mismatch at {cm}cm.");
                }
                finally
                {
                    harness.Dispose();
                }
            }
        }

        [Test]
        public void A10_PersonalMaxDraw_RejectsOutOfRangeAndDefersWhileNocked()
        {
            WeaponTestHarness harness = new WeaponTestHarness(personalMaxDrawCm: 55);
            try
            {
                Assert.IsFalse(harness.Session.TrySetPersonalMaxDrawCm(44));
                Assert.AreEqual(55, harness.Session.PersonalDrawSettings.ConfiguredMaxDrawCm);

                Assert.IsFalse(harness.Session.TrySetPersonalMaxDrawCm(71));
                Assert.AreEqual(55, harness.Session.PersonalDrawSettings.ConfiguredMaxDrawCm);

                Assert.IsTrue(harness.Session.TrySetPersonalMaxDrawCm(60));
                Assert.AreEqual(60, harness.Session.PersonalDrawSettings.ActiveMaxDrawCm);

                // Nock arrow -> changing personal max draw must defer until next nock
                harness.GrabBowAndNockArrow(
                    HandSide.Left,
                    NockSide.Left,
                    Vector3.zero,
                    Quaternion.identity,
                    out HandFrameInput bowIn,
                    out HandFrameInput strIn);

                Assert.IsTrue(harness.Session.TrySetPersonalMaxDrawCm(45));
                Assert.AreEqual(45, harness.Session.PersonalDrawSettings.ConfiguredMaxDrawCm);
                Assert.AreEqual(60, harness.Session.PersonalDrawSettings.ActiveMaxDrawCm);

                // Cancel (release at < 5%) -> deferred value applies
                strIn.GripValue = 0f;
                harness.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.AreEqual(45, harness.Session.PersonalDrawSettings.ActiveMaxDrawCm);
            }
            finally
            {
                harness.Dispose();
            }
        }

        [Test]
        public void LongbowCurve_MatchesSpecTableForAllSamplePoints()
        {
            WeaponProfile longbow = WeaponProfile.CreateDefaultLongbow();
            try
            {
                float[] ratios = { 0.05f, 0.10f, 0.25f, 0.50f, 0.75f, 0.90f, 1.00f };
                float[] expectedSpeeds = { 2.4f, 4.8f, 12.0f, 24.0f, 36.0f, 43.2f, 48.0f };
                float[] expectedEnergies = { 0.0864f, 0.3456f, 2.16f, 8.64f, 19.44f, 27.9936f, 34.56f };

                for (int i = 0; i < ratios.Length; i++)
                {
                    Assert.AreEqual(ratios[i], longbow.EvaluateForceRatio(ratios[i]), 1e-4f);
                    Assert.AreEqual(expectedEnergies[i], longbow.EvaluateEnergyJoules(ratios[i]), 0.01f);
                    Assert.AreEqual(expectedSpeeds[i], longbow.EvaluateInitialSpeedMetersPerSecond(ratios[i]), 0.01f);
                }
            }
            finally
            {
                Object.DestroyImmediate(longbow);
            }
        }

        [Test]
        public void F1_LetOffCurveProfile_MatchesFivePointsWithinHalfPercentAndFiresWithoutCodeChanges()
        {
            WeaponProfile f1Profile = F1TestProfileFactory.CreateLetOffTestProfile();
            WeaponProfile longbowProfile = WeaponProfile.CreateDefaultLongbow();
            try
            {
                Assert.AreEqual(0.68725f, f1Profile.ComputeTotalCurveArea(), 1e-4f);

                // Body scale check: standard 50cm -> 55cm personal = 50cm, 70cm personal = 63.636cm
                Assert.AreEqual(0.50f, f1Profile.ComputePersonalMaxDrawMeters(0.55f), 1e-4f);
                Assert.AreEqual(0.63636f, f1Profile.ComputePersonalMaxDrawMeters(0.70f), 1e-3f);

                float[] drawRatios = { 0.05f, 0.25f, 0.50f, 0.75f, 1.00f };
                float[] expectedForces = { 0.183f, 0.775f, 1.000f, 0.733f, 0.250f };
                float[] expectedSpeeds = { 4.47f, 21.66f, 38.88f, 50.44f, 54.77f };

                float prevEnergy = -1f;
                for (int i = 0; i < drawRatios.Length; i++)
                {
                    float x = drawRatios[i];
                    float force = f1Profile.EvaluateForceRatio(x);
                    float energy = f1Profile.EvaluateEnergyJoules(x);
                    float speed = f1Profile.EvaluateInitialSpeedMetersPerSecond(x);

                    Assert.AreEqual(expectedForces[i], force, 0.005f, $"Force mismatch at {x:P0}");
                    Assert.Greater(energy, prevEnergy, $"Energy must strictly increase at {x:P0}");
                    prevEnergy = energy;

                    float relativeError = Mathf.Abs(speed - expectedSpeeds[i]) / expectedSpeeds[i];
                    Assert.LessOrEqual(relativeError, 0.005f, $"Speed error {relativeError:P3} > 0.5% at {x:P0}");

                    // Execute actual shot through WeaponExecutionSession using F1 profile
                    WeaponTestHarness harness = new WeaponTestHarness(profile: f1Profile, personalMaxDrawCm: 55);
                    try
                    {
                        harness.GrabBowAndNockArrow(
                            HandSide.Left,
                            NockSide.Left,
                            Vector3.zero,
                            Quaternion.identity,
                            out HandFrameInput bowIn,
                            out HandFrameInput strIn);

                        float drawMeters = f1Profile.ComputePersonalMaxDrawMeters(0.55f) * x;
                        strIn.Position = f1Profile.GetLocalDrawnNockPosition(drawMeters);
                        for (int f = 0; f < 20; f++)
                        {
                            harness.StepByRole(HandSide.Left, bowIn, strIn);
                        }

                        strIn.GripValue = 0f;
                        WeaponFrameOutput shotOutput = harness.StepByRole(HandSide.Left, bowIn, strIn);
                        Assert.IsTrue(shotOutput.Shot.HasShot, $"F1 should fire at {x:P0}");
                        float runtimeErr = Mathf.Abs(shotOutput.Shot.InitialSpeedMetersPerSecond - expectedSpeeds[i]) / expectedSpeeds[i];
                        Assert.LessOrEqual(runtimeErr, 0.005f, $"F1 runtime speed error > 0.5% at {x:P0}");
                    }
                    finally
                    {
                        Object.DestroyImmediate(harness.Config);
                    }
                }

                // End force is 25% of peak force
                Assert.AreEqual(0.25f, f1Profile.EvaluateForceRatio(1.0f), 1e-4f);
                // Longbow profile unaffected
                Assert.AreEqual(48.0f, longbowProfile.EvaluateInitialSpeedMetersPerSecond(1.0f), 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(f1Profile);
                Object.DestroyImmediate(longbowProfile);
            }
        }
    }
}

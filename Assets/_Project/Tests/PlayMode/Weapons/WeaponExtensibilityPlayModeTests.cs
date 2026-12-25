using System.Collections;
using System.Collections.Generic;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Weapons
{
    public sealed class WeaponExtensibilityPlayModeTests
    {
        [UnityTest]
        public IEnumerator F1_LetOffProfile_FiresThroughSameWeaponControllerWithoutCodeChanges()
        {
            WeaponProfile f1Profile = PlayModeF1ProfileFactory.CreateLetOffTestProfile();
            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(profile: f1Profile, personalMaxDrawCm: 55);
            try
            {
                yield return null;

                Vector3 bowPos = new Vector3(0f, 1.3f, 0f);
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowPos, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);

                // Draw 100% of F1 50cm standard draw -> expected speed 54.77 m/s, force ratio 0.25
                strIn.Position = bowPos + f1Profile.GetLocalDrawnNockPosition(0.50f);
                WeaponFrameOutput drawn = default;
                for (int f = 0; f < 20; f++)
                {
                    drawn = driver.StepByRole(HandSide.Left, bowIn, strIn);
                }

                Assert.AreEqual(0.25f, drawn.Weapon.ForceRatio, 0.005f);

                strIn.GripValue = 0f;
                WeaponFrameOutput shotOut = driver.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsTrue(shotOut.Shot.HasShot);
                float relErr = Mathf.Abs(shotOut.Shot.InitialSpeedMetersPerSecond - 54.77f) / 54.77f;
                Assert.LessOrEqual(relErr, 0.005f);
                Assert.AreEqual(1, driver.FiredShots.Count);
            }
            finally
            {
                driver.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator F2_LatchedWeaponProcedureAndTriggerSignal_PassesF2_1ThroughF2_7InPlayMode()
        {
            int[] lockCauses = { 0, 1, 2 }; // Menu, GripHand FullLoss, SystemOverlay
            foreach (int cause in lockCauses)
            {
                PlayModeWeaponDriver driver = new PlayModeWeaponDriver(
                    profile: PlayModeF2ProfileFactory.CreateLatchedTestProfile(),
                    loadingProcedure: new PlayModeF2LatchedLoadingProcedure(),
                    fireSignal: new PlayModeF2TriggerFireSignal(),
                    personalMaxDrawCm: 55);
                try
                {
                    yield return null;

                    Vector3 gripPos = new Vector3(0f, 1.3f, 0f);
                    Vector3 restingNock = gripPos + driver.Profile.GetLocalRestingNockPosition();
                    List<GrabCandidate> lCands = new List<GrabCandidate> { new GrabCandidate(GrabCandidateKind.GroundBow, 1, gripPos, true) };
                    List<GrabCandidate> rCands = new List<GrabCandidate>();

                    HandFrameInput gripIn = HandFrameInput.CreateConnected(gripPos, Quaternion.identity, 0f, grabCandidates: lCands);
                    HandFrameInput drawIn = HandFrameInput.CreateConnected(restingNock, Quaternion.identity, 0f, grabCandidates: rCands);
                    driver.Step(gripIn, drawIn);

                    gripIn.GripValue = 0.85f;
                    driver.Step(gripIn, drawIn);
                    lCands.Clear();

                    rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowString, 2, restingNock, true));
                    drawIn.GripValue = 0.85f;
                    driver.Step(gripIn, drawIn);
                    rCands.Clear();

                    // Cock to 100% (40cm) -> latches
                    drawIn.Position = gripPos + driver.Profile.GetLocalDrawnNockPosition(0.40f);
                    for (int f = 0; f < 5; f++)
                    {
                        driver.Step(gripIn, drawIn);
                    }

                    Assert.IsTrue(driver.Controller.Session.LoadingProcedure.IsTensionLatched);

                    // Release cocking hand and place 70cm away
                    drawIn.GripValue = 0f;
                    drawIn.Position = gripPos + new Vector3(0.70f, 0f, 0f);
                    driver.Step(gripIn, drawIn);

                    // Load projectile
                    WeaponFrameOutput loaded = driver.Step(gripIn, drawIn, externalLoadRequested: true);
                    Assert.IsTrue(loaded.Events.HasArrowNocked);
                    Assert.AreEqual(HandState.Empty, loaded.RightHand.State);
                    Assert.That(Vector3.Distance(drawIn.Position, loaded.RightHand.VirtualPosition), Is.LessThan(0.001f));

                    // F2-5: Lock & fire 10 times -> 0 shots
                    bool menu = cause == 0;
                    bool sys = cause == 2;
                    if (cause == 1)
                    {
                        gripIn.IsConnected = false;
                    }

                    for (int s = 0; s < 10; s++)
                    {
                        WeaponFrameOutput o = driver.Step(gripIn, drawIn, isMenuOpen: menu, isSystemOverlay: sys, externalFireSignal: true);
                        Assert.IsFalse(o.Shot.HasShot);
                        Assert.IsTrue(o.Weapon.IsSafetyLocked);
                    }

                    // F2-6: Clear lock cause, stay > 10cm for 1s -> still locked
                    gripIn.IsConnected = true;
                    gripIn.Position = gripPos + new Vector3(0.20f, 0f, 0f);
                    for (int f = 0; f < 55; f++)
                    {
                        driver.Step(gripIn, drawIn, dt: 0.02f);
                    }

                    Assert.IsTrue(driver.Controller.LastOutput.Weapon.IsSafetyLocked);

                    // Return ONLY grip hand within 10cm for 0.2s (other hand stays 70cm away) -> unlocks
                    gripIn.Position = gripPos + new Vector3(0.04f, 0f, 0f);
                    for (int f = 0; f < 10; f++)
                    {
                        driver.Step(gripIn, drawIn, dt: 0.02f);
                    }

                    Assert.IsFalse(driver.Controller.LastOutput.Weapon.IsSafetyLocked);
                    Assert.AreEqual(HandState.Empty, driver.Controller.LastOutput.RightHand.State);

                    // Wait 1s without new signal -> 0 shots
                    for (int f = 0; f < 50; f++)
                    {
                        driver.Step(gripIn, drawIn, dt: 0.02f, externalFireSignal: false);
                    }

                    Assert.AreEqual(0, driver.FiredShots.Count);

                    // 1 new trigger signal -> 1 shot at 57.7m/s!
                    WeaponFrameOutput shotOut = driver.Step(gripIn, drawIn, dt: 0.02f, externalFireSignal: true);
                    Assert.IsTrue(shotOut.Shot.HasShot);
                    Assert.AreEqual(1, driver.FiredShots.Count);
                    Assert.AreEqual(57.735f, driver.FiredShots[0].InitialSpeedMetersPerSecond, 0.1f);
                }
                finally
                {
                    driver.Dispose();
                }
            }
        }
    }
}

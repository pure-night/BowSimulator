using System.Collections;
using System.Collections.Generic;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Weapons
{
    public sealed class BowInteractionPlayModeTests
    {
        [UnityTest]
        public IEnumerator A2_All16Combinations_NockRetrieveRenockAndFireThroughComponent()
        {
            HandSide[] bowHands = { HandSide.Left, HandSide.Right };
            NockSide[] sides = { NockSide.Left, NockSide.Right };
            GripMode[] modes = { GripMode.Hold, GripMode.Toggle };

            foreach (HandSide bowHand in bowHands)
            {
                foreach (NockSide side in sides)
                {
                    foreach (GripMode leftMode in modes)
                    {
                        foreach (GripMode rightMode in modes)
                        {
                            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(leftMode: leftMode, rightMode: rightMode);
                            try
                            {
                                yield return null;

                                HandSide strHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                                GripMode strMode = strHand == HandSide.Left ? leftMode : rightMode;
                                Vector3 bowPos = new Vector3(0f, 1.3f, 0f);
                                Quaternion bowRot = Quaternion.identity;

                                WeaponFrameOutput nockOut = driver.GrabBowAndNockArrow(bowHand, side, bowPos, bowRot, out HandFrameInput bowIn, out HandFrameInput strIn);
                                Assert.IsTrue(nockOut.Events.HasArrowNocked);
                                Assert.AreEqual(side, nockOut.Weapon.NockSide);

                                // Retrieve 1x
                                Vector3 restNock = bowPos + bowRot * driver.Profile.GetLocalRestingNockPosition();
                                strIn.Position = restNock + Vector3.forward * 0.085f;
                                strIn.ArrowNockPosition = strIn.Position;
                                WeaponFrameOutput retOut = driver.StepByRole(bowHand, bowIn, strIn);
                                Assert.IsTrue(retOut.Events.HasArrowRetrieved);

                                // Wait cooldown & re-nock
                                strIn.Position = restNock;
                                strIn.ArrowNockPosition = restNock;
                                bool renocked = false;
                                for (int f = 0; f < 30; f++)
                                {
                                    if (driver.StepByRole(bowHand, bowIn, strIn).Events.HasArrowNocked)
                                    {
                                        renocked = true;
                                        break;
                                    }
                                }

                                Assert.IsTrue(renocked);

                                // Full draw & settle 0.2s alignment
                                strIn.Position = bowPos + bowRot * driver.Profile.GetLocalDrawnNockPosition(0.55f);
                                for (int f = 0; f < 20; f++)
                                {
                                    driver.StepByRole(bowHand, bowIn, strIn);
                                }

                                strIn.GripValue = strMode == GripMode.Hold ? 0f : 0.85f;
                                WeaponFrameOutput shotOut = driver.StepByRole(bowHand, bowIn, strIn);
                                Assert.IsTrue(shotOut.Shot.HasShot);
                                Assert.AreEqual(1, driver.FiredShots.Count);
                                Assert.AreEqual(48.0f, driver.FiredShots[0].InitialSpeedMetersPerSecond, 0.1f);
                            }
                            finally
                            {
                                driver.Dispose();
                            }
                        }
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator A3_BowHandoff_TenRoundTripsKeepPerHandGripMode()
        {
            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(leftMode: GripMode.Toggle, rightMode: GripMode.Hold);
            try
            {
                yield return null;

                Vector3 pos = new Vector3(0f, 1.3f, 0f);
                List<GrabCandidate> lCands = new List<GrabCandidate>();
                List<GrabCandidate> rCands = new List<GrabCandidate>();
                HandFrameInput left = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: lCands);
                HandFrameInput right = HandFrameInput.CreateConnected(pos, Quaternion.identity, 0f, grabCandidates: rCands);
                driver.Step(left, right);

                lCands.Add(new GrabCandidate(GrabCandidateKind.GroundBow, 1, pos, true));
                left.GripValue = 0.85f;
                driver.Step(left, right);
                lCands.Clear();
                left.GripValue = 0f;
                driver.Step(left, right);

                for (int i = 0; i < 10; i++)
                {
                    rCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                    right.GripValue = 0.85f;
                    WeaponFrameOutput toR = driver.Step(left, right);
                    rCands.Clear();
                    Assert.IsTrue(toR.Events.HasBowHandedOff);
                    Assert.AreEqual(GripMode.Hold, driver.Controller.Session.GetActiveGripMode(HandSide.Right));

                    lCands.Add(new GrabCandidate(GrabCandidateKind.OppositeBowGrip, 1, pos, true));
                    left.GripValue = 0.85f;
                    WeaponFrameOutput toL = driver.Step(left, right);
                    lCands.Clear();
                    Assert.IsTrue(toL.Events.HasBowHandedOff);
                    Assert.AreEqual(GripMode.Toggle, driver.Controller.Session.GetActiveGripMode(HandSide.Left));
                    Assert.AreEqual(HandState.WaitingForNewPress, driver.Controller.Session.GetHandState(HandSide.Right));

                    left.GripValue = 0f;
                    right.GripValue = 0f;
                    driver.Step(left, right);
                }

                yield return null;
            }
            finally
            {
                driver.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator A4_And_A5_OneToOneTrackingAndGhostControllerHysteresis()
        {
            PlayModeWeaponDriver driver = new PlayModeWeaponDriver();
            try
            {
                yield return null;

                // A4: Unobstructed 2m/s movement and 360 deg/s rotation
                for (int i = 0; i < 20; i++)
                {
                    float t = i * PlayModeWeaponDriver.FixedDeltaTime;
                    Vector3 pos = new Vector3(2f * t, 1.3f, 0f);
                    Quaternion rot = Quaternion.Euler(0f, 360f * t, 0f);
                    WeaponFrameOutput outFrame = driver.Step(
                        HandFrameInput.CreateConnected(pos, rot),
                        HandFrameInput.CreateConnected(pos + Vector3.right * 0.3f, rot));
                    Assert.LessOrEqual(Vector3.Distance(outFrame.LeftHand.VirtualPosition, pos), 0.001f);
                    Assert.LessOrEqual(Quaternion.Angle(outFrame.LeftHand.VirtualRotation, rot), 0.1f);
                    Assert.IsFalse(outFrame.LeftHand.IsGhostControllerVisible);
                }

                // A5: Over-draw beyond 55cm triggers ghost controller (>5cm show, <3cm hide, 0 flicker)
                driver.Controller.Session.ResetSession();
                Vector3 bowPos = new Vector3(0f, 1.3f, 0f);
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowPos, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);

                strIn.Position = bowPos + driver.Profile.GetLocalDrawnNockPosition(0.55f);
                for (int f = 0; f < 20; f++)
                {
                    driver.StepByRole(HandSide.Left, bowIn, strIn);
                }

                // Oscillate around +5cm past max draw (0.60m +/- 0.005m) -> turns visible once, 0 reversals!
                bool showed = false;
                int reversals = 0;
                for (int f = 0; f < 400; f++)
                {
                    float extra = 0.05f + Mathf.Sin(f * 0.25f) * 0.005f;
                    strIn.Position = bowPos + driver.Profile.GetLocalDrawnNockPosition(0.55f + extra);
                    WeaponFrameOutput o = driver.StepByRole(HandSide.Left, bowIn, strIn);
                    if (!showed && o.RightHand.IsGhostControllerVisible)
                    {
                        showed = true;
                    }
                    else if (showed && !o.RightHand.IsGhostControllerVisible)
                    {
                        reversals++;
                    }
                }

                Assert.IsTrue(showed);
                Assert.AreEqual(0, reversals);
                yield return null;
            }
            finally
            {
                driver.Dispose();
            }
        }
    }
}

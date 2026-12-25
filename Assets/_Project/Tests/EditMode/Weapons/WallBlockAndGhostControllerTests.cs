using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Weapons
{
    public sealed class WallBlockAndGhostControllerTests
    {
        [Test]
        public void A5_GhostControllerHysteresis_ZeroFlickerAt5cmAnd3cmBoundaries()
        {
            BowInteractionConfig config = BowInteractionConfig.CreateDefault();
            try
            {
                GhostControllerTracker tracker = new GhostControllerTracker();
                float dt = 1f / 80f;

                // Oscillate +/-0.5cm around 5cm boundary (4.5cm ~ 5.5cm) for 5s -> at most 1 transition (false -> true), 0 reversals!
                bool hasTurnedOn = false;
                int reversals = 0;
                for (int i = 0; i < 400; i++)
                {
                    float offset = 0.05f + Mathf.Sin(i * 0.3f) * 0.005f;
                    tracker.Update(offset, dt, config);
                    if (!hasTurnedOn && tracker.IsVisible)
                    {
                        hasTurnedOn = true;
                    }
                    else if (hasTurnedOn && !tracker.IsVisible)
                    {
                        reversals++;
                    }
                }

                Assert.IsTrue(hasTurnedOn);
                Assert.AreEqual(0, reversals, "Ghost controller flickered at 5cm boundary.");

                // Oscillate +/-0.5cm around 3cm boundary (2.5cm ~ 3.5cm) for 5s -> at most 1 transition (true -> false), 0 reversals!
                bool hasTurnedOff = false;
                int offReversals = 0;
                for (int i = 0; i < 400; i++)
                {
                    float offset = 0.03f - Mathf.Sin(i * 0.3f) * 0.005f;
                    tracker.Update(offset, dt, config);
                    if (!hasTurnedOff && !tracker.IsVisible)
                    {
                        hasTurnedOff = true;
                    }
                    else if (hasTurnedOff && tracker.IsVisible)
                    {
                        offReversals++;
                    }
                }

                Assert.IsTrue(hasTurnedOff);
                Assert.AreEqual(0, offReversals, "Ghost controller flickered at 3cm boundary.");
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void S6_WallBlocking_TipBlockBowHandBlockStringHandBlock_ZeroFires_GrazingFiresNormally()
        {
            // 1. Arrow tip blocked within +1cm -> 0 fires, arrow drops
            MockWeaponObstacleQuery tipBlocker = new MockWeaponObstacleQuery
            {
                ArrowPathBlocker = (rest, tip, dir, extra) => extra >= 0.009f
            };
            WeaponTestHarness hTip = new WeaponTestHarness(obstacleQuery: tipBlocker);
            try
            {
                hTip.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, Vector3.zero, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                strIn.Position = hTip.Profile.GetLocalDrawnNockPosition(0.40f);
                WeaponFrameOutput drawOut = default;
                for (int f = 0; f < 20; f++)
                {
                    drawOut = hTip.StepByRole(HandSide.Left, bowIn, strIn);
                }

                Assert.IsTrue(drawOut.Weapon.IsWallBlocked);
                strIn.GripValue = 0f;
                WeaponFrameOutput relOut = hTip.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsFalse(relOut.Shot.HasShot);
                Assert.IsTrue(relOut.Events.HasDroppedArrow);
            }
            finally
            {
                hTip.Dispose();
            }

            // 2. Bow hand blocked by 6cm (> 5cm) -> 0 fires; blocked by 4cm (<= 5cm) -> fires normally!
            float bowClampOffset = 0.06f;
            MockWeaponObstacleQuery bowBlocker = new MockWeaponObstacleQuery
            {
                HandResolver = (hand, prev, target, radius) =>
                    hand == HandSide.Left ? target + Vector3.right * bowClampOffset : target
            };
            WeaponTestHarness hBow = new WeaponTestHarness(obstacleQuery: bowBlocker);
            try
            {
                hBow.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, Vector3.zero, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                strIn.Position = hBow.Profile.GetLocalDrawnNockPosition(0.40f);
                WeaponFrameOutput blockedOut = default;
                for (int f = 0; f < 20; f++)
                {
                    blockedOut = hBow.StepByRole(HandSide.Left, bowIn, strIn);
                }

                Assert.IsTrue(blockedOut.Weapon.IsWallBlocked);
                Assert.IsTrue(blockedOut.LeftHand.IsGhostControllerVisible);

                strIn.GripValue = 0f;
                WeaponFrameOutput failShot = hBow.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsFalse(failShot.Shot.HasShot);

                // Reduce obstacle offset to 4cm (<= 5cm, grazing) -> unblocked & fires!
                bowClampOffset = 0.04f;
                hBow.Session.ResetSession();
                hBow.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, Vector3.zero, Quaternion.identity, out bowIn, out strIn);
                strIn.Position = hBow.Profile.GetLocalDrawnNockPosition(0.40f);
                for (int f = 0; f < 20; f++)
                {
                    var grazing = hBow.StepByRole(HandSide.Left, bowIn, strIn);
                    Assert.IsFalse(grazing.Weapon.IsWallBlocked, $"Grazing frame {f}");
                    Assert.LessOrEqual(grazing.Weapon.StringHandObstacleOffsetMeters, 0.05f);
                }

                strIn.GripValue = 0f;
                WeaponFrameOutput okShot = hBow.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsTrue(okShot.Shot.HasShot);
            }
            finally
            {
                hBow.Dispose();
            }

            // 3. String hand blocked by 6cm (> 5cm) -> 0 fires; returns to 2.5cm (< 3cm) -> unblocks and fires!
            float strClampOffset = 0.06f;
            MockWeaponObstacleQuery strBlocker = new MockWeaponObstacleQuery
            {
                HandResolver = (hand, prev, target, radius) =>
                    hand == HandSide.Right ? target + Vector3.right * strClampOffset : target
            };
            WeaponTestHarness hStr = new WeaponTestHarness(obstacleQuery: strBlocker);
            try
            {
                hStr.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, Vector3.zero, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                strIn.Position = hStr.Profile.GetLocalDrawnNockPosition(0.40f);
                WeaponFrameOutput strBlocked = default;
                for (int f = 0; f < 20; f++)
                {
                    strBlocked = hStr.StepByRole(HandSide.Left, bowIn, strIn);
                }

                Assert.IsTrue(strBlocked.Weapon.IsWallBlocked);
                Assert.IsTrue(strBlocked.RightHand.IsGhostControllerVisible);

                // Still blocked at 4cm (hysteresis: needs < 3cm to clear once blocked!)
                strClampOffset = 0.04f;
                WeaponFrameOutput stillBlocked = hStr.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsTrue(stillBlocked.Weapon.IsWallBlocked);

                // Release while blocked -> 0 fires, drops arrow
                strIn.GripValue = 0f;
                WeaponFrameOutput strFailShot = hStr.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsFalse(strFailShot.Shot.HasShot);
                Assert.IsTrue(strFailShot.Events.HasDroppedArrow);

                // Re-nock, block at 6cm, then pull free to 2.5cm (< 3cm) -> unblocks immediately and fires!
                hStr.Session.ResetSession();
                strClampOffset = 0.06f;
                hStr.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, Vector3.zero, Quaternion.identity, out bowIn, out strIn);
                strIn.Position = hStr.Profile.GetLocalDrawnNockPosition(0.40f);
                for (int f = 0; f < 20; f++)
                {
                    hStr.StepByRole(HandSide.Left, bowIn, strIn);
                }

                strClampOffset = 0.025f;
                WeaponFrameOutput unblocked = hStr.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsFalse(unblocked.Weapon.IsWallBlocked);

                strIn.GripValue = 0f;
                WeaponFrameOutput strOkShot = hStr.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsTrue(strOkShot.Shot.HasShot);
            }
            finally
            {
                hStr.Dispose();
            }

            // 4. Over-drawing past max draw (no wall) -> ghost shows, NOT wall-blocked, fires normally!
            WeaponTestHarness hOver = new WeaponTestHarness();
            try
            {
                hOver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, Vector3.zero, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                strIn.Position = hOver.Profile.GetLocalDrawnNockPosition(0.70f); // 15cm beyond 55cm max draw
                WeaponFrameOutput overOut = default;
                for (int f = 0; f < 20; f++)
                {
                    overOut = hOver.StepByRole(HandSide.Left, bowIn, strIn);
                }

                Assert.IsFalse(overOut.Weapon.IsWallBlocked);
                Assert.IsTrue(overOut.RightHand.IsGhostControllerVisible);

                strIn.GripValue = 0f;
                WeaponFrameOutput overShot = hOver.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsTrue(overShot.Shot.HasShot);
                Assert.AreEqual(48.0f, overShot.Shot.InitialSpeedMetersPerSecond, 0.05f);
            }
            finally
            {
                hOver.Dispose();
            }
        }

        [Test]
        public void N9_9_LimbOnlyWallBlock_4Point9cmFiresInVisibleDirection_5Point1cmBlocksWithZeroJitter()
        {
            // At 55cm full draw, nock distance from grip is R = sqrt(0.04^2 + 0.71^2) = 0.711126m.
            // Chord offset c = 2 * R * sin(angle / 2) => angle = 2 * asin(c / (2 * R)).
            float r = Mathf.Sqrt(0.04f * 0.04f + 0.71f * 0.71f);
            float angleFor49mm = 2f * Mathf.Asin(0.049f / (2f * r)) * Mathf.Rad2Deg;
            float angleFor51mm = 2f * Mathf.Asin(0.051f / (2f * r)) * Mathf.Rad2Deg;

            // Case 1: 4.9cm obstacle offset -> fires in visible stopped direction!
            MockWeaponObstacleQuery query49 = new MockWeaponObstacleQuery
            {
                BowRotationResolver = (grip, unobstructed, reference, draw, side, prof) =>
                    Quaternion.Euler(0f, angleFor49mm, 0f) * unobstructed
            };
            WeaponTestHarness h49 = new WeaponTestHarness(obstacleQuery: query49);
            try
            {
                h49.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, Vector3.zero, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                strIn.Position = h49.Profile.GetLocalDrawnNockPosition(0.55f);

                WeaponFrameOutput stableOut = default;
                Quaternion prevRot = Quaternion.identity;
                for (int f = 0; f < 25; f++)
                {
                    stableOut = h49.StepByRole(HandSide.Left, bowIn, strIn);
                    if (f > 20)
                    {
                        Assert.LessOrEqual(Quaternion.Angle(prevRot, stableOut.Weapon.BowRotation), 0.01f, "Limb jitter detected.");
                    }

                    prevRot = stableOut.Weapon.BowRotation;
                }

                Assert.AreEqual(0.049f, stableOut.Weapon.StringHandObstacleOffsetMeters, 0.001f);
                Assert.IsFalse(stableOut.Weapon.IsWallBlocked);

                Vector3 expectedVisibleDir = stableOut.Weapon.ArrowDirection;
                strIn.GripValue = 0f;
                WeaponFrameOutput shotOut = h49.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsTrue(shotOut.Shot.HasShot);
                Assert.LessOrEqual(Vector3.Angle(expectedVisibleDir, shotOut.Shot.Direction), 0.1f);
            }
            finally
            {
                h49.Dispose();
            }

            // Case 2: 5.1cm obstacle offset -> blocked, 0 fires!
            MockWeaponObstacleQuery query51 = new MockWeaponObstacleQuery
            {
                BowRotationResolver = (grip, unobstructed, reference, draw, side, prof) =>
                    Quaternion.Euler(0f, angleFor51mm, 0f) * unobstructed
            };
            WeaponTestHarness h51 = new WeaponTestHarness(obstacleQuery: query51);
            try
            {
                h51.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, Vector3.zero, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                strIn.Position = h51.Profile.GetLocalDrawnNockPosition(0.55f);

                WeaponFrameOutput blockedOut = default;
                for (int f = 0; f < 25; f++)
                {
                    blockedOut = h51.StepByRole(HandSide.Left, bowIn, strIn);
                }

                Assert.AreEqual(0.051f, blockedOut.Weapon.StringHandObstacleOffsetMeters, 0.001f);
                Assert.IsTrue(blockedOut.Weapon.IsWallBlocked);

                strIn.GripValue = 0f;
                WeaponFrameOutput noShot = h51.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsFalse(noShot.Shot.HasShot);
                Assert.IsTrue(noShot.Events.HasDroppedArrow);
            }
            finally
            {
                h51.Dispose();
            }
        }
    }
}

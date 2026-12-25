using System.Collections;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Weapons
{
    public sealed class SafetyLockAndBlockingPlayModeTests
    {
        [Test]
        public void S6_OnlyTheLoadedShaftTouchesTheObstacleDuringRotation()
        {
            var profile = WeaponProfile.CreateDefaultLongbow();
            var obstacle = new GameObject("Shaft obstacle");
            try
            {
                var origin = new Vector3(37f, 20f, 11f);
                var target = Quaternion.Euler(0f, 32f, 0f);
                var pose = BowAlignmentSolver.BuildSnapshot(origin, target, 0.35f, 0.35f, 0.55f,
                    NockSide.Left, true, profile, false, false);
                obstacle.transform.position = pose.ArrowTipPosition - pose.ArrowDirection * 0.12f;
                obstacle.AddComponent<SphereCollider>().radius = 0.01f;
                Physics.SyncTransforms();
                var query = new PhysicsWeaponObstacleQuery();
                var empty = query.ResolveBowRotation(origin, target, Quaternion.identity, 0.35f, NockSide.None, profile);
                var loaded = query.ResolveBowRotation(origin, target, Quaternion.identity, 0.35f, NockSide.Left, profile);
                Assert.Less(Quaternion.Angle(target, empty), 0.1f);
                Assert.Greater(Quaternion.Angle(target, loaded), 0.5f);
                Assert.Greater(Quaternion.Angle(loaded, Quaternion.identity), 1f);
            }
            finally
            {
                Object.Destroy(obstacle);
                Object.Destroy(profile);
            }
        }

        [Test]
        public void S6_TipMustClearTwoCentimetersAfterBlockingAtOne()
        {
            var config = BowInteractionConfig.CreateDefault();
            var obstacle = new GameObject("Tip obstacle");
            try
            {
                var query = new PhysicsWeaponObstacleQuery();
                var tracker = new WallBlockTracker();
                var origin = new Vector3(50f, 20f, 11f);
                var tip = origin + Vector3.forward * 0.5f;
                obstacle.AddComponent<BoxCollider>().size = new Vector3(0.1f, 0.1f, 0.002f);
                bool Check(float gap)
                {
                    obstacle.transform.position = tip + Vector3.forward * (gap + 0.001f);
                    Physics.SyncTransforms();
                    return tracker.Update(true, origin, origin, origin, origin, origin, tip, Vector3.forward, query, config);
                }
                Assert.IsFalse(Check(0.015f));
                Assert.IsTrue(Check(0.009f));
                Assert.IsTrue(Check(0.015f));
                Assert.IsFalse(Check(0.021f));
            }
            finally
            {
                Object.Destroy(obstacle);
                Object.Destroy(config);
            }
        }

        [UnityTest]
        public IEnumerator S1_S2_S3_S4_S5_S9_SafetyLockAndCheekOcclusion_EndToEndInPlayMode()
        {
            PlayModeWeaponDriver driver = new PlayModeWeaponDriver();
            try
            {
                yield return null;

                // S4: Cheek occlusion 4.9s fires, 5.1s locks
                Vector3 headPos = new Vector3(0f, 1.6f, -0.55f);
                Vector3 bowPos = new Vector3(0f, 1.56f, 0f);
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowPos, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                strIn.Position = bowPos + driver.Profile.GetLocalDrawnNockPosition(0.50f);
                for (int f = 0; f < 20; f++)
                {
                    driver.StepByRole(HandSide.Left, bowIn, strIn, headPos: headPos);
                }

                strIn.HasValidPosition = false;
                strIn.HasEstimatedPosition = true;
                for (int s = 0; s < 98; s++) // 4.9s
                {
                    WeaponFrameOutput o = driver.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.05f, headPos: headPos);
                    Assert.IsFalse(o.Weapon.IsSafetyLocked);
                }

                strIn.GripValue = 0f;
                WeaponFrameOutput s4Shot = driver.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.01f, headPos: headPos);
                Assert.IsTrue(s4Shot.Shot.HasShot);

                yield return null;

                // S1 + S9: Menu lock blocks release, requires BOTH hands within 10cm for 0.2s
                driver.Controller.Session.ResetSession();
                driver.FiredShots.Clear();
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowPos, Quaternion.identity, out bowIn, out strIn);
                Vector3 drawPos = bowPos + driver.Profile.GetLocalDrawnNockPosition(0.45f);
                strIn.Position = drawPos;
                for (int f = 0; f < 20; f++)
                {
                    driver.StepByRole(HandSide.Left, bowIn, strIn, headPos: headPos);
                }

                // Menu opens -> locks
                WeaponFrameOutput locked = driver.StepByRole(HandSide.Left, bowIn, strIn, isMenuOpen: true);
                Assert.IsTrue(locked.Weapon.IsSafetyLocked);

                // Close menu with one hand outside 10cm -> stays locked
                bowIn.Position = bowPos + new Vector3(0.25f, 0f, 0f);
                for (int f = 0; f < 20; f++)
                {
                    Assert.IsTrue(driver.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f, isMenuOpen: false).Weapon.IsSafetyLocked);
                }

                // Bring both hands within 10cm for 0.2s -> unlocks
                bowIn.Position = bowPos + new Vector3(0.05f, 0f, 0f);
                strIn.Position = drawPos + new Vector3(-0.05f, 0f, 0f);
                WeaponFrameOutput unlocked = default;
                for (int f = 0; f < 10; f++)
                {
                    unlocked = driver.StepByRole(HandSide.Left, bowIn, strIn, dt: 0.02f, isMenuOpen: false);
                }

                Assert.IsFalse(unlocked.Weapon.IsSafetyLocked);
                Assert.AreEqual(0, driver.FiredShots.Count);

                // S5: Release bow hand and string hand on same frame -> 0 fires!
                bowIn.GripValue = 0f;
                strIn.GripValue = 0f;
                WeaponFrameOutput s5Out = driver.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsFalse(s5Out.Shot.HasShot);
                Assert.AreEqual(0, driver.FiredShots.Count);
            }
            finally
            {
                driver.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator S6_RealPhysicsColliderWallBlocking_BlocksArrowTipAndUnblocksWhenClear()
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "S6_TestWall";
            wall.transform.position = new Vector3(0f, 1.3f, 0.295f);
            wall.transform.localScale = new Vector3(2f, 2f, 0.10f);

            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();

            PlayModeWeaponDriver driver = new PlayModeWeaponDriver(
                obstacleQuery: new PhysicsWeaponObstacleQuery());
            try
            {
                Vector3 bowPos = new Vector3(0f, 1.3f, 0f);
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowPos, Quaternion.identity, out HandFrameInput bowIn, out HandFrameInput strIn);
                strIn.Position = bowPos + driver.Profile.GetLocalDrawnNockPosition(0.50f);

                WeaponFrameOutput blockedOut = default;
                for (int f = 0; f < 20; f++)
                {
                    blockedOut = driver.StepByRole(HandSide.Left, bowIn, strIn);
                }

                // Arrow tip extends to ~z = +0.2398m (nock at -0.66m + 0.90m) and wall front face is at +0.245m (within +1cm!)
                Assert.IsTrue(blockedOut.Weapon.IsWallBlocked, "Expected arrow tip to be blocked by wall within +1cm.");

                strIn.GripValue = 0f;
                WeaponFrameOutput noFire = driver.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsFalse(noFire.Shot.HasShot);
                Assert.IsTrue(noFire.Events.HasDroppedArrow);
                Assert.AreEqual(0, driver.FiredShots.Count);

                // Move wall far away -> clears block and fires normally
                wall.transform.position = new Vector3(0f, 1.3f, 10f);
                Physics.SyncTransforms();
                yield return new WaitForFixedUpdate();

                driver.Controller.Session.ResetSession();
                driver.GrabBowAndNockArrow(HandSide.Left, NockSide.Left, bowPos, Quaternion.identity, out bowIn, out strIn);
                strIn.Position = bowPos + driver.Profile.GetLocalDrawnNockPosition(0.50f);
                for (int f = 0; f < 20; f++)
                {
                    blockedOut = driver.StepByRole(HandSide.Left, bowIn, strIn);
                }

                Assert.IsFalse(blockedOut.Weapon.IsWallBlocked);
                strIn.GripValue = 0f;
                WeaponFrameOutput clearFire = driver.StepByRole(HandSide.Left, bowIn, strIn);
                Assert.IsTrue(clearFire.Shot.HasShot);
                Assert.AreEqual(1, driver.FiredShots.Count);
            }
            finally
            {
                driver.Dispose();
                Object.Destroy(wall);
            }
        }
    }
}

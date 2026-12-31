using BowSimulator.Flight;
using BowSimulator.RangeArt;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Projectiles;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>인수 B4: 표시를 그리면서 쏜 화살이 5~50m 표적 방향에서 같은 곳에 맞습니다.</summary>
    public sealed class LongShotNeutralityTests
    {
        private const float LaunchSpeed = 55f;

        [Test]
        public void DisplaySettingsDoNotMoveTheHitAtAnyRange([Values(0, 1, 2, 3, 4)] int targetIndex)
        {
            Vector3 face = RangeLayout.Targets[targetIndex].FaceCenter;
            Vector3 origin = new Vector3(face.x, 1.5f, 0f);
            float flightTime = (face.z - origin.z) / LaunchSpeed;
            Vector3 aim = face - origin + Vector3.up * (0.5f * 9.81f * flightTime * flightTime);
            Vector3 first = default;
            for (int run = 0; run < 16; run++)
            {
                using var rig = new RangeArrowsTestRig(initialArrowCount: 2);
                int mask = run >> 1;
                rig.Preferences.Set(RangeOption.Reticle, mask & 1);
                rig.Preferences.Set(RangeOption.Trajectory, mask >> 1 & 1);
                rig.Preferences.Set(RangeOption.Impact, mask >> 2 & 1);
                rig.Preferences.SetShortGuide((run & 1) == 0);
                Vector3? hit = null;
                rig.Arrows.OnArrowImpacted += (_, impact) => hit ??= impact.HitPoint;
                var frame = new WeaponFrameOutput { Events = WeaponActionEvent.CreateEmpty() };
                frame.Weapon.HasArrowNocked = true;
                frame.Weapon.BowRotation = Quaternion.identity;
                frame.Weapon.ArrowTipPosition = origin;
                frame.Weapon.ArrowDirection = aim.normalized;
                frame.Weapon.DrawRatio = 1f;
                rig.Arrows.Apply(in frame);
                rig.Arrows.FireArrowForTest(new ArrowLaunchParams(origin, aim.normalized, LaunchSpeed));
                rig.StepArrowsUntilIdle();
                Assert.IsTrue(hit.HasValue);
                if (run == 0) first = hit.Value;
                Assert.LessOrEqual(Vector3.Distance(first, hit.Value), 0.001f, $"보조 {mask}, 초반선 {(run & 1) == 0}");
            }
            TestContext.WriteLine($"표적 {RangeLayout.Targets[targetIndex].DistanceMeters}m, 최초 충돌 {first:F6}");
        }
    }
}

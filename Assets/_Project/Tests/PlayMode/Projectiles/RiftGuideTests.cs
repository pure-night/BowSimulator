using System;
using System.Collections;
using BowSimulator.Flight;
using BowSimulator.RangeArt;
using BowSimulator.Settings;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Projectiles
{
    public sealed class RiftGuideTests
    {
        [Test]
        public void GuideDefaultsOnAndPersistsWithoutChangingScoreFlags()
        {
            string prefix = Guid.NewGuid().ToString("N");
            try
            {
                var preferences = new RangePreferences(prefix);
                Assert.IsTrue(preferences.ShowShortGuide);
                Assert.IsFalse(preferences.HasAssist);
                preferences.SetShortGuide(false);
                preferences.Save();
                Assert.IsFalse(new RangePreferences(prefix).ShowShortGuide);
                preferences.SetShortGuide(true);
                Assert.IsTrue(new RangePreferences(prefix).ShowShortGuide);
            }
            finally
            {
                PlayerPrefs.DeleteKey(prefix + RangePreferences.GuideKey);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void GuideStartsAtFivePercentStopsAtFirstWallAndFadesAtLimit()
        {
            using var rig = new RangeArrowsTestRig(initialArrowCount: 1);
            var line = rig.RootObject.transform.Find("RangeArrowsHost/ArrowAimAssist/ShortGuide")
                .GetComponent<LineRenderer>();
            var frame = new WeaponFrameOutput { Events = WeaponActionEvent.CreateEmpty() };
            frame.Weapon.HasArrowNocked = true;
            frame.Weapon.BowRotation = Quaternion.identity;
            frame.Weapon.ArrowTipPosition = new Vector3(0f, 2.3f, 0f);
            frame.Weapon.ArrowDirection = Vector3.forward;
            frame.Weapon.DrawRatio = 0.049f;
            rig.Arrows.Apply(frame);
            Assert.IsFalse(line.enabled);
            frame.Weapon.DrawRatio = 0.05f;
            rig.Arrows.Apply(frame);
            Assert.IsTrue(line.enabled);
            Assert.IsFalse(rig.Arrows.IsTrajectoryVisible);
            Assert.AreEqual(frame.Weapon.ArrowTipPosition, line.GetPosition(0));
            Assert.That(Vector3.Distance(line.GetPosition(0), line.GetPosition(2)), Is.EqualTo(5.8f).Within(0.001f));
            Assert.IsTrue(line.startColor.a > 0f && line.startColor.a < 1f);
            Assert.AreEqual(0f, line.endColor.a);
            frame.Weapon.ArrowTipPosition = RangeLayout.Targets[0].FaceCenter - Vector3.forward;
            rig.Arrows.Apply(frame);
            Assert.That(Vector3.Distance(line.GetPosition(0), line.GetPosition(2)), Is.EqualTo(1f).Within(0.01f));
            frame.Weapon.IsWallBlocked = true;
            rig.Arrows.Apply(frame);
            Assert.IsFalse(line.enabled);
            frame.Weapon.IsWallBlocked = false;
            frame.Weapon.IsSafetyLocked = true;
            rig.Arrows.Apply(frame);
            Assert.IsFalse(line.enabled);
            frame.Weapon.IsSafetyLocked = false;
            rig.Preferences.SetShortGuide(false);
            rig.Arrows.Apply(frame);
            Assert.IsFalse(line.enabled);
        }

        [UnityTest]
        public IEnumerator TrailFollowsBeyondSixMetresStopsOnImpactAndClearsOnReuse()
        {
            using var rig = new RangeArrowsTestRig(initialArrowCount: 1);
            var arrows = rig.Arrows;
            Vector3 origin = RangeLayout.Targets[1].FaceCenter - Vector3.forward * 9f;
            int id = arrows.FireArrowForTest(new ArrowLaunchParams(origin, Vector3.forward, 55f));
            Assert.IsTrue(arrows.TryGetArrowInstance(id, out _, out var flight, out _));
            var trail = flight.TipPoint.GetComponent<TrailRenderer>();
            Assert.IsTrue(trail.emitting);
            for (int i = 0; i < 12; ++i)
            {
                arrows.StepSimulation(0.01f);
                yield return null;
            }
            Assert.Greater(flight.TipPoint.position.z - origin.z, 6f);
            Assert.IsTrue(trail.emitting);
            arrows.StepSimulation(0.15f);
            Assert.IsFalse(flight.IsFlying);
            Assert.IsFalse(trail.emitting);
            float beforeFade = trail.startColor.a;
            arrows.StepSimulation(trail.time * 0.5f);
            Assert.Less(trail.startColor.a, beforeFade);
            arrows.StepSimulation(trail.time * 0.6f);
            Assert.Zero(trail.positionCount);

            int again = arrows.FireArrowForTest(new ArrowLaunchParams(origin, Vector3.forward, 55f));
            Assert.IsTrue(arrows.TryGetArrowInstance(again, out _, out var active, out _));
            var cached = active.TipPoint.GetComponent<TrailRenderer>();
            cached.AddPosition(Vector3.one * 100f);
            active.CancelFlight();
            Assert.IsFalse(cached.emitting);
            Assert.Zero(cached.positionCount);
            Vector3 next = origin + Vector3.right;
            int last = arrows.FireArrowForTest(new ArrowLaunchParams(next, Vector3.forward, 55f));
            Assert.IsTrue(arrows.TryGetArrowInstance(last, out _, out var reused, out _));
            Assert.AreSame(active, reused);
            Assert.IsTrue(cached.emitting);
            Assert.Less(Vector3.Distance(cached.GetPosition(0), next), 0.001f);
        }
    }
}

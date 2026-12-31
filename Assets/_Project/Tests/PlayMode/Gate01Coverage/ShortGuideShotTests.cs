using System.Collections;
using System.Linq;
using BowSimulator.Settings;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>R0-B4와 인수 B4: 보조 8조합과 초반선 켬·끔이 서로와 실제 발사에 영향을 주지 않습니다.</summary>
    public sealed class ShortGuideShotTests : RangeSceneTest
    {
        private const float MaxDifferenceMeters = 0.001f;

        private LineRenderer Guide => Game.GetComponentsInChildren<LineRenderer>(true).Single(line => line.name == "ShortGuide");

        private void Choose(int assistMask, bool isGuideShown)
        {
            Options.Set(RangeOption.Reticle, assistMask & 1);
            Options.Set(RangeOption.Trajectory, assistMask >> 1 & 1);
            Options.Set(RangeOption.Impact, assistMask >> 2 & 1);
            Options.SetShortGuide(isGuideShown);
        }

        [Test]
        public void GuideAndEachAssistShowOnlyTheirOwnSetting()
        {
            DrawBow(out Vector3 bow, out Vector3 pull);
            for (int mask = 0; mask < 8; mask++)
            {
                foreach (bool isGuideShown in new[] { true, false })
                {
                    Choose(mask, isGuideShown);
                    Step(bow, pull, 1f, 1f);
                    string label = $"보조 {mask}, 초반선 {isGuideShown}";
                    Assert.AreEqual(isGuideShown, Guide.enabled, label);
                    Assert.AreEqual((mask & 1) != 0, Game.Arrows.IsReticleVisible, label);
                    Assert.AreEqual((mask & 2) != 0, Game.Arrows.IsTrajectoryVisible, label);
                    Assert.AreEqual((mask & 4) != 0, Game.Arrows.IsImpactMarkerVisible, label);
                    Assert.AreEqual(mask != 0, Options.HasAssist, label);
                }
            }
        }

        [Test]
        public void GuideFollowsNockDrawAndRelease()
        {
            Vector3 bow = Equip(out Vector3 nock);
            Assert.IsFalse(Guide.enabled, "화살을 손에 들기만 했을 때");
            Assert.IsTrue(Step(bow, nock, 1f, 1f).Events.HasArrowNocked);
            Assert.IsFalse(Guide.enabled, "당기기 전");
            Vector3 pull = nock + new Vector3(0f, -0.008f, -0.55f);
            for (int i = 0; i < 20; i++) Step(bow, pull, 1f, 1f);
            Assert.IsTrue(Guide.enabled);
            Assert.IsTrue(Step(bow, pull, 1f, 0f).Shot.HasShot);
            Assert.IsFalse(Guide.enabled, "발사한 프레임");
        }

        // 위치만 잠깐 잃으면 상세 명세 L865~879대로 마지막 위치로 조준을 잇고, 회전을 잃으면 바로 잠근다.
        [Test]
        public void BrokenBowHandInputNeverReachesTheGuide([Values] bool isPositionBroken)
        {
            DrawBow(out Vector3 bow, out Vector3 pull);
            Assert.IsTrue(Guide.enabled);
            var left = HandPlan.At(isPositionBroken ? new Vector3(float.NaN, bow.y, bow.z) : bow, Vector3.forward, 1f);
            left.HasBrokenRotation = !isPositionBroken;
            var frame = Step(left, HandPlan.At(pull, Vector3.forward, 1f));
            Assert.IsTrue(float.IsFinite(frame.Weapon.ArrowDirection.sqrMagnitude));
            Assert.IsTrue(float.IsFinite(frame.Weapon.ArrowTipPosition.sqrMagnitude));
            Assert.AreEqual(isPositionBroken, Guide.enabled);
            for (int i = 0; i < Guide.positionCount; i++)
                Assert.IsTrue(float.IsFinite(Guide.GetPosition(i).sqrMagnitude));
        }

        [UnityTest]
        public IEnumerator AllSixteenSettingsLandWithinOneMillimetre()
        {
            Vector3 firstTip = default;
            Vector3 firstHit = default;
            float worst = 0f;
            for (int run = 0; run < 16; run++)
            {
                if (run > 0)
                {
                    yield return CloseRange();
                    yield return OpenRange();
                }
                int mask = run >> 1;
                bool isGuideShown = (run & 1) == 0;
                Choose(mask, isGuideShown);
                Vector3? hit = null;
                Game.Arrows.OnArrowImpacted += (_, impact) => hit ??= impact.HitPoint;
                DrawBow(out Vector3 bow, out Vector3 pull);
                Assert.AreEqual(isGuideShown, Guide.enabled);
                var shot = Step(bow, pull, 1f, 0f).Shot;
                Assert.IsTrue(shot.HasShot);
                Game.Arrows.StepSimulation(0.5f);
                Assert.IsTrue(hit.HasValue);
                Assert.AreEqual(1, Game.Score.Entries);
                Assert.AreEqual(mask != 0, Game.Score.Recent(0).HasAssist);
                if (run == 0)
                {
                    firstTip = shot.TipPosition;
                    firstHit = hit.Value;
                }
                float difference = Vector3.Distance(firstHit, hit.Value);
                worst = Mathf.Max(worst, difference);
                TestContext.WriteLine($"보조={mask} 초반선={(isGuideShown ? "켬" : "끔")} 착탄={hit.Value:F6} 차이={difference * 1000f:F4}mm");
                Assert.LessOrEqual(Vector3.Distance(firstTip, shot.TipPosition), MaxDifferenceMeters);
                Assert.LessOrEqual(difference, MaxDifferenceMeters);
            }
            TestContext.WriteLine($"최대 차이={worst * 1000f:F4}mm");
        }
    }
}

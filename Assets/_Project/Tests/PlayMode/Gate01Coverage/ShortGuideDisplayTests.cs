using BowSimulator.RangeArt;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Projectiles;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>R0-B4 초반선의 모양, 숨김 조건, 최초 충돌 제한입니다.</summary>
    public sealed class ShortGuideDisplayTests
    {
        private const float GuideLength = 5.8f;
        private RangeArrowsTestRig _rig;
        private LineRenderer _line;
        private WeaponFrameOutput _frame;

        [SetUp]
        public void SetUp()
        {
            _rig = new RangeArrowsTestRig(initialArrowCount: 1);
            _line = _rig.RootObject.transform.Find("RangeArrowsHost/ArrowAimAssist/ShortGuide").GetComponent<LineRenderer>();
            _frame = new WeaponFrameOutput { Events = WeaponActionEvent.CreateEmpty() };
            _frame.Weapon.HasArrowNocked = true;
            _frame.Weapon.BowRotation = Quaternion.identity;
            _frame.Weapon.ArrowTipPosition = new Vector3(0f, 2.3f, 0f);
            _frame.Weapon.ArrowDirection = Vector3.forward;
            _frame.Weapon.DrawRatio = 1f;
        }

        [TearDown]
        public void TearDown() => _rig.Dispose();

        private bool Apply()
        {
            _rig.Arrows.Apply(in _frame);
            return _line.enabled;
        }

        [TestCase(0f, false)]
        [TestCase(0.04999f, false)]
        [TestCase(0.05f, true)]
        [TestCase(0.05001f, true)]
        [TestCase(1f, true)]
        public void DrawThresholdIsFivePercent(float drawRatio, bool isShown)
        {
            _frame.Weapon.DrawRatio = drawRatio;
            Assert.AreEqual(isShown, Apply());
        }

        [Test]
        public void CrossingTheThresholdBackHidesTheLineAgain()
        {
            Assert.IsTrue(Apply());
            _frame.Weapon.DrawRatio = 0.049f;
            Assert.IsFalse(Apply());
            _frame.Weapon.DrawRatio = 0.05f;
            Assert.IsTrue(Apply());
        }

        [Test]
        public void HiddenWithoutAnArrowAndBackWhenNocked()
        {
            Assert.IsTrue(Apply());
            _frame.Weapon.HasArrowNocked = false;
            Assert.IsFalse(Apply());
            _frame.Weapon.HasArrowNocked = true;
            Assert.IsTrue(Apply());
        }

        [Test]
        public void HiddenWhenBlockedOrLockedAndBackWhenCleared()
        {
            Assert.IsTrue(Apply());
            _frame.Weapon.IsWallBlocked = true;
            Assert.IsFalse(Apply());
            _frame.Weapon.IsWallBlocked = false;
            Assert.IsTrue(Apply());
            _frame.Weapon.IsSafetyLocked = true;
            Assert.IsFalse(Apply());
            _frame.Weapon.IsSafetyLocked = false;
            Assert.IsTrue(Apply());
        }

        [Test]
        public void HiddenForAZeroDirectionAndBackForAValidOne()
        {
            Assert.IsTrue(Apply());
            _frame.Weapon.ArrowDirection = Vector3.zero;
            Assert.IsFalse(Apply());
            _frame.Weapon.ArrowDirection = Vector3.forward * 1e-6f;
            Assert.IsFalse(Apply());
            _frame.Weapon.ArrowDirection = Vector3.forward;
            Assert.IsTrue(Apply());
        }

        [Test]
        public void HiddenForANonFiniteDirection()
        {
            Assert.IsTrue(Apply());
            _frame.Weapon.ArrowDirection = new Vector3(float.NaN, 0f, 1f);
            Assert.IsFalse(Apply(), "NaN 방향은 올바른 화살 방향이 아닙니다.");
        }

        [Test]
        public void HiddenForEachNonFiniteAxisAndBackForAValidOne(
            [Values(float.NaN, float.PositiveInfinity, float.NegativeInfinity)] float broken, [Values(0, 1, 2)] int axis)
        {
            _rig.Preferences.Set(RangeOption.Reticle, 1);
            _rig.Preferences.Set(RangeOption.Trajectory, 1);
            _rig.Preferences.Set(RangeOption.Impact, 1);
            _frame.Weapon.PredictedSpeedMetersPerSecond = 55f;
            _rig.AddExtraRangeSurfaceBox("Wall", _frame.Weapon.ArrowTipPosition + Vector3.forward * 4f,
                new Vector3(2f, 2f, 0.2f), RangeSurfaceKind.ThickWood);
            Vector3 valid = _frame.Weapon.ArrowDirection;
            Assert.IsTrue(Apply());
            Vector3 end = _line.GetPosition(2);
            AssertAssistsShown(true);

            Vector3 direction = valid;
            direction[axis] = broken;
            _frame.Weapon.ArrowDirection = direction;
            Assert.IsFalse(Apply(), $"{axis}축이 {broken}인 방향은 올바른 화살 방향이 아닙니다.");
            AssertAssistsShown(false);

            _frame.Weapon.ArrowDirection = valid;
            Assert.IsTrue(Apply());
            Assert.That(Vector3.Distance(_line.GetPosition(2), end), Is.LessThan(1e-5f));
            AssertAssistsShown(true);
        }

        private void AssertAssistsShown(bool isShown)
        {
            Assert.AreEqual(isShown, _rig.Arrows.IsReticleVisible);
            Assert.AreEqual(isShown, _rig.Arrows.IsTrajectoryVisible);
            Assert.AreEqual(isShown, _rig.Arrows.IsImpactMarkerVisible);
        }

        [Test]
        public void ShapeMatchesTheApprovedWidthAndFade()
        {
            Assert.IsTrue(Apply());
            Assert.AreEqual(3, _line.positionCount);
            Assert.That(_line.startWidth, Is.EqualTo(0.003f).Within(1e-6f));
            Assert.That(_line.endWidth, Is.EqualTo(0.003f).Within(1e-6f));
            var gradient = _line.colorGradient;
            Assert.That(gradient.Evaluate(0f).a, Is.EqualTo(0.60f).Within(0.005f));
            Assert.That(gradient.Evaluate(0.65f).a, Is.EqualTo(0.48f).Within(0.005f));
            Assert.That(gradient.Evaluate(1f).a, Is.EqualTo(0f).Within(0.005f));
            Vector3 start = _line.GetPosition(0);
            Vector3 end = _line.GetPosition(2);
            Assert.That(Vector3.Distance(start, _frame.Weapon.ArrowTipPosition), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(start, end), Is.EqualTo(GuideLength).Within(0.001f));
            Assert.That(Vector3.Distance(_line.GetPosition(1), Vector3.Lerp(start, end, 0.65f)), Is.LessThan(1e-4f));
        }

        [TestCase(3f, 3f)]
        [TestCase(5.7f, 5.7f)]
        [TestCase(5.9f, GuideLength)]
        public void EndsAtTheFirstHitOrTheLimit(float wallDistance, float expectedLength)
        {
            const float thickness = 0.2f;
            Vector3 tip = _frame.Weapon.ArrowTipPosition;
            _rig.AddExtraRangeSurfaceBox("NearWall", tip + Vector3.forward * (wallDistance + thickness * 0.5f),
                new Vector3(1f, 1f, thickness), RangeSurfaceKind.ThickWood);
            // 뒤에 있는 두 번째 벽은 길이에 영향을 주지 않아야 한다.
            _rig.AddExtraRangeSurfaceBox("FarWall", tip + Vector3.forward * (wallDistance + 1f),
                new Vector3(1f, 1f, thickness), RangeSurfaceKind.StoneMetal);
            Assert.IsTrue(Apply());
            Assert.That(Vector3.Distance(_line.GetPosition(0), _line.GetPosition(2)),
                Is.EqualTo(expectedLength).Within(0.001f));
        }
    }
}

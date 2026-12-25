using BowSimulator.Locomotion;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Locomotion
{
    public sealed class RangeTravelTests
    {
        private GameObject _origin;
        private MovementProfile _profile;
        private WeaponProfile _weapon;
        private BowInteractionConfig _config;
        private WeaponExecutionSession _session;
        private RangeTravel _travel;
        private WeaponFrameInput _frame;

        [SetUp]
        public void Create()
        {
            _origin = new GameObject("Floor");
            _profile = ScriptableObject.CreateInstance<MovementProfile>();
            _travel = new RangeTravel(_origin.transform, _profile,
                new Vector3(-17.5f,0,-9.5f), new Vector3(15.5f,0,52f), 0);
            _weapon = WeaponProfile.CreateDefaultLongbow();
            _config = BowInteractionConfig.CreateDefault();
            _session = new WeaponExecutionSession(_weapon, _config) { Motion = _travel };
            var hand = HandFrameInput.CreateConnected(new Vector3(1,1,1), Quaternion.identity);
            _frame = WeaponFrameInput.CreateDefault(0.0125f, 0, hand, hand,
                new Vector3(1,1.6f,-0.08f), Quaternion.identity);
        }

        [TearDown]
        public void Destroy()
        {
            Object.DestroyImmediate(_origin);
            Object.DestroyImmediate(_profile);
            Object.DestroyImmediate(_weapon);
            Object.DestroyImmediate(_config);
        }

        private WeaponFrameOutput Step(Vector2 left, Vector2 right)
        {
            _travel.Sample(left, right, false, 2, false);
            _frame.CurrentTime += _frame.DeltaTime;
            return _session.Step(in _frame);
        }

        [Test]
        public void SnapRotatesHandsAndOriginAboutEyesOnlyOnce()
        {
            var result = Step(Vector2.zero, Vector2.right);
            var pivot = new Vector3(1,0,0);
            var q = Quaternion.AngleAxis(45f, Vector3.up);
            Assert.That(Vector3.Distance(pivot, _origin.transform.TransformPoint(pivot)), Is.LessThan(0.00001f));
            Assert.That(Vector3.Distance(result.LeftHand.ActualPosition,
                pivot + q * (_frame.LeftHand.Position - pivot)), Is.LessThan(0.00001f));
            Step(Vector2.zero, Vector2.right);
            Assert.That(_travel.Turn, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LockWinsAgainstBothSticksAndReleaseNeedsNeutral(bool isMenu)
        {
            _frame.IsSettingsMenuOpen = isMenu;
            _frame.IsHeadsetWorn = isMenu;
            Assert.IsTrue(Step(Vector2.up, Vector2.right).Events.ShouldPauseLocomotion);
            _frame.IsSettingsMenuOpen = false;
            _frame.IsHeadsetWorn = true;
            Step(Vector2.up, Vector2.right);
            Assert.AreEqual(Vector3.zero, _origin.transform.position);
            Assert.AreEqual(Quaternion.identity, _origin.transform.rotation);
            Step(Vector2.zero, Vector2.zero);
            Step(Vector2.up, Vector2.right);
            Assert.AreEqual(45f, _travel.Turn);
            Assert.Greater(_origin.transform.TransformPoint(Vector3.right).z, 0f);
        }

        [Test]
        public void DiagonalDeadBandCannotTurnOrTeleportUntilCenter()
        {
            var tilt = new Vector2(0.6f, 0.8f);
            Step(Vector2.zero, tilt);
            var result = Step(Vector2.zero, Vector2.up);
            _travel.Finish(in result, Pose.identity, true);
            Assert.IsFalse(_travel.HasArc);
            Assert.AreEqual(0f, _travel.Turn);
            Step(Vector2.zero, Vector2.zero);
            result = Step(Vector2.zero, Vector2.up);
            _travel.Finish(in result, Pose.identity, true);
            Assert.IsTrue(_travel.HasArc);
            Assert.IsFalse(_travel.IsValid);
            _frame.IsSettingsMenuOpen = true;
            Step(Vector2.zero, Vector2.up);
            Assert.IsFalse(_travel.HasArc);
        }

        [Test]
        public void WalkStopsAtBoundaryWithoutMovingOutOfBounds()
        {
            _frame.HeadCenterPosition = new Vector3(15.5f,1.6f,51.92f);
            for (int i=0; i<10; i++) Step(Vector2.one.normalized,Vector2.zero);
            Assert.AreEqual(Vector3.zero,_origin.transform.position);
        }
    }
}

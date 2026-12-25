using BowSimulator.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Locomotion
{
    public sealed class StickMotionTests
    {
        private MovementProfile _profile;
        private StickMotion _motion;

        [SetUp]
        public void SetUp()
        {
            _profile = ScriptableObject.CreateInstance<MovementProfile>();
            _motion = new StickMotion(_profile);
        }

        [TearDown]
        public void TearDown() => Object.Destroy(_profile);

        private void Read(Vector2 stick) =>
            _motion.Read(Vector2.up, stick, false, Vector3.forward, true, true, false, 1f / 80);

        [TestCase(30f, true, false)]
        [TestCase(31f, false, false)]
        [TestCase(44f, false, false)]
        [TestCase(45f, false, true)]
        public void S7_FirstDirectionPersistsUntilCenter(float angle, bool aim, bool turn)
        {
            Read(Quaternion.Euler(0, 0, -angle) * Vector3.up);
            Assert.That(_motion.HasRequestedAim, Is.EqualTo(aim));
            Assert.That(_motion.Turn, Is.EqualTo(turn ? 45f : 0f));
            Assert.That(_motion.BeginAim(true), Is.EqualTo(aim));
            Read(Vector2.up);
            Assert.That(_motion.HasRequestedAim || _motion.IsAiming, Is.False);
            Read(Vector2.zero);
            Read(Vector2.up);
            _motion.BeginAim(false);
            Assert.That(_motion.IsAiming, Is.True);
            _motion.Lock();
            Read(Vector2.up);
            Assert.That(_motion.IsAiming || _motion.HasReleasedAim || _motion.HasRequestedAim, Is.False);
            Assert.That(_motion.Translation, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void WalkAtTwoMetersPerSecondAfterAcceleration()
        {
            for (int i = 0; i < 8; i++) Read(Vector2.zero);
            Assert.That(_motion.Translation.z * 80f, Is.EqualTo(2f).Within(0.0001f));
        }
    }
}

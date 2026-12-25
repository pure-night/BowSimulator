using BowSimulator.Equipment;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Equipment
{
    public sealed class BodySlotsTests
    {
        private EquipmentProfile _profile;
        private BodySlots _slots;

        [SetUp]
        public void SetUp()
        {
            _profile = ScriptableObject.CreateInstance<EquipmentProfile>();
            _slots = new BodySlots(_profile);
            _slots.Follow(new Vector3(1f, 1.7f, 2f), 1.7f, Vector3.right, 0.0125f, 0);
        }

        [TearDown]
        public void TearDown() => Object.Destroy(_profile);

        [Test]
        public void S10_OccludedReachResolvesInPriorityOrder()
        {
            var entrance = _slots.World(_profile.Entrance);
            var handle = _slots.World(_profile.Handle);
            var buckle = _slots.World(_profile.Buckle);
            var nearEar = new Vector3(0.22f, 0f, 0.02f);
            var low = new Vector3(0f, -0.47f, -0.2f);
            Assert.That(_slots.Resolve(0, entrance, false, low, true, false), Is.EqualTo(QuiverAction.Arrow));
            Assert.That(_slots.Resolve(0, buckle, false, _profile.Buckle, true, false), Is.EqualTo(QuiverAction.Buckle));
            Assert.That(_slots.Resolve(0, handle, false, _profile.Buckle, true, false), Is.EqualTo(QuiverAction.None));
            Assert.That(_slots.Resolve(0, handle, false, nearEar, true, false), Is.EqualTo(QuiverAction.Arrow));
            Assert.That(_slots.Resolve(0, handle, false, low, true, false), Is.EqualTo(QuiverAction.Handle));
            Assert.That(_slots.Resolve(0, handle, false, Vector3.right, true, false), Is.EqualTo(QuiverAction.None));
            Assert.That(_slots.Resolve(0, handle, false, low, false, false), Is.EqualTo(QuiverAction.None));
            Assert.That(_slots.Resolve(0, buckle, true, null, true, true), Is.EqualTo(QuiverAction.None));
        }

        [Test]
        public void A6_HandZonesSeparateTheThreeSlotsAndTheQuiverHandle()
        {
            for (int i = 0; i < 3; i++)
            {
                Assert.That(_slots.Nearest(_slots.Center(i)), Is.EqualTo(i));
                Assert.That(_slots.CanTakeBow(i, _slots.Center(i)), Is.True);
                var grip = i == 0 ? _slots.World(_profile.Handle) :
                    _slots.Center(i) - Vector3.up * _profile.HipGripDrop;
                Assert.That(_slots.Resolve(i, grip, true, null, true, false), Is.EqualTo(QuiverAction.Handle));
                Assert.That(_slots.Resolve(i, grip, true, null, false, false), Is.EqualTo(QuiverAction.None));
                Assert.That(_slots.Resolve(i, _slots.Center(i), true, null, true, false), Is.EqualTo(QuiverAction.Arrow));
            }
        }
    }
}

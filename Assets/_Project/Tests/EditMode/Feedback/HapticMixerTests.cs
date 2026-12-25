using BowSimulator.Feedback;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Feedback
{
    public sealed class HapticMixerTests
    {
        [Test]
        public void ForceDrivesBothHandsAndLockClearsPendingFeedback()
        {
            var mixer = new HapticMixer();
            Vector2 Read(double now, bool isLocked = false, bool blocked = false) =>
                mixer.Sample(now, 0.0125f, 0.5f, isLocked, blocked, true, 0.9f, 0.3f);
            Assert.AreEqual(0.125f, Read(0).y, 0.0001f);
            Assert.AreEqual(0.025f, Read(0.01).x, 0.0001f);
            Assert.AreEqual(Vector2.zero, Read(0.02, false, true));
            mixer.Nock(1);
            mixer.Maximum(1);
            Assert.AreEqual(0.4f, Read(1).y);
            mixer.Release(false, 1, 2);
            Assert.AreEqual(0.5f, Read(2.03).x, 0.0001f);
            Assert.AreEqual(0.375f, Read(2.03).y, 0.0001f);
            mixer.Reject(2.04);
            Assert.AreEqual(Vector2.zero, Read(2.05, true));
            Assert.AreEqual(Vector2.zero, Read(2.15, false, true));
        }

        [Test]
        public void RejectedTeleportPulsesTwiceOnlyOnRight()
        {
            var mixer = new HapticMixer();
            mixer.Reject(1);
            Vector2 Read(double time) => mixer.Sample(time, 0.01f, 1, false, false, false, 0, 0);
            Assert.AreEqual(new Vector2(0, 0.4f), Read(1.001));
            Assert.AreEqual(Vector2.zero, Read(1.08));
            Assert.AreEqual(new Vector2(0, 0.4f), Read(1.11));
            Assert.AreEqual(Vector2.zero, Read(1.15));
        }
    }
}

using BowSimulator.VR;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Foundation
{
    public sealed class HandSampleTests
    {
        [Test]
        public void DisconnectedOrInvalidSamplesNeverProduceAUsableGripOrZeroQuaternion()
        {
            var absent = HandSample.Disconnected;
            Assert.IsFalse(absent.IsConnected);
            Assert.IsFalse(absent.HasButtons);
            Assert.AreEqual(Quaternion.identity, absent.LocalPose.rotation);
            var invalid = new HandSample(true, true, true, true, true,
                new Pose(Vector3.positiveInfinity, default), float.NaN, Vector2.one, true, true, true);
            Assert.IsFalse(invalid.HasButtons);
            Assert.IsFalse(invalid.HasPosition);
            Assert.IsFalse(invalid.HasRotation);
            Assert.IsFalse(invalid.IsMenuPressed);
            Assert.AreEqual(Quaternion.identity, invalid.LocalPose.rotation);
        }

        [Test]
        public void EstimatedPositionAndTrackedPositionAreDistinct()
        {
            var sample = new HandSample(true, true, true, false, true,
                new Pose(Vector3.up, Quaternion.identity), 1f, Vector2.zero, false, false, false, true, Vector3.left);
            Assert.IsTrue(sample.HasEstimate);
            Assert.IsFalse(sample.HasPosition);
            Assert.IsTrue(sample.HasVelocity);
            Assert.AreEqual(Vector3.left, sample.Velocity);
        }
    }
}

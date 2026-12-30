using BowSimulator.Equipment;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Weapons
{
    public sealed class RiftGripTests
    {
        private const string Folder = "Assets/_Project/ScriptableObjects/";
        private EquipmentProfile _equipment;

        [SetUp]
        public void LoadProfile()
        {
            _equipment = AssetDatabase.LoadAssetAtPath<EquipmentProfile>(Folder + "Equipment.asset");
            Assert.That(_equipment.GripPitchDegrees, Is.GreaterThan(0f));
        }

        [Test]
        public void PositiveLocalPitchTiltsForwardDownAndZeroIsNeutral()
        {
            var corrected = RangeInput.GripRotation(Quaternion.identity, _equipment.GripPitchDegrees);
            Assert.That((corrected * Vector3.forward).y, Is.LessThan(0f));
            Assert.That((corrected * Vector3.forward).z, Is.GreaterThan(0f));
            Assert.That(RangeInput.GripRotation(corrected, 0f), Is.EqualTo(corrected));
        }

        [TestCase(-57f, 41f)]
        [TestCase(64f, -72f)]
        public void LocalPitchPreservesWristRollAndYaw(float yaw, float roll)
        {
            var wrist = Quaternion.Euler(0f, yaw, roll);
            float pitch = _equipment.GripPitchDegrees;
            var device = wrist * Quaternion.Euler(-pitch, 0f, 0f);
            var corrected = RangeInput.GripRotation(device, pitch);
            Assert.That(Vector3.Distance(device * Vector3.right, corrected * Vector3.right), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(wrist * Vector3.forward, corrected * Vector3.forward), Is.LessThan(1e-5f));
        }

        [TestCase(NockSide.Left, 0.25f)]
        [TestCase(NockSide.Right, 0.25f)]
        [TestCase(NockSide.Left, 1f)]
        [TestCase(NockSide.Right, 1f)]
        public void HorizontalDrawDoesNotAddElevation(NockSide side, float fraction)
        {
            var profile = AssetDatabase.LoadAssetAtPath<WeaponProfile>(Folder + "Longbow.asset");
            var config = AssetDatabase.LoadAssetAtPath<BowInteractionConfig>(Folder + "Interaction.asset");
            var solver = new BowAlignmentSolver();
            float max = profile.StandardDrawLengthMeters;
            float pitch = _equipment.GripPitchDegrees;
            var wrist = RangeInput.GripRotation(Quaternion.Euler(-pitch, 0f, 0f), pitch);
            var grip = new Vector3(0.1f, 1.35f, 0.32f);
            var stringHand = grip + profile.GetLocalDrawnNockPosition(max * fraction);
            solver.ComputeAlignedTargetPose(grip, wrist, stringHand, max, profile, config,
                out var aligned, out float draw);
            var state = BowAlignmentSolver.BuildSnapshot(grip, aligned, draw, draw, max, side,
                true, profile, false, false);
            Assert.That(draw, Is.EqualTo(max * fraction).Within(1e-5f));
            Assert.That((aligned * Vector3.forward).y, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(state.ArrowDirection.y, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(state.ArrowDirection.z, Is.GreaterThan(0f));
            Assert.That(Mathf.Sign(state.ArrowDirection.x), Is.EqualTo(side == NockSide.Left ? -1f : 1f));
        }

        [Test]
        public void RealAssetKeepsRemovalZonesDistinct()
        {
            var profile = _equipment;
            var entrance = new Bounds(profile.Entrance, profile.EntranceSize);
            var body = new Bounds(profile.Handle, profile.HandleSize);
            Assert.That(entrance.min.y - body.max.y, Is.GreaterThanOrEqualTo(0.03f));
            Assert.That(entrance.SqrDistance(profile.Buckle), Is.GreaterThan(profile.BuckleRadius * profile.BuckleRadius));
            Assert.That(body.SqrDistance(profile.Buckle), Is.GreaterThan(profile.BuckleRadius * profile.BuckleRadius));
            var slots = new BodySlots(profile);
            slots.Follow(Vector3.up * 1.65f, 1.65f, Vector3.forward, 0f, 0f);
            Assert.That(slots.NearestQuiverMount(slots.World(new Vector3(0.27f, -0.09f, -0.12f)), null),
                Is.EqualTo(BodySlots.Back));
            Assert.That(slots.NearestQuiverMount(slots.Center(BodySlots.Left) + Vector3.up * 0.27f, null),
                Is.EqualTo(BodySlots.Left));
        }
    }
}

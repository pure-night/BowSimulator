using BowSimulator.Equipment;
using BowSimulator.RangeArt;
using BowSimulator.VR;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Weapons
{
    public sealed class RiftFeedbackTests
    {
        private const string Art = "Assets/_Project/Prefabs/RangeArt/";
        private EquipmentProfile _profile;

        [SetUp]
        public void Load()
        {
            _profile = AssetDatabase.LoadAssetAtPath<EquipmentProfile>(
                "Assets/_Project/ScriptableObjects/Equipment.asset");
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        [TestCase(false, true)]
        public void TouchAxesLevelAtHandshakeAndPalmUp(bool left, bool palmUp)
        {
            // Measured sign convention viewed along +Z. In handshake the raw +Y
            // points outwards and raw +Z is elevated 38 degrees.
            float sign = left ? 1f : -1f;
            var yaw = Quaternion.AngleAxis(53f, Vector3.up);
            var wrist = yaw * Quaternion.AngleAxis(palmUp ? sign * 90f : 0f, Vector3.forward);
            var raw = Quaternion.LookRotation(wrist * new Vector3(0f, 0.6156615f, 0.7880108f),
                wrist * Vector3.left * sign);
            var q = RangeInput.GripRotation(raw, _profile.GripPitchDegrees, _profile.GripRollDegrees, left);
            Assert.Less(Vector3.Distance(q * Vector3.forward, yaw * Vector3.forward), 1e-5f);
            Assert.Less(Vector3.Distance(q * Vector3.up, wrist * Vector3.up), 1e-5f);
            var palm = q * Vector3.right * sign;
            Assert.Less(Vector3.Distance(palm, palmUp ? Vector3.up : yaw * Vector3.right * sign), 1e-5f);
        }

        [Test]
        public void EquipmentAndBeltMeshAgreeAtStandingEyeHeight()
        {
            var slots = new BodySlots(_profile);
            slots.Follow(Vector3.up * 1.6f, 1.6f, Vector3.forward, 0f, 0f);
            Assert.AreEqual(0.67f, HologramBodyVisual.BeltHeightRatio);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(
                "Assets/_Project/Art/RangeArt/Meshes/HologramBody_Belt.asset");
            Assert.That(mesh.vertices[0].y + 0.021f, Is.EqualTo(1.072f).Within(0.001f));
            foreach (int side in new[] { BodySlots.Left, BodySlots.Right })
            {
                Assert.That(slots.Center(side).y, Is.EqualTo(1.072f).Within(1e-5f));
                Assert.AreEqual(QuiverAction.Arrow, slots.Resolve(side, slots.Center(side), true, null, true, false));
            }
        }

        [Test]
        public void RackPrefabRetainsSocketOffsetsAndRaisedButtonContacts()
        {
            var range = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Range.prefab").GetComponent<RangeVisual>();
            var rack = range.Rack;
            Assert.AreEqual(new Vector3(-0.30f, 0.95f, -0.075f), rack.BowSocket.localPosition);
            Assert.AreEqual(new Vector3(0.30f, 0.60f, -0.125f), rack.QuiverSocket.localPosition);
            foreach (var button in new[] { RecallButton.Bow, RecallButton.Quiver })
            {
                var press = rack.GetButtonPressPoint(button);
                Assert.That(press.position.y, Is.EqualTo(1.18f).Within(0.0001f));
                Assert.AreEqual(press.position.y, press.parent.Find("Cap").position.y);
            }
        }
    }
}

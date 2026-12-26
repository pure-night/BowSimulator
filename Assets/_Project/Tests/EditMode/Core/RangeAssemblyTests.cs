using System;
using BowSimulator.Core;
using BowSimulator.Flight;
using BowSimulator.RangeArt;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;

namespace BowSimulator.Tests.EditMode.Core
{
    public sealed class RangeAssemblyTests
    {
        private const string Root = "Assets/_Project/";
        private RangePrefabCatalog _catalog;
        private RangeGameConfig _config;

        [SetUp]
        public void SetUp()
        {
            _catalog = AssetDatabase.LoadAssetAtPath<RangePrefabCatalog>(Root + "ScriptableObjects/RangePrefabCatalog.asset");
            _config = AssetDatabase.LoadAssetAtPath<RangeGameConfig>(Root + "ScriptableObjects/RangeGameConfig.asset");
            _catalog.Validate();
            _config.Validate();
        }

        [Test]
        public void DirectAssetsReuseOriginalProfilesAndMaterials()
        {
            var data = Root + "ScriptableObjects/";
            Assert.AreEqual(data + "Movement.asset", AssetDatabase.GetAssetPath(_config.Movement));
            Assert.AreEqual(data + "Equipment.asset", AssetDatabase.GetAssetPath(_config.Equipment));
            Assert.AreEqual(data + "Flight.asset", AssetDatabase.GetAssetPath(_config.Flight));
            Assert.AreEqual(data + "Recovery.asset", AssetDatabase.GetAssetPath(_config.Recovery));
            Assert.AreEqual(data + "Longbow.asset", AssetDatabase.GetAssetPath(_config.Longbow));
            Assert.AreEqual(data + "Interaction.asset", AssetDatabase.GetAssetPath(_config.Interaction));
            Assert.AreEqual(Root + "Art/Interface/Panel.mat", AssetDatabase.GetAssetPath(_config.Panel));
            Assert.AreEqual(Root + "Art/Interface/Guide.mat", AssetDatabase.GetAssetPath(_config.Guide));
        }

        [Test]
        public void MapCloneOwnsAllAnchorsAndRejectsSourceReferences()
        {
            Assert.AreEqual(Root + "Prefabs/RangeArt/Range.prefab", AssetDatabase.GetAssetPath(_catalog.Range));
            var map = UnityEngine.Object.Instantiate(_catalog.Range);
            try
            {
                RangePrefabCatalog.ValidateMap(map);
                Assert.AreEqual(RangeLayout.StartPosition, map.StartPoint.position);
                Assert.AreEqual(RangeLayout.PerformancePosition, map.PerformancePoint.position);
                Assert.AreEqual(RangeLayout.RackPosition, map.Rack.transform.position);
                for (int i = 0; i < map.TargetCount; i++)
                    Assert.Less(Vector3.Distance(RangeLayout.Targets[i].FaceCenter, map.GetTargetFace(i).position), 0.001f);

                var so = new SerializedObject(map);
                so.FindProperty("_startPoint").objectReferenceValue = _catalog.Range.StartPoint;
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.Throws<InvalidOperationException>(() => RangePrefabCatalog.ValidateMap(map));
            }
            finally { UnityEngine.Object.DestroyImmediate(map.gameObject); }
        }

        [Test]
        public void LateMorningMatchesForestRange()
        {
            var sun = _catalog.LateMorning;
            Assert.AreEqual(LightType.Directional, sun.type);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(48, 35, 0), sun.transform.rotation), 0.01f);
            Assert.AreEqual(new Color32(255, 241, 211, 255), (Color32)sun.color);
            Assert.AreEqual(1.35f, sun.intensity);
            Assert.AreEqual(LightShadows.Soft, sun.shadows);
            Assert.AreEqual(0.72f, sun.shadowStrength);
            Assert.AreEqual(-1, sun.cullingMask);
            Assert.AreEqual(0.05f, sun.shadowBias);
            Assert.AreEqual(0.4f, sun.shadowNormalBias);
            var env = _config.Environment;
            Assert.IsTrue(env.Skybox);
            Assert.AreEqual(AmbientMode.Trilight, env.AmbientMode);
            Assert.AreEqual(1f, env.AmbientIntensity);
            Assert.AreEqual(new Color32(182, 207, 230, 255), (Color32)env.AmbientSkyColor);
            Assert.AreEqual(new Color32(147, 159, 144, 255), (Color32)env.AmbientEquatorColor);
            Assert.AreEqual(new Color32(103, 96, 80, 255), (Color32)env.AmbientGroundColor);
            Assert.IsTrue(env.IsFogEnabled);
            Assert.AreEqual(FogMode.Linear, env.FogMode);
            Assert.AreEqual(new Color32(177, 205, 208, 255), (Color32)env.FogColor);
            Assert.AreEqual(42f, env.FogStartDistance);
            Assert.AreEqual(145f, env.FogEndDistance);
        }

        [Test]
        public void RigPreservesHeadTrackingAndSilentCamera()
        {
            var rig = _catalog.Rig;
            Assert.AreEqual(XROrigin.TrackingOriginMode.Floor, rig.Origin.RequestedTrackingOriginMode);
            Assert.AreEqual(1.6f, rig.Origin.CameraYOffset);
            Assert.AreEqual(Vector3.up * 1.6f, rig.Eyes.transform.localPosition);
            Assert.IsTrue(rig.Eyes.CompareTag("MainCamera"));
            Assert.AreEqual(0.035f, rig.Eyes.nearClipPlane);
            Assert.AreEqual(170f, rig.Eyes.farClipPlane);
            Assert.IsNull(rig.GetComponentInChildren<AudioListener>(true));
            Assert.IsNull(rig.GetComponentInChildren<AudioSource>(true));
            Assert.AreEqual(TrackedPoseDriver.UpdateType.UpdateAndBeforeRender, rig.Driver.updateType);
            Assert.AreEqual(TrackedPoseDriver.TrackingType.RotationAndPosition, rig.Driver.trackingType);
            Assert.AreEqual("<XRHMD>/centerEyePosition", rig.Driver.positionInput.action.bindings[0].path);
            Assert.AreEqual("<XRHMD>/centerEyeRotation", rig.Driver.rotationInput.action.bindings[0].path);
            Assert.AreEqual("<XRHMD>/trackingState", rig.Driver.trackingStateInput.action.bindings[0].path);
        }

        [Test]
        public void ArrowVariantPrebindsPhysicsAndOptionalFade()
        {
            var arrow = _catalog.Arrow;
            Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(arrow));
            Assert.AreEqual(Root + "Prefabs/RangeArt/Arrow.prefab",
                AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(arrow.gameObject)));
            Assert.AreEqual(LayerMask.NameToLayer("Ignore Raycast"), arrow.gameObject.layer);
            Assert.IsNull(arrow.FadeTarget);
            Assert.AreEqual(ArrowBallisticsConstants.DefaultArrowMassKg, arrow.DropRigidbody.mass);
            Assert.IsTrue(arrow.DropRigidbody.isKinematic);
            Assert.IsFalse(arrow.DropRigidbody.useGravity);
            Assert.AreEqual(1, arrow.Colliders.Count);
            var capsule = (CapsuleCollider)arrow.Colliders[0];
            Assert.AreEqual(2, capsule.direction);
            Assert.AreEqual(ArrowVisual.ShaftRadiusMeters, capsule.radius);
            Assert.AreEqual(ArrowVisual.LengthMeters, capsule.height);
            Assert.AreEqual(Vector3.forward * (ArrowVisual.LengthMeters * 0.5f), capsule.center);
            var flight = new SerializedObject(arrow.FlightController);
            Assert.AreSame(_config.Flight, flight.FindProperty("_flightConfig").objectReferenceValue);
            Assert.AreSame(arrow.transform, flight.FindProperty("_visualRoot").objectReferenceValue);
            Assert.AreSame(arrow.Tip, flight.FindProperty("_tipPoint").objectReferenceValue);
            Assert.AreSame(arrow.DropRigidbody, flight.FindProperty("_dropRigidbody").objectReferenceValue);
            var ignored = flight.FindProperty("_selfIgnoredColliders");
            Assert.AreEqual(1, ignored.arraySize);
            Assert.AreSame(capsule, ignored.GetArrayElementAtIndex(0).objectReferenceValue);
        }

        [Test]
        public void WrongFadeComponentIsRejected()
        {
            var arrow = UnityEngine.Object.Instantiate(_catalog.Arrow);
            try
            {
                arrow.Validate();
                var so = new SerializedObject(arrow);
                so.FindProperty("_fadeTarget").objectReferenceValue = arrow.Visual;
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.Throws<InvalidOperationException>(() => arrow.Validate());
            }
            finally { UnityEngine.Object.DestroyImmediate(arrow.gameObject); }
        }
    }
}

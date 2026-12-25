using System;
using BowSimulator.Core;
using BowSimulator.Equipment;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.Locomotion;
using BowSimulator.RangeArt;
using BowSimulator.RangeArt.Generation;
using BowSimulator.Weapons;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BowSimulator.Editor
{
    public static class RangeSceneBuilder
    {
        private const string Root = "Assets/_Project";
        private const string Data = Root + "/ScriptableObjects/";
        private const string Surface = Root + "/Art/Interface/";
        public const string ScenePath = Root + "/Scenes/ForestRange.unity";

        private static T DataAsset<T>(string name, Func<T> factory) where T : ScriptableObject
        {
            string path = Data + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = factory();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Material MaterialAsset(string name, bool isOverlay)
        {
            string path = Surface + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Surface + "RangeOverlay.shader");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Range overlay");
            var material = new Material(shader);
            material.SetFloat("_Depth", (float)(isOverlay ? CompareFunction.Always : CompareFunction.LessEqual));
            material.renderQueue = (int)(isOverlay ? RenderQueue.Overlay : RenderQueue.Transparent);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static T Prefab<T>(string name) where T : Component
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(RangeArtPaths.Prefabs + "/" + name + ".prefab");
            if (!source || !source.TryGetComponent<T>(out var component))
                throw new InvalidOperationException("Missing prefab " + name);
            return component;
        }

        private static T Place<T>(string name, string instance = null, bool isEquipment = false) where T : Component
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(Prefab<T>(name).gameObject);
            if (instance != null) root.name = instance;
            if (isEquipment)
                foreach (var node in root.GetComponentsInChildren<Transform>(true))
                {
                    node.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
                    PrefabUtility.RecordPrefabInstancePropertyModifications(node.gameObject);
                }
            PrefabUtility.RecordPrefabInstancePropertyModifications(root);
            return root.GetComponent<T>();
        }

        private static void Set(SerializedObject target, string field, Object value)
        {
            var binding = target.FindProperty("_" + field);
            if (binding == null || !value) throw new InvalidOperationException("Missing binding " + field);
            binding.objectReferenceValue = value;
            if (binding.objectReferenceValue != value) throw new InvalidOperationException("Type mismatch " + field);
        }

        private static InputActionProperty Head(string name, string binding) =>
            new InputActionProperty(new InputAction(name, InputActionType.Value, "<XRHMD>/" + binding));

        private static void Rig(SerializedObject target, Transform start)
        {
            var root = new GameObject("XR Origin");
            root.SetActive(false);
            root.transform.SetPositionAndRotation(start.position, start.rotation);
            var tracking = new GameObject("Tracking space");
            tracking.transform.SetParent(root.transform, false);
            var head = new GameObject("Head") { tag = "MainCamera" };
            head.transform.SetParent(tracking.transform, false);
            head.transform.localPosition = new Vector3(0, 1.6f, 0);
            var camera = head.AddComponent<Camera>();
            camera.nearClipPlane = 0.035f;
            camera.farClipPlane = 170;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color32(177,210,223,255);
            var driver = head.AddComponent<TrackedPoseDriver>();
            driver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            driver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            driver.positionInput = Head("Eyes", "centerEyePosition");
            driver.rotationInput = Head("View", "centerEyeRotation");
            driver.trackingStateInput = Head("Tracking", "trackingState");
            var rig = root.AddComponent<XROrigin>();
            rig.Origin = root;
            rig.CameraFloorOffsetObject = tracking;
            rig.Camera = camera;
            rig.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            rig.CameraYOffset = 1.6f;
            root.SetActive(true);
            Set(target,"origin",root.transform);
            Set(target,"tracking",tracking.transform);
            Set(target,"eyes",head.transform);
        }

        private static void Lighting()
        {
            var sun = new GameObject("Late morning").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(48, 35, 0);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;
            sun.color = new Color32(255,241,211,255);
            sun.intensity = 1.35f;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(182, 207, 230, 255);
            RenderSettings.ambientEquatorColor = new Color32(147, 159, 144, 255);
            RenderSettings.ambientGroundColor = new Color32(103, 96, 80, 255);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color32(177, 205, 208, 255);
            RenderSettings.fogStartDistance = 42;
            RenderSettings.fogEndDistance = 145;
        }

        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                throw new InvalidOperationException("Requires Edit Mode and a new scene path");
            if (!AssetDatabase.IsValidFolder(Root + "/Scenes")) AssetDatabase.CreateFolder(Root, "Scenes");
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var game = new GameObject("Practice range");
                var range = Place<RangeVisual>("Range");
                var weapon = game.AddComponent<WeaponControllerBehaviour>();
                var target = new SerializedObject(game.AddComponent<RangeGame>());
                Rig(target, range.StartPoint);
                Lighting();
                Set(target,"range",range);
                Set(target,"weapon",weapon);
                var bow = Place<LongbowVisual>("Longbow", isEquipment: true);
                var quiver = Place<QuiverVisual>("Quiver", isEquipment: true);
                bow.transform.SetPositionAndRotation(range.Rack.BowSocket.position,range.Rack.BowSocket.rotation);
                quiver.transform.SetPositionAndRotation(range.Rack.QuiverSocket.position,range.Rack.QuiverSocket.rotation);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bow.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(quiver.transform);
                Set(target,"bow",bow);
                Set(target,"quiver",quiver);
                Set(target,"arrow",Prefab<ArrowVisual>("Arrow"));
                Set(target,"impact",Place<ImpactEffectVisual>("ImpactEffect"));
                Set(target,"body",Place<HologramBodyVisual>("HologramBody"));
                Set(target,"leftGlove",Place<GloveVisual>("GloveLeft"));
                Set(target,"rightGlove",Place<GloveVisual>("GloveRight"));
                Set(target,"leftGhost",Place<GhostControllerVisual>("GhostControllerLeft"));
                Set(target,"rightGhost",Place<GhostControllerVisual>("GhostControllerRight"));
                Set(target,"leftRing",Place<MarkerVisual>("Markers/ReturnRing","Return left"));
                Set(target,"rightRing",Place<MarkerVisual>("Markers/ReturnRing","Return right"));
                Set(target,"leftWarning",Place<MarkerVisual>("Markers/DropWarning","Drop left"));
                Set(target,"rightWarning",Place<MarkerVisual>("Markers/DropWarning","Drop right"));
                Set(target,"denied",Place<MarkerVisual>("Markers/TeleportDenied"));
                Set(target,"padlock",Place<MarkerVisual>("Markers/LockMarker"));
                Set(target,"overlay",MaterialAsset("Panel",true));
                Set(target,"line",MaterialAsset("Guide",false));
                Set(target,"movement",DataAsset<MovementProfile>("Movement",ScriptableObject.CreateInstance<MovementProfile>));
                Set(target,"equipment",DataAsset<EquipmentProfile>("Equipment",ScriptableObject.CreateInstance<EquipmentProfile>));
                Set(target,"flight",DataAsset("Flight",ArrowFlightConfig.CreateDefault));
                Set(target,"recovery",DataAsset("Recovery",ArrowRecoveryConfig.CreateDefault));
                var profile = DataAsset("Longbow", WeaponProfile.CreateDefaultLongbow);
                var config = DataAsset("Interaction", BowInteractionConfig.CreateDefault);
                Set(target,"longbow",profile);
                Set(target,"interaction",config);
                var controller = new SerializedObject(weapon);
                Set(controller,"weaponProfile",profile);
                Set(controller,"interactionConfig",config);
                controller.ApplyModifiedPropertiesWithoutUndo();
                target.ApplyModifiedPropertiesWithoutUndo();
                if (!EditorSceneManager.SaveScene(scene,ScenePath)) throw new InvalidOperationException(ScenePath);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath,true) };
                AssetDatabase.SaveAssets();
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene,true);
            }
        }
    }
}

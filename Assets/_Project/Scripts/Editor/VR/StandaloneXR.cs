using System;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace BowSimulator.Editor.VR
{
    public static class StandaloneXR
    {
        private const BuildTargetGroup Target = BuildTargetGroup.Standalone;

        // Explicit editor operation. Import, test and build never mutate the project through this class.
        public static void Configure()
        {
            if (!EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(
                    XRGeneralSettings.k_SettingsKey, out var settings))
            {
                const string folder = "Assets/_Project/ScriptableObjects";
                if (!AssetDatabase.IsValidFolder(folder))
                    AssetDatabase.CreateFolder("Assets/_Project", "ScriptableObjects");
                const string path = folder + "/XRGeneralSettingsPerBuildTarget.asset";
                settings = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(path);
                if (!settings)
                {
                    settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(settings, path);
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
            }
            if (!settings.HasManagerSettingsForBuildTarget(Target))
                settings.CreateDefaultManagerSettingsForBuildTarget(Target);
            var general = settings.SettingsForBuildTarget(Target);
            general.InitManagerOnStart = true;
            var manager = general.Manager;
            if (manager.activeLoaders.Count == 0 &&
                !XRPackageMetadataStore.AssignLoader(manager, typeof(OpenXRLoader).FullName, Target))
                throw new InvalidOperationException("OpenXR loader assignment failed.");
            if (manager.activeLoaders.Count != 1 || !(manager.activeLoaders[0] is OpenXRLoader))
                throw new InvalidOperationException("Review existing Standalone XR loaders.");

            FeatureHelpers.RefreshFeatures(Target);
            var openXR = OpenXRSettings.GetSettingsForBuildTargetGroup(Target);
            var touch = openXR.GetFeature<OculusTouchControllerProfile>();
            if (!touch) throw new InvalidOperationException("Oculus Touch interaction profile missing.");
            touch.enabled = true;
            EditorUtility.SetDirty(touch);
            EditorUtility.SetDirty(openXR);
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }
    }
}

using NUnit.Framework;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace BowSimulator.Tests.EditMode.Foundation
{
    public sealed class StandaloneXRTests
    {
        [Test]
        public void WindowsStartsOpenXROnly()
        {
            var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            Assert.That(settings, Is.Not.Null);
            Assert.That(settings.InitManagerOnStart, Is.True);
            var loaders = settings.Manager.activeLoaders;
            Assert.That(loaders.Count, Is.EqualTo(1));
            Assert.That(loaders[0], Is.TypeOf<OpenXRLoader>());
        }

        [Test]
        public void StandaloneIncludesTouchControllers()
        {
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
            Assert.That(settings, Is.Not.Null);
            var profile = settings.GetFeature<OculusTouchControllerProfile>();
            Assert.That(profile, Is.Not.Null);
            Assert.That(profile.enabled, Is.True);
        }
    }
}

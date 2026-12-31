using UnityEngine;
using UnityEngine.Rendering;

namespace BowSimulator.Core
{
    /// <summary>활성 씬의 RenderSettings 원복용 값 스냅숏.</summary>
    internal readonly struct EnvironmentSnapshot
    {
        public Light Sun { get; }
        public Material Skybox { get; }
        public AmbientMode AmbientMode { get; }
        public float AmbientIntensity { get; }
        public Color AmbientSkyColor { get; }
        public Color AmbientEquatorColor { get; }
        public Color AmbientGroundColor { get; }
        public bool IsFogEnabled { get; }
        public FogMode FogMode { get; }
        public Color FogColor { get; }
        public float FogStartDistance { get; }
        public float FogEndDistance { get; }

        private EnvironmentSnapshot(bool isCaptured)
        {
            Sun = isCaptured ? RenderSettings.sun : null;
            Skybox = isCaptured ? RenderSettings.skybox : null;
            AmbientMode = isCaptured ? RenderSettings.ambientMode : default;
            AmbientIntensity = isCaptured ? RenderSettings.ambientIntensity : 0f;
            AmbientSkyColor = isCaptured ? RenderSettings.ambientSkyColor : default;
            AmbientEquatorColor = isCaptured ? RenderSettings.ambientEquatorColor : default;
            AmbientGroundColor = isCaptured ? RenderSettings.ambientGroundColor : default;
            IsFogEnabled = isCaptured && RenderSettings.fog;
            FogMode = isCaptured ? RenderSettings.fogMode : default;
            FogColor = isCaptured ? RenderSettings.fogColor : default;
            FogStartDistance = isCaptured ? RenderSettings.fogStartDistance : 0f;
            FogEndDistance = isCaptured ? RenderSettings.fogEndDistance : 0f;
        }

        public static EnvironmentSnapshot CaptureCurrent()
        {
            return new EnvironmentSnapshot(isCaptured: true);
        }
    }
}

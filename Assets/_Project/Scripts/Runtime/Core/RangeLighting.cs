using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BowSimulator.Core
{
    // 씬이 활성일 때만 접근한다. 비활성 종료 시 복원 정보만 다음 전환까지 남는다.
    internal sealed class RangeLighting
    {
        private readonly Scene _scene;
        private readonly Light _sun;
        private readonly RangeEnvironmentProfile _profile;
        private bool _hasSnapshot;
        private bool _hasFog;
        private Light _previousSun;
        private Material _skybox;
        private AmbientMode _ambientMode;
        private float _ambientIntensity;
        private Color _ambientSkyColor;
        private Color _ambientEquatorColor;
        private Color _ambientGroundColor;
        private bool _fog;
        private FogMode _fogMode;
        private Color _fogColor;
        private float _fogStartDistance;
        private float _fogEndDistance;

        internal RangeLighting(Scene scene, Light sun, RangeEnvironmentProfile profile)
        {
            _scene = scene;
            _sun = sun;
            _profile = profile;
        }

        internal void ApplyLighting()
        {
            if (_hasSnapshot || !_scene.isLoaded || SceneManager.GetActiveScene() != _scene) return;
            _previousSun = RenderSettings.sun;
            _skybox = RenderSettings.skybox;
            _ambientMode = RenderSettings.ambientMode;
            _ambientIntensity = RenderSettings.ambientIntensity;
            _ambientSkyColor = RenderSettings.ambientSkyColor;
            _ambientEquatorColor = RenderSettings.ambientEquatorColor;
            _ambientGroundColor = RenderSettings.ambientGroundColor;
            _fog = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogColor = RenderSettings.fogColor;
            _fogStartDistance = RenderSettings.fogStartDistance;
            _fogEndDistance = RenderSettings.fogEndDistance;
            _hasSnapshot = true;
            RenderSettings.sun = _sun;
            RenderSettings.skybox = _profile.Skybox;
            RenderSettings.ambientMode = _profile.AmbientMode;
            RenderSettings.ambientIntensity = _profile.AmbientIntensity;
            RenderSettings.ambientSkyColor = _profile.AmbientSkyColor;
            RenderSettings.ambientEquatorColor = _profile.AmbientEquatorColor;
            RenderSettings.ambientGroundColor = _profile.AmbientGroundColor;
        }

        // 바인더와 월드 조립이 성공한 경우에만 첫 출력 직전에 안개까지 적용한다.
        internal void Complete()
        {
            ApplyLighting();
            if (!_hasSnapshot || _hasFog || SceneManager.GetActiveScene() != _scene) return;
            _hasFog = true;
            RenderSettings.fog = _profile.IsFogEnabled;
            RenderSettings.fogMode = _profile.FogMode;
            RenderSettings.fogColor = _profile.FogColor;
            RenderSettings.fogStartDistance = _profile.FogStartDistance;
            RenderSettings.fogEndDistance = _profile.FogEndDistance;
        }

        internal void Restore()
        {
            if (!_hasSnapshot || !_scene.isLoaded) return;
            if (SceneManager.GetActiveScene() != _scene)
            {
                SceneManager.activeSceneChanged += HandleActivation;
                SceneManager.sceneUnloaded += HandleUnload;
                return;
            }

            _hasSnapshot = false;
            if (RenderSettings.sun == _sun || (!_sun && !RenderSettings.sun))
                RenderSettings.sun = _previousSun ? _previousSun : null;
            if (RenderSettings.skybox == _profile.Skybox)
                RenderSettings.skybox = _skybox;
            if (RenderSettings.ambientMode == _profile.AmbientMode)
                RenderSettings.ambientMode = _ambientMode;
            if (RenderSettings.ambientIntensity == _profile.AmbientIntensity)
                RenderSettings.ambientIntensity = _ambientIntensity;
            if (RenderSettings.ambientSkyColor == _profile.AmbientSkyColor)
                RenderSettings.ambientSkyColor = _ambientSkyColor;
            if (RenderSettings.ambientEquatorColor == _profile.AmbientEquatorColor)
                RenderSettings.ambientEquatorColor = _ambientEquatorColor;
            if (RenderSettings.ambientGroundColor == _profile.AmbientGroundColor)
                RenderSettings.ambientGroundColor = _ambientGroundColor;
            if (!_hasFog) return;
            _hasFog = false;
            if (RenderSettings.fog == _profile.IsFogEnabled)
                RenderSettings.fog = _fog;
            if (RenderSettings.fogMode == _profile.FogMode)
                RenderSettings.fogMode = _fogMode;
            if (RenderSettings.fogColor == _profile.FogColor)
                RenderSettings.fogColor = _fogColor;
            if (RenderSettings.fogStartDistance == _profile.FogStartDistance)
                RenderSettings.fogStartDistance = _fogStartDistance;
            if (RenderSettings.fogEndDistance == _profile.FogEndDistance)
                RenderSettings.fogEndDistance = _fogEndDistance;
        }

        private void HandleActivation(Scene previous, Scene next)
        {
            if (next != _scene) return;
            Detach();
            Restore();
        }

        private void HandleUnload(Scene scene)
        {
            if (scene == _scene) Detach();
        }

        private void Detach()
        {
            SceneManager.activeSceneChanged -= HandleActivation;
            SceneManager.sceneUnloaded -= HandleUnload;
        }
    }
}

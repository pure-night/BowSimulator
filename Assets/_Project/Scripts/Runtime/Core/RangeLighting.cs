using UnityEngine;
using UnityEngine.SceneManagement;

namespace BowSimulator.Core
{
    // 씬이 활성일 때만 접근한다. 비활성 종료 시 게임 그래프 밖의 일회성 복원 기록으로 인계한다 (§7.3.5).
    internal sealed class RangeLighting
    {
        private readonly Scene _scene;
        private readonly Light _sun;
        private readonly RangeEnvironmentProfile _profile;
        private EnvironmentSnapshot _snapshot;
        private bool _hasSnapshot;
        private bool _hasFog;
        private bool _hasDeferredRestoreRegistered;

        internal RangeLighting(Scene scene, Light sun, RangeEnvironmentProfile profile)
        {
            _scene = scene;
            _sun = sun;
            _profile = profile;
        }

        internal void ApplyLighting()
        {
            if (_hasSnapshot || !_scene.isLoaded || SceneManager.GetActiveScene() != _scene) return;
            _snapshot = EnvironmentSnapshot.CaptureCurrent();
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

            bool hasFogSnapshot = _hasFog;
            _hasSnapshot = false;
            _hasFog = false;

            if (SceneManager.GetActiveScene() != _scene)
            {
                if (_hasDeferredRestoreRegistered) return;
                _hasDeferredRestoreRegistered = true;
                var record = new DeferredEnvironmentRestoreRecord(_scene, _sun, _profile, _snapshot, hasFogSnapshot);
                record.Arm();
                return;
            }

            DeferredEnvironmentRestoreRecord.ApplyRestore(_sun, _profile, in _snapshot, hasFogSnapshot);
        }
    }
}

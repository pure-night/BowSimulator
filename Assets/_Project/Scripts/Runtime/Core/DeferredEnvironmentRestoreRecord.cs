using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BowSimulator.Core
{
    /// <summary>
    /// 비활성 추가 씬 종료 시 게임 그래프 밖에서 다음 씬 활성화 또는 언로드 때 1회만 복원·제거하는 기록 (§7.3.5).
    /// 게임 구독 잔량과 별개로 PendingCount로 구분해 관찰한다.
    /// </summary>
    public sealed class DeferredEnvironmentRestoreRecord
    {
        private static readonly List<DeferredEnvironmentRestoreRecord> ActiveRecords =
            new List<DeferredEnvironmentRestoreRecord>(4);

        private readonly Scene _scene;
        private readonly Light _spawnedSun;
        private readonly RangeEnvironmentProfile _profile;
        private readonly EnvironmentSnapshot _snapshot;
        private readonly bool _hasFogApplied;
        private bool _isCompleted;

        public static int PendingCount => ActiveRecords.Count;

        internal DeferredEnvironmentRestoreRecord(
            Scene scene,
            Light spawnedSun,
            RangeEnvironmentProfile profile,
            EnvironmentSnapshot snapshot,
            bool hasFogApplied)
        {
            _scene = scene;
            _spawnedSun = spawnedSun;
            _profile = profile;
            _snapshot = snapshot;
            _hasFogApplied = hasFogApplied;
        }

        internal void Arm()
        {
            if (_isCompleted || !_scene.isLoaded) return;
            ActiveRecords.Add(this);
            SceneManager.activeSceneChanged += HandleActivation;
            SceneManager.sceneUnloaded += HandleUnload;
        }

        internal static void ApplyRestore(
            Light spawnedSun,
            RangeEnvironmentProfile profile,
            in EnvironmentSnapshot snapshot,
            bool hasFogApplied)
        {
            if (RenderSettings.sun == spawnedSun || (!spawnedSun && !RenderSettings.sun))
                RenderSettings.sun = snapshot.Sun ? snapshot.Sun : null;
            if (RenderSettings.skybox == profile.Skybox)
                RenderSettings.skybox = snapshot.Skybox;
            if (RenderSettings.ambientMode == profile.AmbientMode)
                RenderSettings.ambientMode = snapshot.AmbientMode;
            if (RenderSettings.ambientIntensity == profile.AmbientIntensity)
                RenderSettings.ambientIntensity = snapshot.AmbientIntensity;
            if (RenderSettings.ambientSkyColor == profile.AmbientSkyColor)
                RenderSettings.ambientSkyColor = snapshot.AmbientSkyColor;
            if (RenderSettings.ambientEquatorColor == profile.AmbientEquatorColor)
                RenderSettings.ambientEquatorColor = snapshot.AmbientEquatorColor;
            if (RenderSettings.ambientGroundColor == profile.AmbientGroundColor)
                RenderSettings.ambientGroundColor = snapshot.AmbientGroundColor;

            if (!hasFogApplied) return;
            if (RenderSettings.fog == profile.IsFogEnabled)
                RenderSettings.fog = snapshot.IsFogEnabled;
            if (RenderSettings.fogMode == profile.FogMode)
                RenderSettings.fogMode = snapshot.FogMode;
            if (RenderSettings.fogColor == profile.FogColor)
                RenderSettings.fogColor = snapshot.FogColor;
            if (RenderSettings.fogStartDistance == profile.FogStartDistance)
                RenderSettings.fogStartDistance = snapshot.FogStartDistance;
            if (RenderSettings.fogEndDistance == profile.FogEndDistance)
                RenderSettings.fogEndDistance = snapshot.FogEndDistance;
        }

        private void HandleActivation(Scene previous, Scene next)
        {
            if (next != _scene) return;
            Detach();
            if (_scene.isLoaded)
            {
                ApplyRestore(_spawnedSun, _profile, in _snapshot, _hasFogApplied);
            }
        }

        private void HandleUnload(Scene scene)
        {
            if (scene == _scene) Detach();
        }

        private void Detach()
        {
            if (_isCompleted) return;
            _isCompleted = true;
            SceneManager.activeSceneChanged -= HandleActivation;
            SceneManager.sceneUnloaded -= HandleUnload;
            ActiveRecords.Remove(this);
        }
    }
}

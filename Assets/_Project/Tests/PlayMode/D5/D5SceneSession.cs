using System;
using System.Collections;
using BowSimulator.Core;
using BowSimulator.Locomotion;
using BowSimulator.RangeArt;
using BowSimulator.Settings;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BowSimulator.Tests.PlayMode.D5
{
    public sealed class D5SceneSession : IDisposable
    {
        private readonly bool _isManual;
        private readonly string _prefsPrefix;
        private readonly RangePreferences _preferences;
        private Scene _scene;
        private bool _isDisposed;
        private RenderTexture _batchRenderTexture;
        private RenderTexture _previousCameraTarget;

        public GameManager Game { get; private set; }
        public RangeVisual Range { get; private set; }
        public LongbowVisual Bow { get; private set; }
        public XROrigin Rig { get; private set; }
        public Transform Tracking { get; private set; }
        public Camera MainCamera { get; private set; }
        public WeaponControllerBehaviour Weapon { get; private set; }
        public RangeTravel Travel { get; private set; }
        public D5LongbowReferenceAdapter LongbowAdapter { get; } = new D5LongbowReferenceAdapter();
        public D5SynchronizedInputAdapter InputAdapter { get; } = new D5SynchronizedInputAdapter();
        public D5TimelineRecorder Recorder { get; } = new D5TimelineRecorder();

        public D5SceneSession(bool isManual)
        {
            _isManual = isManual;
            _prefsPrefix = "D5." + Guid.NewGuid().ToString("N") + ".";
            _preferences = new RangePreferences(_prefsPrefix);
        }

        public IEnumerator Open()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= HandleSceneLoaded;

            int guard = 0;
            while ((Game == null || !Game.IsReady) && guard < 120)
            {
                yield return null;
                guard++;
            }

            Assert.IsNotNull(Game, "ForestRange GameManager 로드 실패");
            Assert.IsTrue(Game.IsReady, "GameManager.IsReady 대기 시간 초과");

            if (_isManual)
            {
                Game.enabled = false;
            }

            Range = FindInScene<RangeVisual>(_scene);
            Bow = FindInScene<LongbowVisual>(_scene);
            Rig = FindInScene<XROrigin>(_scene);
            Weapon = Game.GetComponent<WeaponControllerBehaviour>();
            Tracking = Rig.CameraFloorOffsetObject.transform;
            MainCamera = Rig.Camera;
            Travel = Weapon.Session.Motion as RangeTravel;

            Assert.IsNotNull(Range);
            Assert.IsNotNull(Bow);
            Assert.IsNotNull(Rig);
            Assert.IsNotNull(MainCamera);
            Assert.IsNotNull(Travel);

            LongbowAdapter.Attach(Bow);
            if (!_isManual)
            {
                RangeInput.D5TestInputOverride = InputAdapter;
            }

            if (Application.isBatchMode && MainCamera.targetTexture == null)
            {
                _previousCameraTarget = MainCamera.targetTexture;
                _batchRenderTexture = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32);
                _batchRenderTexture.name = "D5_BatchModeMainCameraRT";
                _batchRenderTexture.Create();
                MainCamera.targetTexture = _batchRenderTexture;
            }

            Recorder.Attach(Game, Bow, MainCamera, Rig.transform, Weapon, Game.Arrows, Travel, LongbowAdapter, _isManual ? null : InputAdapter, _isManual);
            Physics.SyncTransforms();
        }

        public IEnumerator Close()
        {
            Dispose();
            if (_scene.IsValid() && _scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }

            for (int i = 0; i < RangePreferences.Count; i++)
            {
                PlayerPrefs.DeleteKey(_prefsPrefix + RangePreferences.Key((RangeOption)i));
            }
            PlayerPrefs.DeleteKey(_prefsPrefix + "guide.shortLine");
            PlayerPrefs.Save();
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Recorder.Dispose();
            if (!_isManual && ReferenceEquals(RangeInput.D5TestInputOverride, InputAdapter))
            {
                RangeInput.D5TestInputOverride = null;
            }

            if (_batchRenderTexture != null)
            {
                if (MainCamera != null && MainCamera.targetTexture == _batchRenderTexture)
                {
                    MainCamera.targetTexture = _previousCameraTarget;
                }
                _batchRenderTexture.Release();
                UnityEngine.Object.Destroy(_batchRenderTexture);
                _batchRenderTexture = null;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "ForestRange")
            {
                return;
            }

            _scene = scene;
            SceneManager.SetActiveScene(scene);
            Game = FindInScene<GameManager>(scene);
            if (Game != null)
            {
                Game.BindPreferences(_preferences);
                if (_isManual)
                {
                    Game.UseManualSimulation();
                }
            }
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }
    }
}

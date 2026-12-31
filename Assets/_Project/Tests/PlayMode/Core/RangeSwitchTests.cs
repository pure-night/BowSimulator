using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using BowSimulator.Core;
using BowSimulator.Flight;
using BowSimulator.Gear;
using BowSimulator.RangeArt;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Unit1Observation;
using BowSimulator.UI;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Core
{
    public sealed class RangeSwitchTests
    {
        private Scene _host;
        private Scene _range;
        private GameManager _entry;
        private GameObject _source;
        private RangePrefabCatalog _catalog;
        private RangePreferences _preferences;
        private RunObserver _observer;
        private System.Action _configure;
        private double _now;
        private bool _isManual;

        private T One<T>() where T : Component
        {
            var items = _entry.GetComponentsInChildren<T>(true);
            Assert.AreEqual(1, items.Length, typeof(T).Name);
            return items[0];
        }

        private void HandleLoad(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "ForestRange") return;
            _range = scene;
            _entry = scene.GetRootGameObjects()[0].GetComponent<GameManager>();
            _preferences = new RangePreferences(null);
            _entry.BindPreferences(_preferences);
            if (_isManual) _entry.UseManualSimulation();
            _configure?.Invoke();
        }

        private IEnumerator Load(bool isActive = false, bool isManual = true, System.Action configure = null)
        {
            _now = Time.unscaledTimeAsDouble;
            _isManual = isManual;
            _configure = () =>
            {
                if (isActive) SceneManager.SetActiveScene(_range);
                configure?.Invoke();
            };
            _observer?.Dispose();
            _observer = new RunObserver();
            SceneManager.sceneLoaded += HandleLoad;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= HandleLoad;
            yield return null;
        }

        [SetUp]
        public void SetUp()
        {
            _host = SceneManager.GetActiveScene();
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            SceneManager.sceneLoaded -= HandleLoad;
            SceneManager.SetActiveScene(_host);
            if (_range.isLoaded) yield return SceneManager.UnloadSceneAsync(_range);
            _observer?.Dispose();
            _observer = null;
            if (_source) Object.Destroy(_source);
            if (_catalog) Object.Destroy(_catalog);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ActiveRangeHasOneCompleteRigAndWorldAndRestoresNullSun()
        {
            Color initial = default;
            yield return Load(true, false, () =>
            {
                Assert.IsNull(RenderSettings.sun);
                initial = RenderSettings.ambientSkyColor;
            });
            Assert.IsTrue(_entry.IsReady);
            var rig = One<RangeRigTemplate>();
            var map = One<RangeVisual>();
            var sun = One<Light>();
            Assert.AreSame(One<Camera>(), rig.Eyes);
            Assert.IsTrue(rig.Driver.enabled && rig.Eyes.isActiveAndEnabled && sun.isActiveAndEnabled);
            Assert.AreSame(sun, RenderSettings.sun);
            Assert.AreEqual("Late morning", sun.name);
            var environment = _entry.Config.Environment;
            Assert.AreSame(environment.Skybox, RenderSettings.skybox);
            Assert.AreEqual(environment.AmbientMode, RenderSettings.ambientMode);
            Assert.AreEqual(environment.AmbientIntensity, RenderSettings.ambientIntensity);
            Assert.AreEqual(environment.AmbientGroundColor, RenderSettings.ambientGroundColor);
            Assert.AreEqual(environment.AmbientSkyColor, RenderSettings.ambientSkyColor);
            Assert.AreEqual(environment.AmbientEquatorColor, RenderSettings.ambientEquatorColor);
            Assert.IsTrue(RenderSettings.fog);
            Assert.AreEqual(environment.FogMode, RenderSettings.fogMode);
            Assert.AreEqual(environment.FogColor, RenderSettings.fogColor);
            Assert.AreEqual(42, RenderSettings.fogStartDistance);
            Assert.AreEqual(145, RenderSettings.fogEndDistance);
            Assert.AreNotSame(_entry.Catalog.Range, map);
            RangePrefabCatalog.ValidateMap(map);
            Assert.AreEqual(RangeLayout.StartPosition, rig.transform.position);
            Assert.AreEqual(RangeLayout.PerformancePosition, map.PerformancePoint.position);
            Assert.AreEqual(1, _range.rootCount);
            Assert.AreEqual(72, _entry.Arrows.PooledAvailableCount);
            Assert.IsTrue(One<HologramBodyVisual>() && One<ImpactEffectVisual>() && One<WeaponControllerBehaviour>());
            Assert.AreEqual(2, _entry.GetComponentsInChildren<GloveVisual>(true).Length);
            Assert.AreEqual(2, _entry.GetComponentsInChildren<GhostControllerVisual>(true).Length);
            Assert.IsEmpty(_entry.GetComponentsInChildren<AudioSource>(true));
            var world = One<LongbowVisual>().transform.parent;
            int count = 0;
            foreach (var marker in world.GetComponentsInChildren<MarkerVisual>(true))
            {
                if (marker.transform.parent != world) continue;
                Assert.AreSame(rig.Eyes.transform, FlowProbe.Read<Transform>(marker, "_viewer"));
                count++;
            }
            Assert.AreEqual(6, count);
            RenderSettings.fogEndDistance = 211;
            _entry.Dispose();
            _entry.Dispose();
            Assert.IsNull(RenderSettings.sun);
            Assert.AreEqual(initial, RenderSettings.ambientSkyColor);
            Assert.AreEqual(211, RenderSettings.fogEndDistance);
            Assert.IsFalse(sun.enabled || rig.Eyes.enabled);
            yield return null;
            Assert.IsTrue(!sun && !map && !rig && !world);
        }

        [UnityTest]
        public IEnumerator AdditiveOutputFollowsActivationWithoutEditingHost()
        {
            var oldSun = RenderSettings.sun;
            var oldFog = RenderSettings.fogColor;
            var oldSky = RenderSettings.ambientSkyColor;
            var sun = new GameObject("Host").AddComponent<Light>();
            sun.type = LightType.Directional;
            try
            {
                RenderSettings.sun = sun;
                RenderSettings.ambientSkyColor = Color.red;
                RenderSettings.fogColor = Color.green;
                Light initialSun = null;
                bool initialFog = true;
                yield return Load(false, false, () =>
                {
                    SceneManager.SetActiveScene(_range);
                    initialSun = RenderSettings.sun;
                    initialFog = RenderSettings.fog;
                    Debug.Log($"Before Start in additive range: sun={initialSun}, fog={initialFog}");
                    SceneManager.SetActiveScene(_host);
                });
                var rig = One<RangeRigTemplate>();
                var light = One<Light>();
                Assert.AreEqual(_host, SceneManager.GetActiveScene());
                _observer.AssertSingleRun(0);
                Assert.IsFalse(light.enabled || rig.Driver.enabled || rig.Eyes.enabled);
                Assert.AreSame(sun, RenderSettings.sun);
                Assert.AreEqual(Color.green, RenderSettings.fogColor);
                for (int i = 0; i < 2; i++)
                {
                    SceneManager.SetActiveScene(_range);
                    Assert.IsTrue(light.enabled && rig.Eyes.enabled && rig.Driver.enabled);
                    Assert.AreSame(light, RenderSettings.sun);
                    var left = _observer.LeftMap;
                    var right = _observer.RightMap;
                    Assert.IsTrue(left.enabled && right.enabled);
                    SceneManager.SetActiveScene(_host);
                    Assert.IsFalse(light.enabled || rig.Driver.enabled || rig.Eyes.enabled || left.enabled || right.enabled);
                    Assert.AreSame(sun, RenderSettings.sun);
                    Assert.AreEqual(Color.green, RenderSettings.fogColor);
                    Assert.AreEqual(Color.red, RenderSettings.ambientSkyColor);
                }
                _entry.Dispose();
                yield return null;
                Assert.AreSame(sun, RenderSettings.sun);
                SceneManager.SetActiveScene(_range);
                Assert.AreSame(initialSun, RenderSettings.sun);
                Assert.AreEqual(initialFog, RenderSettings.fog);
                Assert.IsFalse(_observer.LeftMap.enabled || _observer.RightMap.enabled);
                _observer.AssertSingleRun(2);
            }
            finally
            {
                SceneManager.SetActiveScene(_host);
                RenderSettings.sun = oldSun;
                RenderSettings.ambientSkyColor = oldSky;
                RenderSettings.fogColor = oldFog;
                Object.Destroy(sun.gameObject);
            }
        }

        private void Tick(Vector3 left, Vector3 right, float grip = 0, int frames = 1)
        {
            var space = One<RangeRigTemplate>().Tracking;
            var a = new Pose(space.InverseTransformPoint(left), Quaternion.Inverse(space.rotation));
            var b = new Pose(space.InverseTransformPoint(right), Quaternion.Inverse(space.rotation));
            var l = new HandSample(true,true,true,true,true,a,grip,default,false,false,false);
            var r = new HandSample(true,true,true,true,true,b,grip,default,false,false,false);
            const float dt = 1f / 80f;
            for (int i = 0; i < frames; i++) _entry.Tick(in l, in r, a, b, true, _now += dt, dt);
        }

        [UnityTest]
        public IEnumerator ExistingSunAndExternallyChangedFogSurviveDisposal()
        {
            Light original = null;
            yield return Load(true, true, () =>
            {
                original = new GameObject("Existing sun").AddComponent<Light>();
                original.type = LightType.Directional;
                RenderSettings.sun = original;
                RenderSettings.fogStartDistance = 11;
            });
            Assert.AreSame(One<Light>(), RenderSettings.sun);
            Assert.AreEqual(42, RenderSettings.fogStartDistance);
            RenderSettings.fogEndDistance = 190;
            _entry.Dispose();
            Assert.AreSame(original, RenderSettings.sun);
            Assert.AreEqual(11, RenderSettings.fogStartDistance);
            Assert.AreEqual(190, RenderSettings.fogEndDistance);
        }

        [UnityTest]
        public IEnumerator ManualInactiveRackButtonsRecallBothDroppedItems()
        {
            yield return Load();
            var rack = One<RangeVisual>().Rack;
            var bow = One<LongbowVisual>().transform;
            var quiver = One<QuiverVisual>().transform;
            foreach (var item in new[] { bow, quiver })
                foreach (var node in item.GetComponentsInChildren<Transform>(true))
                    Assert.AreEqual(LayerMask.NameToLayer("Ignore Raycast"), node.gameObject.layer);
            Assert.AreEqual(rack.BowSocket.position, bow.position);
            Assert.AreEqual(rack.QuiverSocket.position, quiver.position);
            Tick(bow.position, quiver.position, 0, 20);
            Tick(bow.position, quiver.position, 1);
            var left = new Vector3(-4, 1.3f, 0);
            var right = new Vector3(-1, 1.3f, 0);
            Tick(left, right, 1, 15);
            Tick(left, right, 0, 10);
            Assert.AreEqual(GearLocation.Ground, _entry.Gear.BowLocation);
            Assert.AreEqual(GearLocation.Ground, _entry.Gear.QuiverLocation);
            var buttons = new List<RecallButton>();
            _entry.Gear.OnRackRecallTriggered += (button, message) => buttons.Add(button);
            Tick(rack.GetButtonPressPoint(RecallButton.Bow).position,
                rack.GetButtonPressPoint(RecallButton.Quiver).position, 0, 20);
            CollectionAssert.AreEquivalent(new[] { RecallButton.Bow, RecallButton.Quiver }, buttons);
            Tick(left, right, 0, 180);
            Assert.AreEqual(rack.BowSocket.position, bow.position);
            Assert.AreEqual(rack.QuiverSocket.position, quiver.position);
        }

        [UnityTest]
        public IEnumerator AllColliderMaterialsFiveCentersAndScoreboardReset()
        {
            yield return Load();
            var map = One<RangeVisual>();
            var registry = _observer.Registry;
            var counts = new int[5];
            var colliders = map.GetComponentsInChildren<Collider>(true);
            Assert.AreEqual(88, colliders.Length);
            Assert.AreEqual(colliders.Length, _entry.Arrows.BoundSurfaceCount);
            var materials = new[] { ArrowSurfaceKind.StoneMetal, ArrowSurfaceKind.Target,
                ArrowSurfaceKind.ThickWoodBox, ArrowSurfaceKind.ThinWoodBoard, ArrowSurfaceKind.SoilGrass };
            foreach (var collider in colliders)
            {
                Assert.IsTrue(registry.TryGetSurface(collider, out var surface), collider.name);
                var expected = collider.GetComponentInParent<RangeSurface>();
                Assert.AreEqual(materials[(int)expected.Kind], surface.MaterialData.SurfaceKind);
                counts[(int)surface.MaterialData.SurfaceKind]++;
            }
            CollectionAssert.AreEqual(new[] { 5, 74, 1, 7, 1 }, counts);
            for (int i = 0; i < 5; i++)
            {
                var face = map.GetTargetFace(i);
                Assert.Less(Vector3.Distance(RangeLayout.Targets[i].FaceCenter, face.position), 0.001f);
                _entry.Arrows.FireArrowForTest(new ArrowLaunchParams(face.position + 2 * face.forward,
                    -face.forward, 48), false);
                _entry.Arrows.StepSimulation(0.1f);
                Assert.AreEqual(10, _entry.Score.Recent(0).Points);
            }
            Assert.AreEqual(50, _entry.Score.Total);
            var ui = FlowProbe.Read<object>(FlowProbe.Read<object>(_entry, "_game"), "_ui");
            var board = FlowProbe.Read<RangeScoreboard>(ui, "_board");
            Assert.AreEqual(1, map.ScoreboardScreenAnchor.childCount);
            Assert.AreEqual(0.004f, map.ScoreboardScreenAnchor.GetChild(0).localPosition.magnitude, 0.00001f);
            Tick(board.ResetPosition, Vector3.up, 0, 110);
            Assert.AreEqual(0, _entry.Score.Total);
        }

        [UnityTest]
        public IEnumerator ReloadThreeTimesReturnsEachLeaseOnceAfterDestroy()
        {
            for (int i = 0; i < 3; i++)
            {
                var provider = new SwitchProvider();
                yield return Load(true, true, () => _entry.BindProvider(provider));
                provider.Complete(_entry);
                yield return null;
                Assert.IsTrue(_entry.IsReady);
                var map = One<RangeVisual>();
                var sun = One<Light>();
                var rig = One<RangeRigTemplate>();
                Assert.AreSame(sun, RenderSettings.sun);
                Assert.AreEqual(RangeLayout.StartPosition, rig.transform.position);
                var arrows = _entry.Arrows;
                var target = map.GetTargetFace(2);
                arrows.FireArrowForTest(new ArrowLaunchParams(target.position + target.forward * 2,
                    -target.forward, 48), false);
                arrows.StepSimulation(0.1f);
                Assert.AreEqual(10, _entry.Score.Total);
                var registry = _observer.Registry;
                var score = _observer.Score;
                Assert.AreSame(score, _entry.Score);
                Assert.AreEqual(1, _observer.RecordsOf(score));
                var marker = _entry.GetComponentInChildren<MarkerVisual>(true);
                var board = map.ScoreboardScreenAnchor.GetChild(0);
                Assert.IsTrue(marker && board);
                _entry.Dispose();
                _entry.Dispose();
                Assert.AreEqual(0, provider.Releases);
                Assert.AreEqual(0, arrows.PoolCapacity);
                Assert.AreEqual(0, arrows.ActiveArrowCount);
                Assert.AreEqual(0, FlowProbe.Read<IDictionary>(registry, "_surfaceByCollider").Count);
                Assert.IsNull(FlowProbe.Read<object>(_preferences, "OnChanged"));
                Assert.IsNull(FlowProbe.Read<object>(score, "OnChanged"));
                CollectionAssert.AreEqual(new[] { _observer.Session }, _observer.Released);
                yield return null;
                yield return null;
                Assert.IsTrue(!map && !sun && !marker && !board && !rig);
                Assert.AreEqual(1, provider.Releases);
                SceneManager.SetActiveScene(_host);
                yield return SceneManager.UnloadSceneAsync(_range);
                Assert.AreEqual(1, provider.Releases);
            }
        }

        [UnityTest]
        public IEnumerator UnloadWhilePreparingReturnsLateLeaseWithoutSpawning()
        {
            var provider = new SwitchProvider();
            yield return Load(false, false, () => _entry.BindProvider(provider));
            Assert.IsFalse(_entry.IsReady);
            Assert.AreEqual(0, _entry.transform.childCount);
            var lease = provider.MakeLease(_entry);
            var previous = RenderSettings.sun;
            yield return SceneManager.UnloadSceneAsync(_range);
            Assert.IsTrue(provider.Token.IsCancellationRequested);
            provider.Complete(lease);
            yield return null;
            yield return null;
            Assert.AreEqual(1, provider.Releases);
            Assert.AreSame(previous, RenderSettings.sun);
            Assert.IsNull(FlowProbe.Read<object>(_preferences, "OnChanged"));
            Assert.AreEqual(0, _observer.Sessions.Count);
            Assert.AreEqual(0, _observer.MapCount);
            _observer.AssertNoShots();
        }

        private void BreakMap(string fault)
        {
            _catalog = Object.Instantiate(_entry.Catalog);
            RangeVisual map = null;
            if (fault != "Range")
            {
                _source = new GameObject("Broken fixture");
                _source.SetActive(false);
                map = Object.Instantiate(_catalog.Range, _source.transform);
                if (fault == "BowSocket")
                    typeof(RackVisual).GetField("_bowSocket", BindingFlags.NonPublic | BindingFlags.Instance)
                        .SetValue(map.Rack, null);
                else
                    map.gameObject.AddComponent<BoxCollider>();
            }
            typeof(RangePrefabCatalog).GetField("_range", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_catalog, map);
            _entry.BindProvider(new CatalogPrefabProvider(_catalog, _entry.Config));
        }

        // 실패의 "없음"이 관찰 누락이 아님을 같은 관찰자로 먼저 보인다.
        private IEnumerator ObserveNormalRun()
        {
            yield return Load(true, false);
            Assert.IsTrue(_entry.IsReady);
            _observer.AssertSingleRun(2);
            Assert.IsTrue(_observer.LeftMap.enabled && _observer.RightMap.enabled);
            Assert.AreEqual(2, EnabledHandMaps());
            Assert.Greater(FlowProbe.Read<IDictionary>(_observer.Registry, "_surfaceByCollider").Count, 0);
            var score = _entry.Score;
            Assert.AreSame(_observer.Score, score);
            var target = One<RangeVisual>().GetTargetFace(0);
            _entry.Arrows.FireArrowForTest(new ArrowLaunchParams(target.position + target.forward * 2,
                -target.forward, 48), false);
            for (float time = 0; time < 2f && score.Entries == 0; time += Time.deltaTime) yield return null;
            Assert.AreEqual(1, _observer.Flights.Count);
            Assert.AreEqual(1, _observer.LaunchesOf(score));
            Assert.AreEqual(1, _observer.RecordsOf(score));
            Assert.AreEqual(10, score.Total);
            _entry.Dispose();
            CollectionAssert.AreEqual(new[] { _observer.Session }, _observer.Released);
            Assert.AreEqual(0, EnabledHandMaps());
            SceneManager.SetActiveScene(_host);
            yield return SceneManager.UnloadSceneAsync(_range);
        }

        private static int EnabledHandMaps()
        {
            var maps = new HashSet<InputActionMap>();
            foreach (var action in InputSystem.ListEnabledActions())
                if (action.actionMap != null && action.actionMap.name is "LeftHand" or "RightHand") maps.Add(action.actionMap);
            return maps.Count;
        }

        private IEnumerator Failure(string fault)
        {
            yield return ObserveNormalRun();
            string message = null;
            void HandleLog(string text, string trace, LogType type)
            {
                if (type == LogType.Error) message = text;
            }
            LogAssert.Expect(LogType.Error, new Regex("ForestRange initialization: .*" + fault));
            Color sky = default;
            Material skybox = null;
            Application.logMessageReceived += HandleLog;
            try
            {
                yield return Load(true, false, () =>
                {
                    sky = RenderSettings.ambientSkyColor;
                    skybox = RenderSettings.skybox;
                    BreakMap(fault);
                });
            }
            finally { Application.logMessageReceived -= HandleLog; }
            // "Range"는 다른 두 원인의 글에도 들어 있어 첫 줄 전체로 원인을 가른다.
            Assert.AreEqual("ForestRange initialization: System.InvalidOperationException: " + fault,
                message.Split('\n')[0].TrimEnd('\r'));
            _entry.Dispose();
            _entry.Dispose();
            Assert.IsFalse(_entry.IsReady);
            Assert.AreEqual(sky, RenderSettings.ambientSkyColor);
            Assert.AreSame(skybox, RenderSettings.skybox);
            Assert.IsNull(RenderSettings.sun);
            Assert.IsFalse(RenderSettings.fog);
            Assert.AreEqual(0, _observer.MapCount);
            Assert.AreEqual(0, EnabledHandMaps());
            foreach (var registry in _observer.Registries)
            {
                Assert.AreEqual(0, FlowProbe.Read<IDictionary>(registry, "_surfaceByCollider").Count);
                Assert.AreEqual(0, FlowProbe.Read<HashSet<Collider>>(registry, "_ignoredColliders").Count);
            }
            _observer.AssertNoShots();
            foreach (var score in _observer.Scores) Assert.IsNull(FlowProbe.Read<object>(score, "OnChanged"));
            CollectionAssert.AreEqual(_observer.Sessions, _observer.Released);
            Assert.IsNull(FlowProbe.Read<object>(_preferences, "OnChanged"));
            Assert.IsNull(_entry.Score);
            Assert.IsNull(_entry.Arrows);
            Assert.IsNull(_entry.Gear);
            Assert.IsNull(_entry.MenuAnchor);
            Assert.AreEqual(0, _entry.transform.childCount);
            Assert.IsNull(_entry.GetComponent<WeaponControllerBehaviour>());
            SceneManager.SetActiveScene(_host);
            SceneManager.SetActiveScene(_range);
            yield return null;
            Assert.AreEqual(0, _observer.MapCount);
            Assert.AreEqual(sky, RenderSettings.ambientSkyColor);
            Assert.IsNull(RenderSettings.sun);
            _observer.AssertNoShots();
        }

        [UnityTest]
        public IEnumerator MissingMapStopsBeforeInput() => Failure("Range");

        [UnityTest]
        public IEnumerator BrokenSocketStopsBeforeInput() => Failure("BowSocket");

        [UnityTest]
        public IEnumerator InterruptedBindingRestoresEnvironmentAndUnregisters() => Failure("Range.SurfaceCount");
    }
}

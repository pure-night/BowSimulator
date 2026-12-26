using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using BowSimulator.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BowSimulator.Editor
{
    public static class RangeSceneBuilder
    {
        private const string Data = "Assets/_Project/ScriptableObjects/";
        public const string ScenePath = "Assets/_Project/Scenes/ForestRange.unity";

        // 3089103의 검토된 18개 루트와 프리팹 덮어쓰기 전체. 개행 형식만 정규화한다.
        private const string LegacyDigest = "45657d97cb5bbdf741346cc009c706d8cc754e17f499ffff8c1151216c2e53df";

        [MenuItem("BowSimulator/Forest Range/Create New")]
        public static void Build()
        {
            RequireEditMode();
            if (File.Exists(ScenePath) || AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                throw new InvalidOperationException("Scene already exists");
            WriteNew();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Inspect();
        }

        [MenuItem("BowSimulator/Forest Range/Migrate Legacy")]
        public static void Migrate()
        {
            RequireEditMode();
            CheckBuildIndex();
            var text = File.ReadAllText(ScenePath).Replace("\r\n", "\n");
            string digest;
            using (var hash = SHA256.Create())
                digest = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text)))
                    .Replace("-", "").ToLowerInvariant();

            if (digest != LegacyDigest)
            {
                // 알 수 없는 구성은 Inspect에서 거부한다. 이미 전환된 씬은 다시 저장하지 않는다.
                Inspect();
                Debug.Log("SWITCH: unchanged");
                return;
            }

            if (SceneManager.GetSceneByPath(ScenePath).IsValid())
                throw new InvalidOperationException("Close the legacy scene before migration");
            var guid = AssetDatabase.AssetPathToGUID(ScenePath);
            var catalog = DataAsset<RangePrefabCatalog>();
            var config = DataAsset<RangeGameConfig>();
            ValidateAssets(catalog, config);
            var legacy = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var previous = SceneManager.GetActiveScene();
            try
            {
                if (legacy.rootCount != 18 || !SceneManager.SetActiveScene(legacy))
                    throw new InvalidOperationException("Unexpected legacy hierarchy");
                var sun = RenderSettings.sun;
                var light = catalog.LateMorning;
                var profile = config.Environment;
                if (!sun || sun.name != "Late morning" || sun.type != light.type ||
                    sun.transform.rotation != light.transform.rotation || sun.color != light.color ||
                    sun.intensity != light.intensity || sun.shadows != light.shadows ||
                    sun.shadowStrength != light.shadowStrength || sun.cullingMask != light.cullingMask ||
                    sun.shadowBias != light.shadowBias || sun.shadowNormalBias != light.shadowNormalBias ||
                    RenderSettings.skybox != profile.Skybox || RenderSettings.ambientMode != profile.AmbientMode ||
                    RenderSettings.ambientIntensity != profile.AmbientIntensity ||
                    RenderSettings.ambientSkyColor != profile.AmbientSkyColor ||
                    RenderSettings.ambientEquatorColor != profile.AmbientEquatorColor ||
                    RenderSettings.ambientGroundColor != profile.AmbientGroundColor ||
                    RenderSettings.fog != profile.IsFogEnabled || RenderSettings.fogMode != profile.FogMode ||
                    RenderSettings.fogColor != profile.FogColor ||
                    RenderSettings.fogStartDistance != profile.FogStartDistance ||
                    RenderSettings.fogEndDistance != profile.FogEndDistance)
                    throw new InvalidOperationException("Legacy lighting mismatch");

                bool hasRange = false;
                foreach (var root in legacy.GetRootGameObjects())
                    if (PrefabUtility.GetCorrespondingObjectFromSource(root) == catalog.Range.gameObject)
                        hasRange = root.transform.position == Vector3.zero &&
                            root.transform.rotation == Quaternion.identity && root.transform.localScale == Vector3.one;
                if (!hasRange) throw new InvalidOperationException("Legacy Range");
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(legacy, true);
            }

            WriteNew();
            if (guid != AssetDatabase.AssetPathToGUID(ScenePath)) throw new InvalidOperationException("Scene GUID");
            Inspect();
            Debug.Log("SWITCH: migrated " + guid);
        }

        [MenuItem("BowSimulator/Forest Range/Inspect")]
        public static void Inspect()
        {
            RequireEditMode();
            CheckBuildIndex();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool isOpen = scene.isLoaded;
            var previous = SceneManager.GetActiveScene();
            if (!isOpen) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                ValidateScene(scene);
                // Unity는 태양을 지정하지 않아도 다른 씬의 방향광을 반환할 수 있다.
                // 저장된 참조 자체를 검사해야 대체 광원과 구분할 수 있다.
                if (!File.ReadAllText(ScenePath).Replace("\r", "").Contains("\n  m_Sun: {fileID: 0}\n"))
                    throw new InvalidOperationException("Serialized sun reference");
                Debug.Log("SWITCH: GameManager only, 2 assets, no children, sun null, index 0");
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                if (!isOpen) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Requires Edit Mode");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Unsaved scene");
        }

        private static void CheckBuildIndex()
        {
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length != 1 || !scenes[0].enabled || scenes[0].path != ScenePath ||
                !AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                throw new InvalidOperationException("ForestRange must be the only build scene");
        }

        private static T DataAsset<T>() where T : ScriptableObject =>
            AssetDatabase.LoadAssetAtPath<T>(Data + typeof(T).Name + ".asset");

        private static void ValidateAssets(RangePrefabCatalog catalog, RangeGameConfig config)
        {
            if (!catalog || !config || catalog != DataAsset<RangePrefabCatalog>() || config != DataAsset<RangeGameConfig>())
                throw new InvalidOperationException("Invalid composition assets");
            catalog.Validate();
            config.Validate();
            if (LayerMask.NameToLayer("Ignore Raycast") < 0 ||
                catalog.Arrow.gameObject.layer != LayerMask.NameToLayer("Ignore Raycast"))
                throw new InvalidOperationException("Ignore Raycast");
        }

        private static void ValidateScene(Scene scene)
        {
            if (scene.rootCount != 1)
                throw new InvalidOperationException("Unexpected scene root count " + scene.rootCount);
            var root = scene.GetRootGameObjects()[0];
            if (root.name != nameof(GameManager) || !root.activeSelf || root.transform.childCount != 0 ||
                root.transform.position != Vector3.zero || root.transform.rotation != Quaternion.identity ||
                root.transform.localScale != Vector3.one || root.GetComponents<Component>().Length != 2 ||
                !root.TryGetComponent<GameManager>(out var game) || !game.enabled)
                throw new InvalidOperationException("Invalid GameManager root");
            ValidateAssets(game.Catalog, game.Config);
        }

        private static void WriteNew()
        {
            var previous = SceneManager.GetActiveScene();
            // 배치 시작 시 Unity가 제공하는 빈 미저장 씬에는 Additive 생성이 불가능하다.
            bool isEmptyBatch = Application.isBatchMode && SceneManager.sceneCount == 1 &&
                string.IsNullOrEmpty(previous.path) && !previous.isDirty && previous.rootCount == 0;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                isEmptyBatch ? NewSceneMode.Single : NewSceneMode.Additive);
            try
            {
                if (scene != SceneManager.GetActiveScene() && !SceneManager.SetActiveScene(scene)) throw new InvalidOperationException("New scene");
                RenderSettings.sun = null;
                var root = new GameObject(nameof(GameManager));
                var entry = new SerializedObject(root.AddComponent<GameManager>());
                entry.FindProperty("_catalog").objectReferenceValue = DataAsset<RangePrefabCatalog>();
                entry.FindProperty("_config").objectReferenceValue = DataAsset<RangeGameConfig>();
                entry.ApplyModifiedPropertiesWithoutUndo();
                ValidateScene(scene);
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new InvalidOperationException(ScenePath);
            }
            finally
            {
                if (isEmptyBatch)
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                else
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}

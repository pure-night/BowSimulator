using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>
    /// 미리보기 장면에서 프리팹 하나를 조립해 저장합니다. 열려 있는 장면은 건드리지 않습니다.
    /// 메시 이름은 프리팹 이름 뒤에 칸 이름을 이어 만듭니다.
    /// </summary>
    public sealed class ArtPrefabBuilder : IDisposable
    {
        private const StaticEditorFlags StaticFlags =
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;

        private readonly Dictionary<ArtNode, GameObject> _placed = new Dictionary<ArtNode, GameObject>();
        private readonly Scene _scene;
        private readonly string _name;

        public ArtPrefabBuilder(string name)
        {
            _name = name;
            _scene = EditorSceneManager.NewPreviewScene();
            Root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(Root, _scene);
        }

        public GameObject Root { get; }

        public void Save(string folder = RangeArtPaths.Prefabs)
        {
            string path = folder + "/" + _name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(Root, path, out bool isSaved);
            if (!isSaved)
            {
                throw new InvalidOperationException("프리팹을 저장하지 못했습니다: " + path);
            }
        }

        public void Dispose()
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        public Transform AddPoint(string name, Vector3 position, Quaternion? rotation = null, Transform parent = null)
        {
            Transform point = new GameObject(name).transform;
            point.SetParent(parent == null ? Root.transform : parent, false);
            point.localPosition = position;
            point.localRotation = rotation ?? Quaternion.identity;
            return point;
        }

        public Renderer AddMesh(
            string name, ArtMesh source, ArtMaterialKind material, Transform parent = null, bool castsShadows = false,
            bool isVisible = true)
        {
            Transform target = AddPoint(name, Vector3.zero, null, parent);
            Mesh mesh = ArtMeshWriter.Write(_name + "_" + name, source, HasNormalMap(material), IsMarker(material));
            return AddRenderer(target.gameObject, mesh, material, castsShadows, isVisible);
        }

        public SkinnedMeshRenderer AddSkinnedMesh(string name, Mesh mesh, Bounds bounds, Transform rootBone, Transform[] bones)
        {
            SkinnedMeshRenderer renderer = AddPoint(name, Vector3.zero).gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.sharedMaterial = ArtMaterialWriter.Load(ArtMaterialKind.Shared);
            renderer.bones = bones;
            renderer.rootBone = rootBone;
            renderer.localBounds = bounds;
            renderer.quality = SkinQuality.Bone2;
            renderer.updateWhenOffscreen = false;
            return renderer;
        }

        public FlashVisual AddFlash(string name, float radius, Color color, Vector3 position, Transform parent = null)
        {
            Renderer renderer = AddMesh(name, MarkerModel.BuildFlash(radius), ArtMaterialKind.MarkerWorld, parent, false, false);
            renderer.transform.localPosition = position;
            FlashVisual flash = renderer.gameObject.AddComponent<FlashVisual>();
            flash.Configure(renderer, color, 0.15f);
            return flash;
        }

        /// <summary>안내 표시 하나를 답니다. fill과 cross는 없어도 됩니다.</summary>
        public MarkerVisual AddMarker(
            GameObject target, ArtMaterialKind material, ArtMesh shape, ArtMesh fill, ArtMesh cross,
            Color color, Color crossColor, bool facesViewer)
        {
            string prefix = target == Root ? string.Empty : target.name;
            Renderer shapeRenderer = AddMesh(prefix + "Shape", shape, material, target.transform, false, false);
            Renderer fillRenderer = fill == null
                ? null : AddMesh(prefix + "Fill", fill, material, target.transform, false, false);
            Renderer crossRenderer = cross == null
                ? null : AddMesh(prefix + "Cross", cross, material, target.transform, false, false);
            MarkerVisual marker = target.AddComponent<MarkerVisual>();
            marker.Configure(shapeRenderer, fillRenderer, crossRenderer, color, crossColor, facesViewer);
            return marker;
        }

        /// <summary>설계의 뿌리는 프리팹의 뿌리가 되고, 자식은 그대로 이어집니다.</summary>
        public void AddNodes(ArtNode root)
        {
            _placed[root] = Root;
            Apply(root, Root, _name);
            AddChildren(root, Root.transform, _name);
        }

        public Transform Get(ArtNode root, string name)
        {
            ArtNode node = root.Find(name);
            if (node == null || !_placed.TryGetValue(node, out GameObject target))
            {
                throw new InvalidOperationException("설계에 없는 칸입니다: " + name);
            }

            return target.transform;
        }

        private void AddChildren(ArtNode node, Transform parent, string path)
        {
            for (int i = 0; i < node.Children.Count; i++)
            {
                ArtNode child = node.Children[i];
                string childPath = path + "_" + child.Name;
                GameObject target = AddPoint(child.Name, child.Position, child.Rotation, parent).gameObject;
                _placed[child] = target;
                Apply(child, target, childPath);
                AddChildren(child, target.transform, childPath);
            }
        }

        private static void Apply(ArtNode node, GameObject target, string path)
        {
            if (node.Mesh != null)
            {
                Mesh mesh = ArtMeshWriter.Write(path, node.Mesh, HasNormalMap(node.Material), IsMarker(node.Material));
                AddRenderer(target, mesh, node.Material, node.CastsShadows, true);
            }

            for (int i = 0; i < node.Colliders.Count; i++)
            {
                AddCollider(node, node.Colliders[i], target, path + "_Collider" + i);
            }

            if (node.Colliders.Count > 0)
            {
                target.AddComponent<RangeSurface>().Configure(node.Surface, node.TargetIndex, node.ThicknessMeters);
            }

            if (node.IsStatic)
            {
                GameObjectUtility.SetStaticEditorFlags(target, StaticFlags);
            }
        }

        private static void AddCollider(ArtNode node, ArtCollider source, GameObject target, string meshName)
        {
            if (source.Mesh == null)
            {
                BoxCollider box = target.AddComponent<BoxCollider>();
                box.center = source.Center;
                box.size = source.Size;
                return;
            }

            MeshCollider hull = target.AddComponent<MeshCollider>();
            hull.convex = true;
            hull.sharedMesh = source.Mesh == node.Mesh
                ? target.GetComponent<MeshFilter>().sharedMesh
                : ArtMeshWriter.Write(meshName, source.Mesh);
        }

        private static Renderer AddRenderer(
            GameObject target, Mesh mesh, ArtMaterialKind material, bool castsShadows, bool isVisible)
        {
            target.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = target.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ArtMaterialWriter.Load(material);
            renderer.shadowCastingMode = castsShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.enabled = isVisible;
            return renderer;
        }

        private static bool HasNormalMap(ArtMaterialKind material)
        {
            return material == ArtMaterialKind.Shared || material == ArtMaterialKind.SharedFade
                || material == ArtMaterialKind.Grass || material == ArtMaterialKind.Soil;
        }

        private static bool IsMarker(ArtMaterialKind material)
        {
            return material == ArtMaterialKind.MarkerWorld || material == ArtMaterialKind.MarkerOverlay;
        }
    }
}

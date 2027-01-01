using System;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.VR;
using BowSimulator.Weapons;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BowSimulator.Core
{
    internal sealed class SpawnManager : ISpawnManager
    {
        private readonly GameObject _owner;
        private readonly RangePrefabCatalog _catalog;
        private readonly Action<Component> _onOwnedComponentSpawned;
        private readonly Action<Object> _onDestroyRequested;
        private RangeRigTemplate _rig;
        private Transform _world;
        private Light _sun;
        private RangeLighting _lighting;
        private bool _isDisposed;

        internal RangeGameConfig Config { get; }
        internal Transform Root { get; }
        internal Transform Projectiles { get; private set; }
        internal Transform Origin => _rig.transform;
        internal Transform Tracking => _rig.Tracking;
        internal Transform Eyes => _rig.Eyes.transform;
        internal RangeVisual Range { get; private set; }
        internal WeaponControllerBehaviour Weapon { get; private set; }
        internal LongbowVisual Bow { get; private set; }
        internal QuiverVisual Quiver { get; private set; }
        internal RangeArrowTemplate Arrow => _catalog.Arrow;
        internal ImpactEffectVisual Impact { get; private set; }
        internal HologramBodyVisual Body { get; private set; }
        internal GloveVisual LeftGlove { get; private set; }
        internal GloveVisual RightGlove { get; private set; }
        internal GhostControllerVisual LeftGhost { get; private set; }
        internal GhostControllerVisual RightGhost { get; private set; }
        internal MarkerVisual LeftRing { get; private set; }
        internal MarkerVisual RightRing { get; private set; }
        internal MarkerVisual LeftWarning { get; private set; }
        internal MarkerVisual RightWarning { get; private set; }
        internal MarkerVisual Denied { get; private set; }
        internal MarkerVisual Padlock { get; private set; }

        internal SpawnManager(
            GameObject owner,
            PrefabLease lease,
            Action<Component> onOwnedComponentSpawned = null,
            Action<Object> onDestroyRequested = null)
        {
            _owner = owner;
            _catalog = lease.Catalog;
            _onOwnedComponentSpawned = onOwnedComponentSpawned;
            _onDestroyRequested = onDestroyRequested;
            Config = lease.Config;
            Root = Group("RuntimeRoot", owner.transform);
        }

        private static Transform Group(string name, Transform parent)
        {
            var node = new GameObject(name);
            node.SetActive(false);
            node.transform.SetParent(parent, false);
            return node.transform;
        }

        public T Spawn<T>(T prefab, Transform parent) where T : Component
        {
            var instance = Object.Instantiate(prefab, parent, false);
            instance.name = prefab.name;
            return instance;
        }

        public RangeVisual SpawnEnvironment(RangeEnvironmentProfile environment)
        {
            var group = Group("Environment", Root);
            Range = Spawn(_catalog.Range, group);
            Range.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            RangePrefabCatalog.ValidateMap(Range);
            _sun = Spawn(_catalog.LateMorning, group);
            _sun.name = "Late morning";
            _sun.enabled = false;
            _lighting = new RangeLighting(_owner.scene, _sun, environment);
            _lighting.ApplyLighting();
            group.gameObject.SetActive(true);
            Root.gameObject.SetActive(true);
            Physics.SyncTransforms();
            return Range;
        }

        public RangeRigTemplate SpawnRig(Transform startPoint)
        {
            var rig = Spawn(_catalog.Rig, _world);
            rig.Validate();
            rig.name = "XR Origin";
            rig.transform.SetPositionAndRotation(startPoint.position, startPoint.rotation);
            rig.Driver.enabled = false;
            rig.Eyes.enabled = false;
            rig.Origin.enabled = false;
            rig.transform.SetParent(Root, true);
            return rig;
        }

        internal void SpawnWorld()
        {
            var world = _world = Group("World", Root);
            _rig = SpawnRig(Range.StartPoint);
            Projectiles = Group("Projectiles", Root);
            Body = Spawn(_catalog.Body, world);
            LeftGlove = Spawn(_catalog.LeftGlove, world);
            RightGlove = Spawn(_catalog.RightGlove, world);
            LeftGhost = Spawn(_catalog.LeftGhost, world);
            RightGhost = Spawn(_catalog.RightGhost, world);
            Bow = Spawn(_catalog.Bow, world);
            Quiver = Spawn(_catalog.Quiver, world);
            Mount(Bow.transform, Range.Rack.BowSocket);
            Mount(Quiver.transform, Range.Rack.QuiverSocket);
            Impact = Spawn(_catalog.Impact, Projectiles);
            LeftRing = Marker(_catalog.ReturnRing, world, "Return left");
            RightRing = Marker(_catalog.ReturnRing, world, "Return right");
            LeftWarning = Marker(_catalog.DropWarning, world, "Drop left");
            RightWarning = Marker(_catalog.DropWarning, world, "Drop right");
            Denied = Marker(_catalog.TeleportDenied, world, "TeleportDenied");
            Padlock = Marker(_catalog.LockMarker, world, "LockMarker");
            Weapon = _owner.AddComponent<WeaponControllerBehaviour>();
            _onOwnedComponentSpawned?.Invoke(Weapon);
            world.gameObject.SetActive(true);
            Projectiles.gameObject.SetActive(true);
        }

        private MarkerVisual Marker(MarkerVisual source, Transform parent, string name)
        {
            var marker = Spawn(source, parent);
            marker.name = name;
            marker.SetViewer(Eyes);
            return marker;
        }

        private static void Mount(Transform item, Transform socket)
        {
            item.SetPositionAndRotation(socket.position, socket.rotation);
            int layer = LayerMask.NameToLayer("Ignore Raycast");
            foreach (var child in item.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = layer;
        }

        internal void SetOutput(bool isActive, bool isManual)
        {
            if (isActive) _lighting.Complete();
            if (_sun) _sun.enabled = isActive;
            if (!_rig) return;
            if (_rig.Driver) _rig.Driver.enabled = isActive && !isManual;
            if (_rig.Origin) _rig.Origin.enabled = isActive && !isManual;
            if (_rig.Eyes) _rig.Eyes.enabled = isActive;
        }

        public void Dispose() => Dispose(isEngineUnload: false);

        internal void Dispose(bool isEngineUnload)
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _lighting?.Restore();
            if (Root) Root.gameObject.SetActive(false);
            if (isEngineUnload || !_owner || !_owner.scene.isLoaded) return;
            if (Weapon)
            {
                Object.Destroy(Weapon);
                _onDestroyRequested?.Invoke(Weapon);
            }
            if (Root)
            {
                Object.Destroy(Root.gameObject);
                _onDestroyRequested?.Invoke(Root);
            }
        }
    }
}

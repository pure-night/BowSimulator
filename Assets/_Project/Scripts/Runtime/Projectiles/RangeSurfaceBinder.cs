using System;
using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.RangeArt;
using UnityEngine;

namespace BowSimulator.Projectiles
{
    /// <summary>
    /// <see cref="RangeVisual"/> 하위 모든 <see cref="RangeSurface"/>를
    /// 5재질(<see cref="ArrowSurfaceMaterialData"/>·<see cref="ArrowSurfaceCollider"/>)과
    /// 표적 순번 매핑에 연결한다 (§4.4, §5.2).
    /// </summary>
    internal sealed class RangeSurfaceBinder : IDisposable
    {
        private readonly Dictionary<ArrowSurfaceKind, ArrowSurfaceMaterialData> _materialPresets =
            new Dictionary<ArrowSurfaceKind, ArrowSurfaceMaterialData>(5);
        private readonly Dictionary<Collider, int> _colliderToTargetIndex =
            new Dictionary<Collider, int>(16);
        private readonly List<Collider> _colliderScratch = new List<Collider>(16);

        private readonly ArrowSurfaceRegistry _registry;
        private readonly List<ArrowSurfaceCollider> _bound = new List<ArrowSurfaceCollider>();
        private readonly List<ArrowSurfaceCollider> _owned = new List<ArrowSurfaceCollider>();
        private bool _isDisposed;

        public int BoundColliderCount { get; private set; }

        public RangeSurfaceBinder(ArrowSurfaceRegistry registry)
        {
            _registry = registry;
        }

        public static RangeSurfaceBinder Create(RangeVisual range, ArrowSurfaceRegistry registry)
        {
            var binder = new RangeSurfaceBinder(registry);
            try
            {
                binder.BindRange(range);
                return binder;
            }
            catch
            {
                binder.Dispose();
                throw;
            }
        }

        public void BindRange(RangeVisual range)
        {
            if (range == null || _isDisposed)
            {
                return;
            }

            if (_materialPresets.Count != 0)
                throw new InvalidOperationException("Range surfaces are already bound.");
            CreateMaterialPresets();
            RangeSurface[] surfaces = range.GetComponentsInChildren<RangeSurface>(true);
            for (int i = 0; i < surfaces.Length; i++)
            {
                RangeSurface surface = surfaces[i];
                if (surface == null)
                {
                    continue;
                }

                ArrowSurfaceKind flightKind = MapToFlightSurfaceKind(surface.Kind);
                ArrowSurfaceMaterialData materialData = _materialPresets[flightKind];
                bool overrideThickness = surface.Kind == RangeSurfaceKind.ThinWood && surface.ThicknessMeters > 0f;

                CollectOwnedColliders(surface, _colliderScratch);
                for (int c = 0; c < _colliderScratch.Count; c++)
                {
                    Collider col = _colliderScratch[c];
                    if (col == null)
                    {
                        continue;
                    }

                    ArrowSurfaceCollider surfaceCollider = col.GetComponent<ArrowSurfaceCollider>();
                    if (surfaceCollider == null)
                    {
                        surfaceCollider = col.gameObject.AddComponent<ArrowSurfaceCollider>();
                        _owned.Add(surfaceCollider);
                    }

                    _bound.Add(surfaceCollider);
                    surfaceCollider.Initialize(
                        _registry,
                        materialData,
                        overrideThickness: overrideThickness,
                        thicknessMeters: surface.ThicknessMeters,
                        targetCollider: col);

                    if (surface.Kind == RangeSurfaceKind.Target && surface.TargetIndex >= 0)
                    {
                        _colliderToTargetIndex[col] = surface.TargetIndex;
                    }

                    BoundColliderCount++;
                }
            }

            _colliderScratch.Clear();
        }

        public bool TryGetTargetIndex(Collider hitCollider, out int targetIndex)
        {
            if (hitCollider != null && _colliderToTargetIndex.TryGetValue(hitCollider, out targetIndex))
            {
                return true;
            }

            targetIndex = -1;
            return false;
        }

        public static ArrowSurfaceKind MapToFlightSurfaceKind(RangeSurfaceKind kind)
        {
            switch (kind)
            {
                case RangeSurfaceKind.Target:
                    return ArrowSurfaceKind.Target;
                case RangeSurfaceKind.ThickWood:
                    return ArrowSurfaceKind.ThickWoodBox;
                case RangeSurfaceKind.ThinWood:
                    return ArrowSurfaceKind.ThinWoodBoard;
                case RangeSurfaceKind.Soil:
                    return ArrowSurfaceKind.SoilGrass;
                case RangeSurfaceKind.StoneMetal:
                default:
                    return ArrowSurfaceKind.StoneMetal;
            }
        }

        public static RangeSurfaceKind MapToRangeSurfaceKind(ArrowSurfaceKind kind)
        {
            switch (kind)
            {
                case ArrowSurfaceKind.Target:
                    return RangeSurfaceKind.Target;
                case ArrowSurfaceKind.ThickWoodBox:
                    return RangeSurfaceKind.ThickWood;
                case ArrowSurfaceKind.ThinWoodBoard:
                    return RangeSurfaceKind.ThinWood;
                case ArrowSurfaceKind.SoilGrass:
                    return RangeSurfaceKind.Soil;
                case ArrowSurfaceKind.StoneMetal:
                default:
                    return RangeSurfaceKind.StoneMetal;
            }
        }

        public static ImpactResult MapToImpactResult(ArrowImpactOutcome outcome)
        {
            switch (outcome)
            {
                case ArrowImpactOutcome.Embed:
                    return ImpactResult.Stick;
                case ArrowImpactOutcome.Ricochet:
                    return ImpactResult.Bounce;
                case ArrowImpactOutcome.Penetrate:
                    return ImpactResult.Pierce;
                case ArrowImpactOutcome.Drop:
                default:
                    return ImpactResult.Drop;
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            foreach (var surface in _bound)
                if (surface) surface.Unbind();
            foreach (var surface in _owned)
                if (surface) UnityEngine.Object.Destroy(surface);
            _bound.Clear();
            _owned.Clear();
            BoundColliderCount = 0;
            foreach (KeyValuePair<ArrowSurfaceKind, ArrowSurfaceMaterialData> kvp in _materialPresets)
            {
                if (kvp.Value != null)
                {
                    UnityEngine.Object.Destroy(kvp.Value);
                }
            }

            _materialPresets.Clear();
            _colliderToTargetIndex.Clear();
            _colliderScratch.Clear();
        }

        private void CreateMaterialPresets()
        {
            _materialPresets[ArrowSurfaceKind.Target] = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.Target);
            _materialPresets[ArrowSurfaceKind.ThickWoodBox] = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.ThickWoodBox);
            _materialPresets[ArrowSurfaceKind.ThinWoodBoard] = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.ThinWoodBoard);
            _materialPresets[ArrowSurfaceKind.SoilGrass] = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.SoilGrass);
            _materialPresets[ArrowSurfaceKind.StoneMetal] = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.StoneMetal);
        }

        private static void CollectOwnedColliders(RangeSurface surface, List<Collider> results)
        {
            results.Clear();
            Collider direct = surface.GetComponent<Collider>();
            if (direct != null)
            {
                results.Add(direct);
                return;
            }

            Collider[] childColliders = surface.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < childColliders.Length; i++)
            {
                Collider col = childColliders[i];
                if (col == null)
                {
                    continue;
                }

                // 하위에 별도 RangeSurface가 있으면 그쪽 바인딩에 위임한다.
                RangeSurface owner = col.GetComponentInParent<RangeSurface>(true);
                if (owner == surface)
                {
                    results.Add(col);
                }
            }
        }
    }
}

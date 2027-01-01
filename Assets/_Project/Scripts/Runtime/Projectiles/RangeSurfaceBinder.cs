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
        private bool _isShutdownBlocked;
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
            if (range == null || _isDisposed || _isShutdownBlocked)
            {
                return;
            }

            if (_materialPresets.Count != 0)
                throw new InvalidOperationException("Range surfaces are already bound.");
            CreateMaterialPresets();
            var owners = new HashSet<GameObject>();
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

                    // 울타리처럼 한 물체에 상자가 여러 개여도 표지는 하나, 등록은 충돌체마다 한다.
                    if (owners.Add(col.gameObject))
                    {
                        if (!col.TryGetComponent<ArrowSurfaceCollider>(out var surfaceCollider))
                        {
                            surfaceCollider = col.gameObject.AddComponent<ArrowSurfaceCollider>();
                            _owned.Add(surfaceCollider);
                        }
                        _bound.Add(surfaceCollider);
                        surfaceCollider.Initialize(_registry, materialData, overrideThickness,
                            surface.ThicknessMeters, includeChildColliders: false);
                    }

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
            if (!_isDisposed && !_isShutdownBlocked && hitCollider != null && _colliderToTargetIndex.TryGetValue(hitCollider, out targetIndex))
            {
                return true;
            }

            targetIndex = -1;
            return false;
        }

        // 실제 사격장은 모든 충돌체와 5개 표적의 일대일 연결을 요구한다.
        internal void ValidateBindings(RangeVisual range)
        {
            var colliders = range.GetComponentsInChildren<Collider>(true);
            if (colliders.Length != BoundColliderCount || _colliderToTargetIndex.Count != range.TargetCount)
                throw new InvalidOperationException("Range.SurfaceCount");
            var seen = new bool[range.TargetCount];
            foreach (var collider in colliders)
            {
                if (!_registry.TryGetSurface(collider, out _))
                    throw new InvalidOperationException("Range.UnboundCollider " + collider.name);
                if (!_colliderToTargetIndex.TryGetValue(collider, out int index)) continue;
                if ((uint)index >= seen.Length || seen[index] ||
                    collider.bounds.SqrDistance(range.GetTargetFace(index).position) > 0.000001f)
                    throw new InvalidOperationException("Range.TargetIndex " + index);
                seen[index] = true;
            }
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

        /// <summary>
        /// T0 종료 차단: 모든 표면 등록과 표적 매핑을 즉시 해제하고 신규 바인딩을 차단한다(컴포넌트·프리셋 파괴는 Dispose 단일 소유).
        /// </summary>
        internal void StopForShutdown()
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            _isShutdownBlocked = true;
            for (int i = 0; i < _bound.Count; i++)
            {
                if (_bound[i]) _bound[i].Unbind();
            }

            _bound.Clear();
            BoundColliderCount = 0;
            _colliderToTargetIndex.Clear();
            _colliderScratch.Clear();
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            StopForShutdown();
            foreach (var surface in _owned)
                if (surface) UnityEngine.Object.Destroy(surface);
            _owned.Clear();
            foreach (KeyValuePair<ArrowSurfaceKind, ArrowSurfaceMaterialData> kvp in _materialPresets)
            {
                if (kvp.Value != null)
                {
                    UnityEngine.Object.Destroy(kvp.Value);
                }
            }

            _materialPresets.Clear();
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

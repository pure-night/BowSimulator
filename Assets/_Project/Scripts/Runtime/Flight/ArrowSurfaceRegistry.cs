using System;
using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 비행 루프 중 GetComponent 및 GC 할당 없이 Collider의 재질 표지와 무시 대상을 조회하기 위한 실행별 등록부.
    /// </summary>
    public sealed class ArrowSurfaceRegistry
    {
        private readonly Dictionary<Collider, ArrowSurfaceCollider> _surfaceByCollider =
            new Dictionary<Collider, ArrowSurfaceCollider>(128);

        private readonly HashSet<Collider> _ignoredColliders =
            new HashSet<Collider>();

        private bool _isShutdownBlocked;

#if UNITY_INCLUDE_TESTS
        public static event Action<ArrowSurfaceRegistry> OnRegistryCreated;
#endif

        public int SurfaceCount => _surfaceByCollider.Count;
        public int IgnoredCount => _ignoredColliders.Count;
        public bool IsShutdownBlocked => _isShutdownBlocked;

        public ArrowSurfaceRegistry()
        {
#if UNITY_INCLUDE_TESTS
            OnRegistryCreated?.Invoke(this);
#endif
        }

        public void RegisterSurface(Collider collider, ArrowSurfaceCollider surface)
        {
            if (_isShutdownBlocked || collider == null || surface == null)
            {
                return;
            }

            _surfaceByCollider[collider] = surface;
        }

        public void UnregisterSurface(Collider collider, ArrowSurfaceCollider surface)
        {
            if (collider == null)
            {
                return;
            }

            if (_surfaceByCollider.TryGetValue(collider, out ArrowSurfaceCollider existing) && existing == surface)
            {
                _surfaceByCollider.Remove(collider);
            }
        }

        public bool TryGetSurface(Collider collider, out ArrowSurfaceCollider surface)
        {
            if (_isShutdownBlocked || collider == null)
            {
                surface = null;
                return false;
            }

            return _surfaceByCollider.TryGetValue(collider, out surface) && surface != null;
        }

        public void RegisterIgnored(Collider collider)
        {
            if (!_isShutdownBlocked && collider != null)
            {
                _ignoredColliders.Add(collider);
            }
        }

        public void UnregisterIgnored(Collider collider)
        {
            if (collider != null)
            {
                _ignoredColliders.Remove(collider);
            }
        }

        public bool IsIgnored(Collider collider)
        {
            return !_isShutdownBlocked && collider != null && _ignoredColliders.Contains(collider);
        }

        /// <summary>
        /// T0 종료 차단: 표면·무시 충돌체 등록을 즉시 비우고 이후 모든 신규 등록·조회를 영구 차단한다.
        /// </summary>
        public void StopForShutdown()
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            _isShutdownBlocked = true;
            _surfaceByCollider.Clear();
            _ignoredColliders.Clear();
        }

        public void Clear()
        {
            _surfaceByCollider.Clear();
            _ignoredColliders.Clear();
        }
    }
}

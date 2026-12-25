using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 비행 루프 중 GetComponent 및 GC 할당 없이 Collider의 재질 표지와 무시 대상을 조회하기 위한 정적 레지스트리.
    /// </summary>
    public static class ArrowSurfaceRegistry
    {
        private static readonly Dictionary<Collider, ArrowSurfaceCollider> SurfaceByCollider =
            new Dictionary<Collider, ArrowSurfaceCollider>(128);

        private static readonly HashSet<Collider> IgnoredColliders =
            new HashSet<Collider>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnSubsystemRegistration()
        {
            Clear();
        }

        public static void RegisterSurface(Collider collider, ArrowSurfaceCollider surface)
        {
            if (collider == null || surface == null)
            {
                return;
            }

            SurfaceByCollider[collider] = surface;
        }

        public static void UnregisterSurface(Collider collider, ArrowSurfaceCollider surface)
        {
            if (collider == null)
            {
                return;
            }

            if (SurfaceByCollider.TryGetValue(collider, out ArrowSurfaceCollider existing) && existing == surface)
            {
                SurfaceByCollider.Remove(collider);
            }
        }

        public static bool TryGetSurface(Collider collider, out ArrowSurfaceCollider surface)
        {
            if (collider == null)
            {
                surface = null;
                return false;
            }

            return SurfaceByCollider.TryGetValue(collider, out surface) && surface != null;
        }

        public static void RegisterIgnored(Collider collider)
        {
            if (collider != null)
            {
                IgnoredColliders.Add(collider);
            }
        }

        public static void UnregisterIgnored(Collider collider)
        {
            if (collider != null)
            {
                IgnoredColliders.Remove(collider);
            }
        }

        public static bool IsIgnored(Collider collider)
        {
            return collider != null && IgnoredColliders.Contains(collider);
        }

        public static void Clear()
        {
            SurfaceByCollider.Clear();
            IgnoredColliders.Clear();
        }
    }
}

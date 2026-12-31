using System;
using System.Collections.Generic;
using BowSimulator.Core;
using UnityEngine;

namespace BowSimulator.Composition
{
    /// <summary>
    /// 스코프 Build 전 역할별 실물 자산 무결성과 교차·중복·누락을 검증한다 (§2.7).
    /// </summary>
    public static class CompositionRoleValidator
    {
        public static void ValidateCatalogAndConfig(RangePrefabCatalog catalog, RangeGameConfig config)
        {
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));

            catalog.Validate();
            config.Validate();

            ValidateDistinctObjects(catalog);
        }

        private static void ValidateDistinctObjects(RangePrefabCatalog catalog)
        {
            var seen = new HashSet<UnityEngine.Object>();
            RequireUniqueRole(seen, catalog.Range, nameof(catalog.Range));
            RequireUniqueRole(seen, catalog.LateMorning, nameof(catalog.LateMorning));
            RequireUniqueRole(seen, catalog.Rig, nameof(catalog.Rig));
            RequireUniqueRole(seen, catalog.Body, nameof(catalog.Body));
            RequireUniqueRole(seen, catalog.LeftGlove, nameof(catalog.LeftGlove));
            RequireUniqueRole(seen, catalog.RightGlove, nameof(catalog.RightGlove));
            RequireUniqueRole(seen, catalog.LeftGhost, nameof(catalog.LeftGhost));
            RequireUniqueRole(seen, catalog.RightGhost, nameof(catalog.RightGhost));
            RequireUniqueRole(seen, catalog.Bow, nameof(catalog.Bow));
            RequireUniqueRole(seen, catalog.Quiver, nameof(catalog.Quiver));
            RequireUniqueRole(seen, catalog.Arrow, nameof(catalog.Arrow));
            RequireUniqueRole(seen, catalog.Impact, nameof(catalog.Impact));
            RequireUniqueRole(seen, catalog.ReturnRing, nameof(catalog.ReturnRing));
            RequireUniqueRole(seen, catalog.DropWarning, nameof(catalog.DropWarning));
            RequireUniqueRole(seen, catalog.TeleportDenied, nameof(catalog.TeleportDenied));
            RequireUniqueRole(seen, catalog.LockMarker, nameof(catalog.LockMarker));
        }

        private static void RequireUniqueRole(HashSet<UnityEngine.Object> seen, UnityEngine.Object roleObject, string roleName)
        {
            if (!roleObject) throw new InvalidOperationException("Missing role: " + roleName);
            if (!seen.Add(roleObject))
                throw new InvalidOperationException("Duplicate shared object across roles: " + roleName);
        }
    }
}

using System;
using BowSimulator.Core;
using BowSimulator.Settings;
using VContainer.Unity;

namespace BowSimulator.Composition
{
    /// <summary>
    /// 프로덕션 등록 모듈 조합 팩터리.
    /// 실제 맵 기동과 단위 1 격리 시험이 동일한 7+1 등록 모듈 세트를 사용한다.
    /// </summary>
    public static class ProductionInstallerFactory
    {
        public static IInstaller[] CreateMapInstallers(
            MapStartupOptions options,
            RangePrefabCatalog catalog,
            RangeGameConfig config,
            RangePreferences preferences)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));

            return new IInstaller[]
            {
                new MapInstaller(options, catalog, config),
                new SaveInstaller(preferences),
                new InputInstaller(catalog, config),
                new WeaponInstaller(catalog, config),
                new GearInstaller(catalog, config),
                new ProjectileInstaller(catalog, config),
                new UIInstaller(catalog, config)
            };
        }

        public static IInstaller[] CreateFacilityInstallers(
            FacilityOpeningDescriptor descriptor,
            FacilityNonOwningAssetsHandle assets = null)
        {
            if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
            return new IInstaller[]
            {
                new FacilityInstaller(descriptor, assets)
            };
        }
    }
}

using System;
using BowSimulator.Core;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Composition
{
    /// <summary>무기 역할·프로필 검증 모듈을 맵 스코프에 등록한다.</summary>
    public sealed class WeaponInstaller : IInstaller
    {
        private readonly RangePrefabCatalog _catalog;
        private readonly RangeGameConfig _config;

        public WeaponInstaller(RangePrefabCatalog catalog, RangeGameConfig config)
        {
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));
            _catalog = catalog;
            _config = config;
        }

        public void Install(IContainerBuilder builder)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            if (builder.Exists(typeof(WeaponStartupValidator), includeInterfaceTypes: true))
                throw new InvalidOperationException("Duplicate registration: WeaponStartupValidator");

            builder.Register<WeaponStartupValidator>(Lifetime.Singleton)
                .WithParameter("catalog", _catalog)
                .WithParameter("config", _config)
                .As<IWeaponStartupValidator>()
                .AsSelf();
        }
    }
}

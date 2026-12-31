using System;
using BowSimulator.Core;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Composition
{
    /// <summary>맵 공용 세대 옵션·공용 등록부·단일 GameFlow 생성 루트를 부모 스코프에 등록한다.</summary>
    public sealed class MapInstaller : IInstaller
    {
        private readonly MapStartupOptions _options;
        private readonly RangePrefabCatalog _catalog;
        private readonly RangeGameConfig _config;

        public MapInstaller(MapStartupOptions options, RangePrefabCatalog catalog, RangeGameConfig config)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));
            _catalog = catalog;
            _config = config;
        }

        public void Install(IContainerBuilder builder)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            if (builder.Exists(typeof(MapSharedRegistry), includeInterfaceTypes: true))
                throw new InvalidOperationException("Duplicate registration: MapSharedRegistry");
            if (builder.Exists(typeof(MapStartupOptions)))
                throw new InvalidOperationException("Duplicate registration: MapStartupOptions");
            if (builder.Exists(typeof(MapGameFlowFactory), includeInterfaceTypes: true))
                throw new InvalidOperationException("Duplicate registration: MapGameFlowFactory");

            builder.RegisterInstance(_options);
            builder.Register<MapSharedRegistry>(Lifetime.Singleton)
                .As<IMapSharedContext>()
                .As<IMapOpeningObserver>()
                .AsSelf();
            builder.Register<MapPlayerReadinessValidator>(Lifetime.Singleton).AsSelf();
            builder.Register<MapWorldReadinessValidator>(Lifetime.Singleton)
                .WithParameter("catalog", _catalog)
                .WithParameter("config", _config)
                .AsSelf();
            builder.Register<MapGameFlowFactory>(Lifetime.Singleton)
                .As<IMapGameFlowFactory>()
                .AsSelf();
        }
    }
}

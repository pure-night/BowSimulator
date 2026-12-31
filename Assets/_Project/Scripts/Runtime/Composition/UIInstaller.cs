using System;
using BowSimulator.Core;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Composition
{
    /// <summary>공통 UI·마커 역할 검증 모듈을 맵 스코프에 등록한다.</summary>
    public sealed class UIInstaller : IInstaller
    {
        private readonly RangePrefabCatalog _catalog;
        private readonly RangeGameConfig _config;

        public UIInstaller(RangePrefabCatalog catalog, RangeGameConfig config)
        {
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));
            _catalog = catalog;
            _config = config;
        }

        public void Install(IContainerBuilder builder)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            if (builder.Exists(typeof(UIStartupValidator), includeInterfaceTypes: true))
                throw new InvalidOperationException("Duplicate registration: UIStartupValidator");

            builder.Register<UIStartupValidator>(Lifetime.Singleton)
                .WithParameter("catalog", _catalog)
                .WithParameter("config", _config)
                .As<IUIStartupValidator>()
                .AsSelf();
        }
    }
}

using System;
using BowSimulator.Core;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Composition
{
    /// <summary>입력·이동 검증 및 수동 선택 모듈을 맵 스코프에 등록한다.</summary>
    public sealed class InputInstaller : IInstaller
    {
        private readonly RangePrefabCatalog _catalog;
        private readonly RangeGameConfig _config;

        public InputInstaller(RangePrefabCatalog catalog, RangeGameConfig config)
        {
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));
            _catalog = catalog;
            _config = config;
        }

        public void Install(IContainerBuilder builder)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            if (builder.Exists(typeof(InputStartupValidator), includeInterfaceTypes: true))
                throw new InvalidOperationException("Duplicate registration: InputStartupValidator");

            builder.Register<InputStartupValidator>(Lifetime.Singleton)
                .WithParameter("catalog", _catalog)
                .WithParameter("config", _config)
                .As<IInputStartupValidator>()
                .AsSelf();
        }
    }
}

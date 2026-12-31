using System;
using BowSimulator.Core;
using VContainer;

namespace BowSimulator.Composition
{
    /// <summary>화살 템플릿·착탄 효과·비행/회수 설정·예열 용량을 기동 시 검증한다.</summary>
    public sealed class ProjectileStartupValidator : IProjectileStartupValidator
    {
        private readonly RangePrefabCatalog _catalog;
        private readonly RangeGameConfig _config;

        [Inject]
        public ProjectileStartupValidator(RangePrefabCatalog catalog, RangeGameConfig config)
        {
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));
            _catalog = catalog;
            _config = config;
        }

        public void ValidateRoles()
        {
            if (!_catalog.Arrow) throw new InvalidOperationException("Arrow");
            _catalog.Arrow.Validate();
            if (!_catalog.Impact) throw new InvalidOperationException("Impact");
            if (!_config.Flight) throw new InvalidOperationException("Flight");
            if (!_config.Recovery) throw new InvalidOperationException("Recovery");
            if (_config.InitialArrowCount < 1) throw new InvalidOperationException("InitialArrowCount");
        }
    }
}

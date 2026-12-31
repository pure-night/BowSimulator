using System;
using BowSimulator.Core;
using VContainer;

namespace BowSimulator.Composition
{
    /// <summary>월드 영역(투사체·공통 UI·맵 전체 역할 비중복)을 기동 시 검증한다.</summary>
    public sealed class MapWorldReadinessValidator
    {
        private readonly IProjectileStartupValidator _projectile;
        private readonly IUIStartupValidator _ui;
        private readonly RangePrefabCatalog _catalog;
        private readonly RangeGameConfig _config;

        [Inject]
        public MapWorldReadinessValidator(
            IProjectileStartupValidator projectile,
            IUIStartupValidator ui,
            RangePrefabCatalog catalog,
            RangeGameConfig config)
        {
            _projectile = projectile ?? throw new ArgumentNullException(nameof(projectile));
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));
            _catalog = catalog;
            _config = config;
        }

        public int ValidateAll()
        {
            _projectile.ValidateRoles();
            _ui.ValidateRoles();
            CompositionRoleValidator.ValidateCatalogAndConfig(_catalog, _config);
            return 3;
        }
    }
}

using System;
using BowSimulator.Core;
using VContainer;

namespace BowSimulator.Composition
{
    /// <summary>무기 실물·장궁 프로필·상호작용 설정을 기동 시 검증한다.</summary>
    public sealed class WeaponStartupValidator : IWeaponStartupValidator
    {
        private readonly RangePrefabCatalog _catalog;
        private readonly RangeGameConfig _config;

        [Inject]
        public WeaponStartupValidator(RangePrefabCatalog catalog, RangeGameConfig config)
        {
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));
            _catalog = catalog;
            _config = config;
        }

        public void ValidateRoles()
        {
            if (!_catalog.Bow) throw new InvalidOperationException("Bow");
            if (!_config.Longbow) throw new InvalidOperationException("Longbow");
            if (!_config.Interaction) throw new InvalidOperationException("Interaction");
        }
    }
}

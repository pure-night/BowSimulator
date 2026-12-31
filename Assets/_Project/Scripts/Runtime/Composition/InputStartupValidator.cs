using System;
using BowSimulator.Core;
using VContainer;

namespace BowSimulator.Composition
{
    /// <summary>리그·이동·장비 입력 프로필과 수동 시뮬레이션 선택을 기동 시 검증·적용한다.</summary>
    public sealed class InputStartupValidator : IInputStartupValidator
    {
        private readonly MapStartupOptions _options;
        private readonly RangePrefabCatalog _catalog;
        private readonly RangeGameConfig _config;

        public bool IsManual => _options.IsManual;

        [Inject]
        public InputStartupValidator(MapStartupOptions options, RangePrefabCatalog catalog, RangeGameConfig config)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));
            _catalog = catalog;
            _config = config;
        }

        public void ValidateRoles()
        {
            if (!_catalog.Rig) throw new InvalidOperationException("Rig");
            _catalog.Rig.Validate();
            if (!_config.Movement) throw new InvalidOperationException("Movement");
            if (!_config.Equipment) throw new InvalidOperationException("Equipment");
        }

        public void ApplyManualMode(Action enableManual)
        {
            if (enableManual == null) throw new ArgumentNullException(nameof(enableManual));
            if (_options.IsManual)
            {
                enableManual();
            }
        }
    }
}

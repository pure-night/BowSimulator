using System;
using BowSimulator.Core;
using VContainer;

namespace BowSimulator.Composition
{
    /// <summary>패널·가이드 머티리얼과 4종 마커 역할 분리를 기동 시 검증한다.</summary>
    public sealed class UIStartupValidator : IUIStartupValidator
    {
        private readonly RangePrefabCatalog _catalog;
        private readonly RangeGameConfig _config;

        [Inject]
        public UIStartupValidator(RangePrefabCatalog catalog, RangeGameConfig config)
        {
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));
            _catalog = catalog;
            _config = config;
        }

        public void ValidateRoles()
        {
            if (!_config.Panel) throw new InvalidOperationException("Panel");
            if (!_config.Guide) throw new InvalidOperationException("Guide");
            if (!_catalog.ReturnRing || _catalog.ReturnRing.name != "ReturnRing")
                throw new InvalidOperationException("ReturnRing");
            if (!_catalog.DropWarning || _catalog.DropWarning.name != "DropWarning")
                throw new InvalidOperationException("DropWarning");
            if (!_catalog.TeleportDenied || _catalog.TeleportDenied.name != "TeleportDenied")
                throw new InvalidOperationException("TeleportDenied");
            if (!_catalog.LockMarker || _catalog.LockMarker.name != "LockMarker")
                throw new InvalidOperationException("LockMarker");
        }
    }
}

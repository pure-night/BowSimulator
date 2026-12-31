using System;
using BowSimulator.Core;
using VContainer;

namespace BowSimulator.Composition
{
    /// <summary>몸체·화살통·좌우 장갑/고스트 역할 일치와 중복 배선을 기동 시 검증한다.</summary>
    public sealed class GearStartupValidator : IGearStartupValidator
    {
        private readonly RangePrefabCatalog _catalog;
        private readonly RangeGameConfig _config;

        [Inject]
        public GearStartupValidator(RangePrefabCatalog catalog, RangeGameConfig config)
        {
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));
            _catalog = catalog;
            _config = config;
        }

        public void ValidateRoles()
        {
            if (!_catalog.Body) throw new InvalidOperationException("Body");
            if (!_catalog.Quiver) throw new InvalidOperationException("Quiver");
            if (!_catalog.LeftGlove) throw new InvalidOperationException("LeftGlove");
            if (!_catalog.RightGlove) throw new InvalidOperationException("RightGlove");
            if (!_catalog.LeftGhost) throw new InvalidOperationException("LeftGhost");
            if (!_catalog.RightGhost) throw new InvalidOperationException("RightGhost");
            if (!_config.Equipment) throw new InvalidOperationException("Equipment");

            if (!_catalog.LeftGlove.IsLeft || _catalog.RightGlove.IsLeft)
                throw new InvalidOperationException("LeftGlove / RightGlove");
            if (_catalog.LeftGlove == _catalog.RightGlove)
                throw new InvalidOperationException("Duplicate LeftGlove / RightGlove");
            if (_catalog.LeftGhost.name != "GhostControllerLeft")
                throw new InvalidOperationException("GhostControllerLeft");
            if (_catalog.RightGhost.name != "GhostControllerRight")
                throw new InvalidOperationException("GhostControllerRight");
            if (_catalog.LeftGhost == _catalog.RightGhost)
                throw new InvalidOperationException("Duplicate LeftGhost / RightGhost");
        }
    }
}

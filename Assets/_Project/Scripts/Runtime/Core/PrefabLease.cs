using System;

namespace BowSimulator.Core
{
    /// <summary>한 실행의 사용권. 마지막 복제본 정리 후 메인 스레드에서 반환한다.</summary>
    public sealed class PrefabLease : IDisposable
    {
        private RangePrefabCatalog _catalog;
        private RangeGameConfig _config;
        private Action _release;

        public RangePrefabCatalog Catalog => _catalog ?? throw new ObjectDisposedException(nameof(PrefabLease));
        public RangeGameConfig Config => _config ?? throw new ObjectDisposedException(nameof(PrefabLease));

        public PrefabLease(RangePrefabCatalog catalog, RangeGameConfig config, Action release = null)
        {
            if (!catalog) throw new ArgumentNullException(nameof(catalog));
            if (!config) throw new ArgumentNullException(nameof(config));
            catalog.Validate();
            config.Validate();
            _catalog = catalog;
            _config = config;
            _release = release;
        }

        public void Dispose()
        {
            Action release = _release;
            _release = null;
            _catalog = null;
            _config = null;
            release?.Invoke();
        }
    }
}

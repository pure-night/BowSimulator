using System;
using System.Threading;
using System.Threading.Tasks;

namespace BowSimulator.Core
{
    /// <summary>직접 연결된 자산을 메인 스레드에서 프레임 대기 없이 검증한다.</summary>
    public sealed class CatalogPrefabProvider : IPrefabProvider
    {
        private readonly RangePrefabCatalog _catalog;
        private readonly RangeGameConfig _config;

        public CatalogPrefabProvider(RangePrefabCatalog catalog, RangeGameConfig config)
        {
            _catalog = catalog;
            _config = config;
        }

        public ValueTask<PrefabLease> PrepareAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return new ValueTask<PrefabLease>(Task.FromCanceled<PrefabLease>(cancellationToken));

            try
            {
                return new ValueTask<PrefabLease>(new PrefabLease(_catalog, _config));
            }
            catch (Exception error)
            {
                return new ValueTask<PrefabLease>(Task.FromException<PrefabLease>(error));
            }
        }
    }
}

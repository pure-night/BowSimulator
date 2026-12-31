using System;
using System.Collections.Generic;
using VContainer;

namespace BowSimulator.Composition
{
    /// <summary>
    /// 맵당 1개 생성되는 부모 Lifetime.Singleton 공용 등록부.
    /// IMapSharedContext와 IMapOpeningObserver 두 별칭 계약이 동일 인스턴스 1회 생성·1회 해제를 공유한다.
    /// </summary>
    public sealed class MapSharedRegistry : IMapSharedContext, IMapOpeningObserver, IDisposable
    {
        private readonly HashSet<string> _activeOpenings = new HashSet<string>(StringComparer.Ordinal);
        private bool _isDisposed;

        public int Generation { get; }
        public bool IsManual { get; }
        public string MapKey { get; }
        public bool IsDisposed => _isDisposed;
        public int ActiveOpeningCount => _activeOpenings.Count;
        public int DisposeCount { get; private set; }

        [Inject]
        public MapSharedRegistry(MapStartupOptions options)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            Generation = options.Generation;
            IsManual = options.IsManual;
            MapKey = options.MapKey;
        }

        public void RegisterOpening(string openingId, string facilityKey)
        {
            if (_isDisposed) throw new ObjectDisposedException(nameof(MapSharedRegistry));
            if (string.IsNullOrEmpty(openingId)) throw new ArgumentException("OpeningId required", nameof(openingId));
            if (string.IsNullOrEmpty(facilityKey)) throw new ArgumentException("FacilityKey required", nameof(facilityKey));
            if (!_activeOpenings.Add(openingId))
                throw new InvalidOperationException("Duplicate facility opening: " + openingId);
        }

        public void UnregisterOpening(string openingId)
        {
            if (string.IsNullOrEmpty(openingId)) return;
            _activeOpenings.Remove(openingId);
        }

        public bool HasOpening(string openingId)
        {
            return !string.IsNullOrEmpty(openingId) && _activeOpenings.Contains(openingId);
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            DisposeCount++;
            _activeOpenings.Clear();
        }
    }
}

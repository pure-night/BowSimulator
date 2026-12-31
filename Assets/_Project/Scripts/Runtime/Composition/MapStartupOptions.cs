using System;

namespace BowSimulator.Composition
{
    /// <summary>기동 전 고정된 맵 세대·시뮬레이션 모드 옵션.</summary>
    public sealed class MapStartupOptions
    {
        public int Generation { get; }
        public bool IsManual { get; }
        public string MapKey { get; }

        public MapStartupOptions(int generation, bool isManual, string mapKey)
        {
            if (generation <= 0) throw new ArgumentOutOfRangeException(nameof(generation));
            if (string.IsNullOrEmpty(mapKey)) throw new ArgumentException("MapKey required", nameof(mapKey));
            Generation = generation;
            IsManual = isManual;
            MapKey = mapKey;
        }
    }
}

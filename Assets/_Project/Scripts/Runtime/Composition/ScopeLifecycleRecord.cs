using System.Diagnostics;

namespace BowSimulator.Composition
{
    /// <summary>테스트 한정 생명주기 구간 계측 표본.</summary>
    public readonly struct ScopeLifecycleRecord
    {
        public ScopeLifecycleEventKind Kind { get; }
        public int Generation { get; }
        public string ScopeKey { get; }
        public long ElapsedTicks { get; }
        public long AllocatedBytes { get; }

        public double ElapsedMilliseconds => ElapsedTicks * 1000.0 / Stopwatch.Frequency;

        public ScopeLifecycleRecord(
            ScopeLifecycleEventKind kind,
            int generation,
            string scopeKey,
            long elapsedTicks,
            long allocatedBytes)
        {
            Kind = kind;
            Generation = generation;
            ScopeKey = scopeKey ?? string.Empty;
            ElapsedTicks = elapsedTicks;
            AllocatedBytes = allocatedBytes;
        }
    }
}

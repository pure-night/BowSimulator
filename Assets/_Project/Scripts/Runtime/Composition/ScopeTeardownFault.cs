using System;

namespace BowSimulator.Composition
{
    /// <summary>종료·반환 구간에서 격리 기록한 단일 실패 원문.</summary>
    public readonly struct ScopeTeardownFault
    {
        public string ResourceId { get; }
        public int Generation { get; }
        public string Stage { get; }
        public Exception Exception { get; }

        public ScopeTeardownFault(string resourceId, int generation, string stage, Exception exception)
        {
            ResourceId = resourceId ?? string.Empty;
            Generation = generation;
            Stage = stage ?? string.Empty;
            Exception = exception;
        }
    }
}

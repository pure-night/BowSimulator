using System;
using BowSimulator.Core;

namespace BowSimulator.Composition
{
    /// <summary>외부 원장이 추적하는 단일 사용권(PrefabLease) 반환 기록.</summary>
    public sealed class TrackedLeaseEntry
    {
        public string ResourceId { get; }
        public int Generation { get; }
        public bool IsChildLease { get; }
        public PrefabLease Lease { get; }
        public bool HasAttemptedReturn { get; private set; }
        public int ReturnAttemptCount { get; private set; }
        public bool HasReturned { get; private set; }
        public bool HasFaulted { get; private set; }
        public bool IsSettled => HasReturned || HasFaulted;
        public Exception FaultException { get; private set; }

        public TrackedLeaseEntry(string resourceId, int generation, bool isChildLease, PrefabLease lease)
        {
            if (string.IsNullOrEmpty(resourceId)) throw new ArgumentException("ResourceId required", nameof(resourceId));
            if (generation <= 0) throw new ArgumentOutOfRangeException(nameof(generation));
            ResourceId = resourceId;
            Generation = generation;
            IsChildLease = isChildLease;
            Lease = lease ?? throw new ArgumentNullException(nameof(lease));
        }

        public void MarkReturnAttempted()
        {
            HasAttemptedReturn = true;
            ReturnAttemptCount++;
        }

        public void MarkReturned()
        {
            HasReturned = true;
        }

        public void MarkFaulted(Exception error)
        {
            HasFaulted = true;
            FaultException = error;
        }
    }
}

using System;

namespace BowSimulator.Composition
{
    /// <summary>시설 개장 식별 정보.</summary>
    public sealed class FacilityOpeningDescriptor
    {
        public string FacilityKey { get; }
        public string OpeningId { get; }
        public int MapGeneration { get; }

        public FacilityOpeningDescriptor(string facilityKey, string openingId, int mapGeneration)
        {
            if (string.IsNullOrEmpty(facilityKey)) throw new ArgumentException("FacilityKey required", nameof(facilityKey));
            if (string.IsNullOrEmpty(openingId)) throw new ArgumentException("OpeningId required", nameof(openingId));
            if (mapGeneration <= 0) throw new ArgumentOutOfRangeException(nameof(mapGeneration));
            FacilityKey = facilityKey;
            OpeningId = openingId;
            MapGeneration = mapGeneration;
        }
    }
}

namespace BowSimulator.Composition
{
    /// <summary>맵 단위 공용 컨텍스트 계약. 부모 Lifetime.Singleton으로 등록한다.</summary>
    public interface IMapSharedContext
    {
        int Generation { get; }
        bool IsManual { get; }
        bool IsDisposed { get; }
        int ActiveOpeningCount { get; }
        void RegisterOpening(string openingId, string facilityKey);
        void UnregisterOpening(string openingId);
    }
}

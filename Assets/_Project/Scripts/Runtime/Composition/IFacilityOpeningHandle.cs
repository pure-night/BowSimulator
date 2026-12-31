namespace BowSimulator.Composition
{
    /// <summary>시설 개장별 자식 스코프 전용 핸들 계약(Lifetime.Scoped).</summary>
    public interface IFacilityOpeningHandle
    {
        string OpeningId { get; }
        string FacilityKey { get; }
        int MapGeneration { get; }
        bool IsPublished { get; }
        bool IsClosed { get; }
        IMapSharedContext MapContext { get; }
        void Publish();
    }
}

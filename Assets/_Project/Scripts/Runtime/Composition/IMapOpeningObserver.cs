namespace BowSimulator.Composition
{
    /// <summary>동일 맵 공용 Singleton의 읽기 전용 별칭 계약(단일 생성·단일 해제 검증 대상).</summary>
    public interface IMapOpeningObserver
    {
        int Generation { get; }
        int ActiveOpeningCount { get; }
        bool IsDisposed { get; }
        bool HasOpening(string openingId);
    }
}

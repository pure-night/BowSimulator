namespace BowSimulator.Composition
{
    /// <summary>
    /// 스코프가 관리하는 단일 GameFlow 생성 팩터리 계약 (§2.6 기동 계약 3번·§7.1 단독 외부 소유).
    /// </summary>
    public interface IMapGameFlowFactory
    {
        bool HasCreatedFlow { get; }
        int CreatedCount { get; }
        int ValidationPassCount { get; }
    }
}

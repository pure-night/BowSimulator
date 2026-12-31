namespace BowSimulator.Composition
{
    /// <summary>외부 세대 원장의 종료 상태. 취소 미확정·해제 실패·완료를 구분한다.</summary>
    public enum ScopeTeardownState
    {
        Active = 0,
        ClosingT0 = 1,
        PendingCancellation = 2,
        PendingDeferredDestroy = 3,
        Completed = 4,
        Faulted = 5
    }
}

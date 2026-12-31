namespace BowSimulator.Composition
{
    /// <summary>단위 1 스코프·종료 계측 구간 식별자.</summary>
    public enum ScopeLifecycleEventKind
    {
        PrepareStart = 0,
        PrepareComplete = 1,
        PrepareCanceled = 2,
        LateLeaseReturned = 3,
        RegisterStart = 4,
        RegisterComplete = 5,
        RootBuildStart = 6,
        RootBuildComplete = 7,
        ChildOpenStart = 8,
        ChildOpenComplete = 9,
        ChildCloseStart = 10,
        ChildCloseComplete = 11,
        FirstActivation = 12,
        Publish = 13,
        T0Start = 14,
        T0Complete = 15,
        T1Start = 16,
        T1Complete = 17,
        LeaseReleased = 18,
        TeardownFault = 19
    }
}

namespace BowSimulator.Gear
{
    /// <summary>장궁·화살통 실물 장비의 현재 배치 상태입니다.</summary>
    public enum GearLocation
    {
        OnRack = 0,
        Held = 1,
        Mounted = 2,
        Ground = 3,
        Recalling = 4
    }
}

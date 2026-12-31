namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>03 문서 3.4절에서 원거리 회수의 유예를 바로 취소하는 조건입니다.</summary>
    public enum PickupInterruption
    {
        Disconnected,
        PositionLost,
        RotationLost,
        ButtonLost,
        MenuOpened,
        HeadsetBlocked,
        AppPaused,
        OtherHandLost,
        TeleportAimed
    }
}

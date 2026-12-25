using System;

namespace BowSimulator.Weapons
{
    [Flags]
    public enum SafetyLockCause
    {
        None = 0,
        SettingsMenu = 1 << 0,
        HeadsetOrSystem = 1 << 1,
        LeftHandFullLoss = 1 << 2,
        RightHandFullLoss = 1 << 3
    }
}

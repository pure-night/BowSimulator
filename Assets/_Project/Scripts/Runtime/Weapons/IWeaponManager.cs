using System;

namespace BowSimulator.Weapons
{
    public interface IWeaponManager : IDisposable
    {
        WeaponFrameOutput StepFrame(in WeaponFrameInput input);
    }
}

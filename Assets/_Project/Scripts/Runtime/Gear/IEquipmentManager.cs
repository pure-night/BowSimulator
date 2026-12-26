using System;
using System.Collections.Generic;
using BowSimulator.Weapons;

namespace BowSimulator.Gear
{
    public interface IEquipmentManager : IDisposable
    {
        void Prepare(HandSide side, ref HandFrameInput input, List<GrabCandidate> candidates);
        void Apply(in WeaponFrameOutput frame, float deltaTime);
    }
}

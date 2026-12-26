using System;
using System.Collections.Generic;
using BowSimulator.Weapons;

namespace BowSimulator.Projectiles
{
    public interface IProjectileManager : IDisposable
    {
        void Prepare(HandSide side, ref HandFrameInput input, List<GrabCandidate> candidates, bool isPullCanceled);
        void Apply(in WeaponFrameOutput frame);
        void StepSimulation(float deltaTime);
    }
}

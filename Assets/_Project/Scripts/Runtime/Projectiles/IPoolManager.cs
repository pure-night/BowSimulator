using System;

namespace BowSimulator.Projectiles
{
    internal interface IPoolManager : IDisposable
    {
        void Prewarm(int count);
        RangeArrowInstance Rent();
        void Return(RangeArrowInstance arrow);
    }
}

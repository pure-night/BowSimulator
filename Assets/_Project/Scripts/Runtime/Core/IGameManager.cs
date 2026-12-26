using System;
using BowSimulator.Settings;

namespace BowSimulator.Core
{
    public interface IGameManager : IDisposable
    {
        void BindPreferences(RangePreferences preferences);
        void Tick(float deltaTime);
    }
}

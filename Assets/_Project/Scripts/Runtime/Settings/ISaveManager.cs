using System;

namespace BowSimulator.Settings
{
    public interface ISaveManager : IDisposable
    {
        RangePreferences Preferences { get; }
        void SaveIfDue();
        void Save();
    }
}

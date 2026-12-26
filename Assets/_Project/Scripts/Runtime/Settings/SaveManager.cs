namespace BowSimulator.Settings
{
    internal sealed class SaveManager : ISaveManager
    {
        public RangePreferences Preferences { get; }
        private bool _isDisposed;

        public SaveManager(RangePreferences preferences)
        {
            Preferences = preferences ?? new RangePreferences();
        }

        public void SaveIfDue()
        {
            if (!_isDisposed) Preferences.SaveIfDue();
        }

        public void Save()
        {
            if (!_isDisposed) Preferences.Save();
        }

        public void Dispose()
        {
            Save();
            _isDisposed = true;
        }
    }
}

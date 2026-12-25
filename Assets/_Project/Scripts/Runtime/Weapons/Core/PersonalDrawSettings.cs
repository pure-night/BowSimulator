namespace BowSimulator.Weapons
{
    public sealed class PersonalDrawSettings
    {
        private int _configuredMaxDrawCm;
        private int _activeMaxDrawCm;
        private bool _hasPendingChange;

        public int ConfiguredMaxDrawCm => _configuredMaxDrawCm;
        public int ActiveMaxDrawCm => _activeMaxDrawCm;
        public float ConfiguredMaxDrawMeters => _configuredMaxDrawCm * 0.01f;
        public float ActiveMaxDrawMeters => _activeMaxDrawCm * 0.01f;
        public bool HasPendingChange => _hasPendingChange;

        public PersonalDrawSettings(int initialMaxDrawCm = BowInteractionConfig.DefaultPersonalMaxDrawCm)
        {
            if (IsValidCentimeters(initialMaxDrawCm))
            {
                _configuredMaxDrawCm = initialMaxDrawCm;
            }
            else
            {
                _configuredMaxDrawCm = BowInteractionConfig.DefaultPersonalMaxDrawCm;
            }

            _activeMaxDrawCm = _configuredMaxDrawCm;
            _hasPendingChange = false;
        }

        public static bool IsValidCentimeters(int centimeters)
        {
            return centimeters >= BowInteractionConfig.MinPersonalMaxDrawCm
                && centimeters <= BowInteractionConfig.MaxPersonalMaxDrawCm;
        }

        public bool TrySetMaxDrawCm(int centimeters, bool isProjectileCurrentlyLoaded)
        {
            if (!IsValidCentimeters(centimeters))
            {
                return false;
            }

            _configuredMaxDrawCm = centimeters;
            if (isProjectileCurrentlyLoaded)
            {
                _hasPendingChange = _activeMaxDrawCm != _configuredMaxDrawCm;
            }
            else
            {
                _activeMaxDrawCm = _configuredMaxDrawCm;
                _hasPendingChange = false;
            }

            return true;
        }

        public void ApplyPendingIfAny()
        {
            if (!_hasPendingChange)
            {
                return;
            }

            _activeMaxDrawCm = _configuredMaxDrawCm;
            _hasPendingChange = false;
        }

        public float ComputeWeaponMaxDrawMeters(WeaponProfile profile)
        {
            if (profile == null)
            {
                return ActiveMaxDrawMeters;
            }

            return profile.ComputePersonalMaxDrawMeters(ActiveMaxDrawMeters);
        }
    }
}

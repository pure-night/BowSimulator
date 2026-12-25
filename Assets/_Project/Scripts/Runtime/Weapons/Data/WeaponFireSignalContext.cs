namespace BowSimulator.Weapons
{
    public readonly struct WeaponFireSignalContext
    {
        public bool HasStringHandRelease { get; }
        public bool HasBowHandRelease { get; }
        public bool HasExternalFireSignal { get; }
        public bool IsSafetyLocked { get; }

        public WeaponFireSignalContext(
            bool hasStringHandRelease,
            bool hasBowHandRelease,
            bool hasExternalFireSignal,
            bool isSafetyLocked)
        {
            HasStringHandRelease = hasStringHandRelease;
            HasBowHandRelease = hasBowHandRelease;
            HasExternalFireSignal = hasExternalFireSignal;
            IsSafetyLocked = isSafetyLocked;
        }
    }
}

namespace BowSimulator.Weapons
{
    public sealed class StringReleaseFireSignal : IWeaponFireSignal
    {
        public bool EvaluateFireRequest(in WeaponFireSignalContext context)
        {
            if (context.IsSafetyLocked)
            {
                return false;
            }

            if (context.HasBowHandRelease)
            {
                return false;
            }

            return context.HasStringHandRelease;
        }

        public void ClearUnconsumedSignal()
        {
            // Stateless per-frame release check; never queues signals.
        }
    }
}

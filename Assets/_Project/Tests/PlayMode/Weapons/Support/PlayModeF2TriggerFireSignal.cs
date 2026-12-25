using BowSimulator.Weapons;

namespace BowSimulator.Tests.PlayMode.Weapons
{
    internal sealed class PlayModeF2TriggerFireSignal : IWeaponFireSignal
    {
        public bool EvaluateFireRequest(in WeaponFireSignalContext context)
        {
            if (context.IsSafetyLocked)
            {
                return false;
            }

            return context.HasExternalFireSignal;
        }

        public void ClearUnconsumedSignal()
        {
        }
    }
}

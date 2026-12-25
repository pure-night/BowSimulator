using BowSimulator.Weapons;

namespace BowSimulator.Tests.EditMode.Weapons
{
    internal sealed class F2TriggerFireSignal : IWeaponFireSignal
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
            // Never queues trigger pulses across lock or unloaded states.
        }
    }
}

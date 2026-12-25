namespace BowSimulator.Weapons
{
    public interface IWeaponFireSignal
    {
        bool EvaluateFireRequest(in WeaponFireSignalContext context);
        void ClearUnconsumedSignal();
    }
}

namespace BowSimulator.Weapons
{
    // Runs between the safety decision and the first geometry query.
    public interface IFrameMotion
    {
        RigDelta Move(in WeaponFrameInput input, bool isPaused);
        void PrepareHands(ref WeaponFrameInput input, bool isPaused);
    }
}

using BowSimulator.Settings;

namespace BowSimulator.Weapons
{
    internal sealed class WeaponManager : IWeaponManager
    {
        private readonly WeaponControllerBehaviour _weapon;
        private bool _isDisposed;
        public WeaponExecutionSession Session { get; }
        public WeaponFrameOutput LastFrame => _weapon.LastOutput;

        public WeaponManager(WeaponControllerBehaviour weapon, WeaponProfile profile,
            BowInteractionConfig interaction, IWeaponObstacleQuery query, IFrameMotion motion)
        {
            _weapon = weapon;
            weapon.Initialize(profile, interaction, obstacleQuery: query);
            Session = weapon.Session;
            Session.Motion = motion;
        }

        public WeaponFrameOutput StepFrame(in WeaponFrameInput input) => _weapon.StepFrame(in input);

        public void ApplyOption(RangeOption option, int value)
        {
            switch (option)
            {
                case RangeOption.LeftGrip:
                    _weapon.SetHandGripMode(HandSide.Left, (GripMode)value);
                    break;
                case RangeOption.RightGrip:
                    _weapon.SetHandGripMode(HandSide.Right, (GripMode)value);
                    break;
                case RangeOption.DrawCentimeters:
                    _weapon.TrySetPersonalMaxDrawCm(value);
                    break;
            }
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _weapon.ReleaseSession();
        }
    }
}

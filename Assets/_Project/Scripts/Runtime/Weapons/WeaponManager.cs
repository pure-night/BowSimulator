using BowSimulator.Settings;

namespace BowSimulator.Weapons
{
    internal sealed class WeaponManager : IWeaponManager
    {
        private readonly WeaponControllerBehaviour _weapon;
        private bool _isDisposed;
        private bool _isShutdownStopped;
        public WeaponExecutionSession Session { get; }
        public WeaponFrameOutput LastFrame => _weapon ? _weapon.LastOutput : default;

        public WeaponManager(WeaponControllerBehaviour weapon, WeaponProfile profile,
            BowInteractionConfig interaction, IWeaponObstacleQuery query, IFrameMotion motion)
        {
            _weapon = weapon;
            weapon.Initialize(profile, interaction, obstacleQuery: query);
            Session = weapon.Session;
            Session.Motion = motion;
        }

        public WeaponFrameOutput StepFrame(in WeaponFrameInput input)
        {
            if (_isDisposed || _isShutdownStopped || !_weapon) return default;
            return _weapon.StepFrame(in input);
        }

        public void ApplyOption(RangeOption option, int value)
        {
            if (_isDisposed || _isShutdownStopped || !_weapon) return;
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

        /// <summary>
        /// 종료 T0 초입에서 세션·컨트롤러의 진행, 통지, 재생성만 먼저 봉쇄한다.
        /// 실제 세션 해제(ReleaseSession)는 기존 Dispose 소유자가 단 1회 유지한다.
        /// </summary>
        internal void StopForShutdown()
        {
            if (_isShutdownStopped) return;
            _isShutdownStopped = true;
            Session?.StopForShutdown();
            if (_weapon) _weapon.StopForShutdown();
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            StopForShutdown();
            if (_weapon) _weapon.ReleaseSession();
        }
    }
}

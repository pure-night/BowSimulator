using System;
using VContainer;

namespace BowSimulator.Composition
{
    /// <summary>플레이어 영역(입력·무기·장비) 등록 모듈을 기동 시 일괄 검증·적용한다.</summary>
    public sealed class MapPlayerReadinessValidator
    {
        private readonly IInputStartupValidator _input;
        private readonly IWeaponStartupValidator _weapon;
        private readonly IGearStartupValidator _gear;

        public bool IsManual => _input.IsManual;

        [Inject]
        public MapPlayerReadinessValidator(
            IInputStartupValidator input,
            IWeaponStartupValidator weapon,
            IGearStartupValidator gear)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _weapon = weapon ?? throw new ArgumentNullException(nameof(weapon));
            _gear = gear ?? throw new ArgumentNullException(nameof(gear));
        }

        public int ValidateAll()
        {
            _input.ValidateRoles();
            _weapon.ValidateRoles();
            _gear.ValidateRoles();
            return 3;
        }

        public void ApplyPreStart(Action enableManual)
        {
            _input.ApplyManualMode(enableManual);
        }
    }
}

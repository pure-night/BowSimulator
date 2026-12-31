using System;

namespace BowSimulator.Composition
{
    /// <summary>입력·이동 영역 기동 검증 및 수동/자동 모드 선택 계약.</summary>
    public interface IInputStartupValidator
    {
        bool IsManual { get; }
        void ValidateRoles();
        void ApplyManualMode(Action enableManual);
    }
}

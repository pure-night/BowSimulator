using System;
using BowSimulator.Settings;

namespace BowSimulator.Composition
{
    /// <summary>저장 영역의 기동 전 설정 선택 계약.</summary>
    public interface ISaveStartupSelector
    {
        bool HasBoundPreferences { get; }
        RangePreferences BoundPreferences { get; }
        void ApplyPreStart(Action<RangePreferences> bindPreferences);
    }
}

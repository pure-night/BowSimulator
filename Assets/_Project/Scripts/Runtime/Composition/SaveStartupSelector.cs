using System;
using BowSimulator.Settings;
using VContainer;

namespace BowSimulator.Composition
{
    /// <summary>기동 전 보관된 RangePreferences를 스코프가 생성한 GameFlow에 1회 적용한다.</summary>
    public sealed class SaveStartupSelector : ISaveStartupSelector
    {
        public RangePreferences BoundPreferences { get; }
        public bool HasBoundPreferences => BoundPreferences != null;

        [Inject]
        public SaveStartupSelector(RangePreferences preferences)
        {
            BoundPreferences = preferences;
        }

        public void ApplyPreStart(Action<RangePreferences> bindPreferences)
        {
            if (bindPreferences == null) throw new ArgumentNullException(nameof(bindPreferences));
            if (BoundPreferences != null)
            {
                bindPreferences(BoundPreferences);
            }
        }
    }
}

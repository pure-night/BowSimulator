using System;
using BowSimulator.Settings;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Composition
{
    /// <summary>기동 전 설정 선택 모듈을 맵 스코프에 등록한다.</summary>
    public sealed class SaveInstaller : IInstaller
    {
        private readonly RangePreferences _preferences;

        public SaveInstaller(RangePreferences preferences)
        {
            _preferences = preferences;
        }

        public void Install(IContainerBuilder builder)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            if (builder.Exists(typeof(SaveStartupSelector), includeInterfaceTypes: true))
                throw new InvalidOperationException("Duplicate registration: SaveStartupSelector");

            builder.Register<SaveStartupSelector>(Lifetime.Singleton)
                .WithParameter("preferences", _preferences)
                .As<ISaveStartupSelector>()
                .AsSelf();
        }
    }
}

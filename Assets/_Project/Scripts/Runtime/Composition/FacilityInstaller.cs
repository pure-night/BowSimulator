using System;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Composition
{
    /// <summary>
    /// 시설 개장 전용 자식 스코프 등록 모듈(Lifetime.Scoped).
    /// 부모 Singleton을 자식에 중복 등록하지 않고, 비소유 자산 핸들만 연결한다.
    /// </summary>
    public sealed class FacilityInstaller : IInstaller
    {
        private readonly FacilityOpeningDescriptor _descriptor;
        private readonly FacilityNonOwningAssetsHandle _assets;

        public FacilityInstaller(FacilityOpeningDescriptor descriptor, FacilityNonOwningAssetsHandle assets = null)
        {
            _descriptor = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
            _assets = assets;
        }

        public void Install(IContainerBuilder builder)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            if (builder.Exists(typeof(FacilityOpeningDescriptor), includeInterfaceTypes: false, findParentScopes: false))
                throw new InvalidOperationException("Duplicate registration: FacilityOpeningDescriptor");
            if (builder.Exists(typeof(FacilityOpeningHandle), includeInterfaceTypes: true, findParentScopes: false))
                throw new InvalidOperationException("Duplicate registration: FacilityOpeningHandle");

            builder.RegisterInstance(_descriptor);
            if (_assets != null)
            {
                builder.RegisterInstance(_assets);
            }

            builder.Register<FacilityOpeningHandle>(Lifetime.Scoped)
                .As<IFacilityOpeningHandle>()
                .AsSelf();
        }
    }
}

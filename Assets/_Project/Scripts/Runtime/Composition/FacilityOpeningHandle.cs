using System;
using VContainer;

namespace BowSimulator.Composition
{
    /// <summary>
    /// 자식 FacilityLifetimeScope에 Lifetime.Scoped로 등록되는 개장 핸들.
    /// 생성자에서는 외부 등록을 수행하지 않고 Publish() 시점에만 부모 IMapSharedContext에 게시한다.
    /// </summary>
    public sealed class FacilityOpeningHandle : IFacilityOpeningHandle, IDisposable
    {
        private bool _isPublished;
        private bool _isClosed;

        public string OpeningId { get; }
        public string FacilityKey { get; }
        public int MapGeneration { get; }
        public bool IsPublished => _isPublished;
        public bool IsClosed => _isClosed;
        public int DisposeCount { get; private set; }
        public IMapSharedContext MapContext { get; }

        [Inject]
        public FacilityOpeningHandle(FacilityOpeningDescriptor descriptor, IMapSharedContext mapContext)
        {
            if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
            MapContext = mapContext ?? throw new ArgumentNullException(nameof(mapContext));
            if (descriptor.MapGeneration != mapContext.Generation)
                throw new InvalidOperationException("Facility generation mismatch");
            OpeningId = descriptor.OpeningId;
            FacilityKey = descriptor.FacilityKey;
            MapGeneration = descriptor.MapGeneration;
        }

        public void Publish()
        {
            if (_isClosed) throw new ObjectDisposedException(nameof(FacilityOpeningHandle));
            if (_isPublished) throw new InvalidOperationException("Facility already published: " + OpeningId);
            MapContext.RegisterOpening(OpeningId, FacilityKey);
            _isPublished = true;
        }

        public void Dispose()
        {
            if (_isClosed) return;
            _isClosed = true;
            DisposeCount++;
            if (_isPublished)
            {
                _isPublished = false;
                MapContext.UnregisterOpening(OpeningId);
            }
        }
    }
}

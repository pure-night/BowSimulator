using System;
using BowSimulator.Core;
using VContainer;

namespace BowSimulator.Composition
{
    /// <summary>
    /// 부모 MapLifetimeScope의 실제 등록 경로를 통해 GameFlow 1개만 생성·사전구성한다.
    /// 생성된 GameFlow 자체는 컨테이너 자동 폐기 대상이 아니며, 즉시 외부 세대 원장이 단독 소유한다 (§7.1).
    /// </summary>
    public sealed class MapGameFlowFactory : IMapGameFlowFactory
    {
        private readonly ISaveStartupSelector _saveSelector;
        private readonly MapPlayerReadinessValidator _playerValidator;
        private readonly MapWorldReadinessValidator _worldValidator;
        private readonly IMapSharedContext _sharedContext;
        private bool _hasCreatedFlow;

        public bool HasCreatedFlow => _hasCreatedFlow;
        public int CreatedCount { get; private set; }
        public int ValidationPassCount { get; private set; }

        [Inject]
        public MapGameFlowFactory(
            ISaveStartupSelector saveSelector,
            MapPlayerReadinessValidator playerValidator,
            MapWorldReadinessValidator worldValidator,
            IMapSharedContext sharedContext)
        {
            _saveSelector = saveSelector ?? throw new ArgumentNullException(nameof(saveSelector));
            _playerValidator = playerValidator ?? throw new ArgumentNullException(nameof(playerValidator));
            _worldValidator = worldValidator ?? throw new ArgumentNullException(nameof(worldValidator));
            _sharedContext = sharedContext ?? throw new ArgumentNullException(nameof(sharedContext));
        }

        internal GameFlow CreateSingleFlow()
        {
            if (_sharedContext.IsDisposed) throw new ObjectDisposedException(nameof(MapGameFlowFactory));
            if (_hasCreatedFlow) throw new InvalidOperationException("MapGameFlowFactory already created GameFlow");

            int checkedCount = _worldValidator.ValidateAll() + _playerValidator.ValidateAll();
            ValidationPassCount = checkedCount;

            _hasCreatedFlow = true;
            CreatedCount++;

            var flow = new GameFlow();
            _saveSelector.ApplyPreStart(flow.BindPreferences);
            _playerValidator.ApplyPreStart(flow.UseManualSimulation);
            return flow;
        }
    }
}

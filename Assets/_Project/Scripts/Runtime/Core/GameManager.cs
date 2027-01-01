using System;
using System.Threading;
using System.Threading.Tasks;
using BowSimulator.Composition;
using BowSimulator.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BowSimulator.Core
{
    public sealed class GameManager : RangeGame
    {
        private const string MapKey = "ForestRange";
        private const string InitialFacilityKey = "ForestRangeFacility";
        private const string MapScopeHostName = "MapScopeHost";
        private const string InitialFacilityHostName = "FacilityScopeHost_ForestRange";

        [SerializeField] private RangePrefabCatalog _catalog;
        [SerializeField] private RangeGameConfig _config;

        private IPrefabProvider _provider;
        private ScopeGenerationLedger _ledger;
        private SpawnManager _spawn;
        private bool _isStarted;
        private bool _isDisposed;
        private bool _hasFirstActivated;
        private bool _isManualLocked;

        public RangePrefabCatalog Catalog => _catalog;
        public RangeGameConfig Config => _config;
        public bool IsReady { get; private set; }

        /// <summary>종료 상태·오류·미결 읽기 전용 관찰 창구(원장 변경·단독 폐장 비노출).</summary>
        public ShutdownCompletionHandle ShutdownHandle => _ledger?.ShutdownHandle;

#if UNITY_INCLUDE_TESTS
        /// <summary>테스트 빌드 한정 외부 세대 원장 조회 창구.</summary>
        public ScopeGenerationLedger ActiveLedger => _ledger;
        public static Action<GameManager> D5BeforeUpdate { get; set; }
        public static Action<GameManager> D5AfterUpdate { get; set; }
#endif

        public void BindProvider(IPrefabProvider provider)
        {
            if (_isStarted || _isDisposed) throw new InvalidOperationException("Bind before Start");
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        private async void Start()
        {
            if (_isDisposed) return;
            _isStarted = true;

            RangePreferences boundPreferences = FreezePreStartOptions(out bool isManual);
            _isManualLocked = isManual;

            bool isPendingPrepareActive = false;
            GameFlow ownedFlow = null;
            SpawnManager ownedSpawn = null;
            try
            {
                _ledger = new ScopeGenerationLedger(MapKey);
                _ledger.RegisterBeforeT0Hook(_ => HandleBeforeT0(ownedFlow, ownedSpawn));

                var loadingCts = new CancellationTokenSource();
                CancellationToken loadingToken = _ledger.RegisterCancellationSource(loadingCts);

                IPrefabProvider provider = _provider ?? new CatalogPrefabProvider(_catalog, _config);

                long prepareStart = ScopeLifecycleTelemetry.CaptureTimestamp();
                long prepareBytes = ScopeLifecycleTelemetry.CaptureAllocatedBytes();
                ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.PrepareStart, _ledger.Generation, MapKey);

                _ledger.BeginPendingPrepare();
                isPendingPrepareActive = true;

                PrefabLease lease = await provider.PrepareAsync(loadingToken);
                if (_isDisposed || _ledger.IsClosingOrClosed)
                {
                    if (lease != null)
                    {
                        _ledger.ReturnLateLease("MapLease", lease);
                    }
                    else
                    {
                        ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.PrepareCanceled, _ledger.Generation, MapKey);
                    }
                    return;
                }

                if (lease == null) throw new InvalidOperationException("PrefabLease");
                _ledger.TrackAcquiredLease("MapLease", isChildLease: false, lease);

                isPendingPrepareActive = false;
                _ledger.EndPendingPrepare();
                ScopeLifecycleTelemetry.Emit(
                    ScopeLifecycleEventKind.PrepareComplete,
                    _ledger.Generation,
                    MapKey,
                    prepareStart,
                    prepareBytes);

                // 1. 부모 MapLifetimeScope 수동 Build (7개 생산 등록 모듈 설치)
                var startupOptions = new MapStartupOptions(_ledger.Generation, isManual, MapKey);
                var mapInstallers = ProductionInstallerFactory.CreateMapInstallers(
                    startupOptions,
                    lease.Catalog,
                    lease.Config,
                    boundPreferences);
                TrackedScopeEntry mapEntry = MapScopeLoader.BuildMapScope(
                    _ledger,
                    transform,
                    MapScopeHostName,
                    mapInstallers);

                // 2. §2.6 기동 계약 3번·§7.1: 스코프가 관리하는 MapGameFlowFactory로 실제 GameFlow 1개를 생성하고
                //    모든 등록 모듈의 역할 검증·사전 설정을 수행한 즉시 외부 원장 단독 소유로 등록한다.
                ownedFlow = MapScopeLoader.CreateSingleExternalGameFlow(mapEntry);
                GameFlow flowForExternalUnit = ownedFlow;
                _ledger.RegisterExternalOwnershipUnit(isWholeHierarchyDestroying =>
                {
                    SpawnManager spawnToDispose = ownedSpawn;
                    ownedSpawn = null;
                    _spawn = null;
                    try
                    {
                        flowForExternalUnit.Dispose((step, err) => _ledger.RecordFault("GameFlow", step, err));
                    }
                    finally
                    {
                        spawnToDispose?.Dispose(isWholeHierarchyDestroying);
                    }
                });

                // 3. 환경 생성·런타임 루트 및 소유 컴포넌트 원장 등록 및 월드/표면 초기화
                ScopeGenerationLedger ledgerForSpawn = _ledger;
                ownedSpawn = new SpawnManager(
                    gameObject,
                    lease,
                    component => ledgerForSpawn.TrackRuntimeComponent(component),
                    target =>
                    {
                        if (target is Transform root)
                            ledgerForSpawn.MarkRuntimeRootDestroyRequested(root);
                        else if (target is Component component)
                            ledgerForSpawn.MarkRuntimeComponentDestroyRequested(component);
                    });
                _spawn = ownedSpawn;
                _ledger.TrackOwnedRuntimeRoot(ownedSpawn.Root);
                ownedSpawn.SpawnEnvironment(lease.Config.Environment);
                ownedFlow.Initialize(ownedSpawn);

                // 4. 초기 시설 A 자식 스코프 수동 Build 및 검증·게시 (비소유 핸들만 연결, 단위 1에서는 부분 폐장 미노출)
                string openingId = $"{InitialFacilityKey}#{_ledger.Generation}";
                var facilityDescriptor = new FacilityOpeningDescriptor(InitialFacilityKey, openingId, _ledger.Generation);
                var facilityAssets = new FacilityNonOwningAssetsHandle(ownedSpawn.Range, ownedFlow.LiveScore);
                var facilityInstallers = ProductionInstallerFactory.CreateFacilityInstallers(
                    facilityDescriptor,
                    facilityAssets);

                TrackedScopeEntry facilityEntry = MapScopeLoader.OpenAndPublishFacilityScope(
                    _ledger,
                    transform,
                    InitialFacilityHostName,
                    facilityInstallers);

                // 5. 초기 A 검증 완료 및 최종 물리 동기화 후에만 외부 공개
                Physics.SyncTransforms();

                if (_isDisposed || _ledger.IsClosingOrClosed) return;

                PublishLiveGame(ownedFlow);
                SceneManager.activeSceneChanged += HandleActivation;
                HandleActivation(default, SceneManager.GetActiveScene());

                if (!_isDisposed && !_ledger.IsClosingOrClosed)
                {
                    IsReady = true;
                    ScopeLifecycleTelemetry.EmitPublished(
                        _ledger.Generation,
                        this,
                        ownedFlow.LiveScore,
                        mapEntry.Scope,
                        facilityEntry.Scope);
                }
            }
            catch (OperationCanceledException) when (_isDisposed || (_ledger != null && _ledger.IsClosingOrClosed))
            {
                if (_ledger != null)
                {
                    ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.PrepareCanceled, _ledger.Generation, MapKey);
                }
            }
            catch (Exception error)
            {
                Fail(error);
            }
            finally
            {
                if (isPendingPrepareActive && _ledger != null)
                {
                    _ledger.EndPendingPrepare();
                }
            }
        }

        private void HandleBeforeT0(GameFlow ownedFlow, SpawnManager ownedSpawn)
        {
            _isDisposed = true;
            IsReady = false;
            SceneManager.activeSceneChanged -= HandleActivation;
            ClearLiveGameOnShutdown();
            _provider = null;
            try
            {
                ownedFlow?.StopScoreForShutdown();
            }
            finally
            {
                ownedSpawn?.SetOutput(false, _isManualLocked);
            }
        }

        private void HandleActivation(Scene previous, Scene next)
        {
            if (_isDisposed || _game == null || _spawn == null) return;
            try
            {
                bool isActive = next == gameObject.scene;
                _spawn.SetOutput(isActive, _game.IsManual);
                _game.SetOutput(_spawn, isActive);
                if (isActive && !_hasFirstActivated)
                {
                    _hasFirstActivated = true;
                    if (_ledger != null)
                    {
                        ScopeLifecycleTelemetry.EmitFirstActivation(_ledger.Generation, _game.IsManual);
                    }
                }
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        private void Fail(Exception error)
        {
            DisposeInternal(isWholeHierarchyDestroying: false, isApplicationQuitting: false);
            Debug.LogError("ForestRange initialization: " + error, this);
        }

        private void Update()
        {
#if UNITY_INCLUDE_TESTS
            D5BeforeUpdate?.Invoke(this);
#endif
            if (IsReady && _game != null) _game.Tick(Time.unscaledDeltaTime);
#if UNITY_INCLUDE_TESTS
            D5AfterUpdate?.Invoke(this);
#endif
        }

        private void OnApplicationPause(bool isPaused) => _game?.SetPaused(isPaused);

        private void OnApplicationQuit() =>
            DisposeInternal(isWholeHierarchyDestroying: false, isApplicationQuitting: true);

        private void OnDestroy() =>
            DisposeInternal(isWholeHierarchyDestroying: true, isApplicationQuitting: false);

        public override void Dispose()
        {
            DisposeInternal(isWholeHierarchyDestroying: false, isApplicationQuitting: false);
        }

        /// <summary>Dispose와 동일한 T0/T1 완료 핸들을 공유해 비동기 종료 완료를 관찰한다.</summary>
        public Task<ScopeTeardownState> CloseAsync()
        {
            ShutdownCompletionHandle handle = DisposeInternal(isWholeHierarchyDestroying: false, isApplicationQuitting: false);
            return handle != null ? handle.CompletionTask : Task.FromResult(ScopeTeardownState.Completed);
        }

        private ShutdownCompletionHandle DisposeInternal(bool isWholeHierarchyDestroying, bool isApplicationQuitting)
        {
            _isDisposed = true;
            IsReady = false;

            if (_ledger != null)
            {
                // 재진입 호출 시에도 세대 소유 _spawn을 지우지 않고 동일 완료 핸들만 공유한다.
                return _ledger.ExecuteT0(isWholeHierarchyDestroying, isApplicationQuitting);
            }

            SceneManager.activeSceneChanged -= HandleActivation;
            ClearLiveGameOnShutdown();
            _provider = null;
            return null;
        }
    }
}

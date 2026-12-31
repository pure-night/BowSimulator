using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BowSimulator.Core
{
    public sealed class GameManager : RangeGame
    {
        [SerializeField] private RangePrefabCatalog _catalog;
        [SerializeField] private RangeGameConfig _config;

        private readonly CancellationTokenSource _loading = new CancellationTokenSource();
        private IPrefabProvider _provider;
        private PrefabLease _lease;
        private SpawnManager _spawn;
        private bool _isStarted;
        private bool _isDisposed;

        public RangePrefabCatalog Catalog => _catalog;
        public RangeGameConfig Config => _config;
        public bool IsReady { get; private set; }

#if UNITY_INCLUDE_TESTS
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
            try
            {
                var provider = _provider ?? new CatalogPrefabProvider(_catalog, _config);
                var lease = await provider.PrepareAsync(_loading.Token);
                if (_isDisposed)
                {
                    lease?.Dispose();
                    return;
                }

                _lease = lease ?? throw new InvalidOperationException("PrefabLease");
                _spawn = new SpawnManager(gameObject, lease);
                _spawn.SpawnEnvironment(lease.Config.Environment);
                _game.Initialize(_spawn);
                SceneManager.activeSceneChanged += HandleActivation;
                HandleActivation(default, SceneManager.GetActiveScene());
                IsReady = !_isDisposed;
            }
            catch (OperationCanceledException) when (_isDisposed) { }
            catch (Exception error) { Fail(error); }
        }

        private void HandleActivation(Scene previous, Scene next)
        {
            if (_isDisposed) return;
            try
            {
                bool isActive = next == gameObject.scene;
                _spawn.SetOutput(isActive, _game.IsManual);
                _game.SetOutput(_spawn, isActive);
            }
            catch (Exception error) { Fail(error); }
        }

        private void Fail(Exception error)
        {
            Dispose();
            Debug.LogError("ForestRange initialization: " + error, this);
        }

        private void Update()
        {
#if UNITY_INCLUDE_TESTS
            D5BeforeUpdate?.Invoke(this);
#endif
            if (IsReady) _game.Tick(Time.unscaledDeltaTime);
#if UNITY_INCLUDE_TESTS
            D5AfterUpdate?.Invoke(this);
#endif
        }

        private void OnApplicationPause(bool isPaused) => _game.SetPaused(isPaused);
        private void OnApplicationQuit() => _game.Save();
        private void OnDestroy() => Dispose();

        public override void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            IsReady = false;
            SceneManager.activeSceneChanged -= HandleActivation;
            _spawn?.SetOutput(false, _game.IsManual);
            try
            {
                try { _loading.Cancel(); }
                finally { _game.Dispose(); }
            }
            finally
            {
                _loading.Dispose();
                _spawn?.Dispose();
                ReleaseAfterDestruction(_spawn?.Root, _lease);
                _lease = null;
                _spawn = null;
                _provider = null;
            }
        }

        private static async void ReleaseAfterDestruction(Transform root, PrefabLease lease)
        {
            if (lease == null) return;
            while (root && Application.isPlaying) await Task.Yield();
            lease.Dispose();
        }
    }
}

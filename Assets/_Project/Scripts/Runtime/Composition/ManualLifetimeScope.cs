using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace BowSimulator.Composition
{
    /// <summary>
    /// 수동 Build 전용 LifetimeScope 호스트 컴포넌트.
    /// Awake 자동 빌드를 차단하고, DI 부모를 명시적으로만 연결하며,
    /// 정상 Dispose와 엔진 강제 언로드(OnDestroy)를 외부 원장의 공통 중지 경계로 단일화한다.
    /// </summary>
    public sealed class ManualLifetimeScope : LifetimeScope
    {
        private readonly List<IInstaller> _installers = new List<IInstaller>(8);
        private LifetimeScope _explicitParent;
        private Action<ManualLifetimeScope> _onEngineDestroy;
        private bool _isConfigured;
        private bool _hasDisposedCore;
        private bool _isManualDisposing;
        private bool _isEngineDestroying;
        private int _generation;
        private string _scopeKey = string.Empty;

        public bool IsBuilt => Container != null;
        public bool IsDisposed => _hasDisposedCore;
        public bool IsEngineDestroying => _isEngineDestroying;
        public int Generation => _generation;
        public string ScopeKey => _scopeKey;

        public ManualLifetimeScope()
        {
            autoRun = false;
        }

        /// <summary>호스트 생성·원장 등록 이후 Build 호출 전에만 메타·부모·모듈을 연결한다.</summary>
        public void PrepareManualBuild(
            int generation,
            string scopeKey,
            LifetimeScope explicitParent,
            Action<ManualLifetimeScope> onEngineDestroy)
        {
            if (_isConfigured || IsBuilt || _hasDisposedCore)
                throw new InvalidOperationException("ManualLifetimeScope already prepared or closed");
            if (generation <= 0) throw new ArgumentOutOfRangeException(nameof(generation));
            autoRun = false;
            _generation = generation;
            _scopeKey = scopeKey ?? string.Empty;
            _explicitParent = explicitParent;
            parentReference.Object = explicitParent;
            _onEngineDestroy = onEngineDestroy;
            _isConfigured = true;
        }

        public void SetInstallers(IReadOnlyList<IInstaller> installers)
        {
            if (IsBuilt || _hasDisposedCore)
                throw new InvalidOperationException("Cannot modify installers after Build or Dispose");
            _installers.Clear();
            if (installers == null) return;
            for (int i = 0; i < installers.Count; i++)
            {
                IInstaller installer = installers[i];
                if (installer == null) throw new ArgumentNullException(nameof(installers), "Null installer at index " + i);
                _installers.Add(installer);
            }
        }

        /// <summary>Awake에서 자동 Build를 절대 실행하지 않는다 (§7.2).</summary>
        protected override void Awake()
        {
            autoRun = false;
        }

        protected override LifetimeScope FindParent()
        {
            return _explicitParent;
        }

        protected override void Configure(IContainerBuilder builder)
        {
            long registerStart = ScopeLifecycleTelemetry.CaptureTimestamp();
            long registerBytes = ScopeLifecycleTelemetry.CaptureAllocatedBytes();
            ScopeLifecycleTelemetry.Emit(ScopeLifecycleEventKind.RegisterStart, _generation, _scopeKey);

            int beforeCount = builder.Count;
            for (int i = 0; i < _installers.Count; i++)
            {
                _installers[i].Install(builder);
            }

            int addedCount = builder.Count - beforeCount;
            ScopeLifecycleTelemetry.EmitInstallRegistered(_generation, _scopeKey, addedCount);
            ScopeLifecycleTelemetry.Emit(
                ScopeLifecycleEventKind.RegisterComplete,
                _generation,
                _scopeKey,
                registerStart,
                registerBytes);
        }

        /// <summary>정상 경로: LifetimeScope.Dispose가 DisposeCore와 자기 호스트 파괴를 단 1회 담당한다 (§7.2.4).</summary>
        public void DisposeScopeAndDestroyHost()
        {
            if (_hasDisposedCore) return;
            _hasDisposedCore = true;
            _isManualDisposing = true;
            _onEngineDestroy = null;
            try
            {
                Dispose();
            }
            finally
            {
                _isManualDisposing = false;
            }
        }

        /// <summary>강제 언로드 경로: 이미 파괴 중인 호스트에 Destroy를 재요청하지 않고 DisposeCore만 1회 실행한다.</summary>
        public void DisposeScopeOnly()
        {
            if (_hasDisposedCore) return;
            _hasDisposedCore = true;
            _onEngineDestroy = null;
            DisposeCore();
        }

        protected override void OnDestroy()
        {
            if (_isManualDisposing) return;

            _isEngineDestroying = true;
            Action<ManualLifetimeScope> callback = _onEngineDestroy;
            _onEngineDestroy = null;

            try
            {
                callback?.Invoke(this);
            }
            finally
            {
                if (!_hasDisposedCore)
                {
                    _hasDisposedCore = true;
                    DisposeCore();
                }
            }
        }
    }
}

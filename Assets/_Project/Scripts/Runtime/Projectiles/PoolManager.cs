using System;
using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.RangeArt;
using UnityEngine;

namespace BowSimulator.Projectiles
{
    /// <summary>복제본의 수명만 관리한다. 현장 수량과 제거 순서는 FieldArrowManager가 판정한다.</summary>
    internal sealed class PoolManager : IPoolManager
    {
        private readonly List<RangeArrowInstance> _all = new List<RangeArrowInstance>();
        private readonly Stack<RangeArrowInstance> _available = new Stack<RangeArrowInstance>();
        private readonly Transform _root;
        private readonly Transform _viewer;
        private readonly Material _line;
        private readonly Transform _staging;
        private readonly RangeArrowTemplate _template;
        private readonly UnityPhysicsSegmentCaster _caster;
        private readonly ArrowFlightConfig _flight;
        private readonly bool _isManual;
        private readonly Action<RangeArrowInstance, ArrowImpactInfo> _onImpact;
        private bool _isShutdownBlocked;
        private bool _isDisposed;

        public int AvailableCount => _isShutdownBlocked ? 0 : _available.Count;
        public int TotalCount => _isShutdownBlocked ? 0 : _all.Count;
        public bool IsShutdownBlocked => _isShutdownBlocked;

        public PoolManager(Transform parent, RangeArrowTemplate template, ArrowVisual legacyVisual,
            UnityPhysicsSegmentCaster caster, ArrowFlightConfig flight, bool isManual,
            Action<RangeArrowInstance, ArrowImpactInfo> onImpact, Transform viewer, Material line)
        {
            _line = line;
            _viewer = viewer;
            _caster = caster;
            _flight = flight;
            _isManual = isManual;
            _onImpact = onImpact;
            _root = new GameObject("ArrowPool").transform;
            _root.SetParent(parent, false);
            _staging = new GameObject("ArrowTemplates").transform;
            _staging.gameObject.SetActive(false);
            _staging.SetParent(_root, false);
            _template = template ? template : RangeArrowTemplate.PrepareVisual(legacyVisual, _staging);
            _template.Validate();
        }

        public void Prewarm(int count)
        {
            if (_isDisposed || _isShutdownBlocked) throw new ObjectDisposedException(nameof(PoolManager));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            while (_all.Count < count) _available.Push(Create());
        }

        public RangeArrowInstance Rent()
        {
            if (_isDisposed || _isShutdownBlocked) throw new ObjectDisposedException(nameof(PoolManager));
            var arrow = _available.Count > 0 ? _available.Pop() : Create();
            arrow.ActivateForUse();
            return arrow;
        }

        public void Return(RangeArrowInstance arrow)
        {
            if (_isDisposed || _isShutdownBlocked || arrow == null || !arrow.IsInUse) return;
            arrow.ReleaseToPool();
            _available.Push(arrow);
        }

        /// <summary>
        /// T0 종료 차단: 보관 중인 모든 화살 인스턴스의 실행·물리·잔상·무시 등록을 정지하고 풀 대여·반환을 차단한다(파괴는 Dispose 단일 소유).
        /// </summary>
        internal void StopForShutdown()
        {
            if (_isShutdownBlocked) return;
            _isShutdownBlocked = true;
            for (int i = 0; i < _all.Count; i++)
            {
                _all[i].StopForShutdown();
            }

            _available.Clear();
            if (_root && _root.gameObject.activeSelf)
            {
                _root.gameObject.SetActive(false);
            }
        }

        private RangeArrowInstance Create()
        {
            // 활성 원본도 Awake 전에 참조를 주입할 수 있도록 꺼진 부모 아래 복제한다.
            var arrow = new RangeArrowInstance(_template, _caster, _staging, _flight,
                _isManual, _all.Count + 1, _onImpact, _line);
            if (arrow.Visual) arrow.Visual.SetViewer(_viewer);
            arrow.VisualRoot.SetParent(_root, false);
            _all.Add(arrow);
            return arrow;
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            StopForShutdown();
            foreach (var arrow in _all) arrow.DestroyInstance();
            _all.Clear();
            _available.Clear();
            if (_root)
            {
                if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_root.gameObject);
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 씬의 Collider에 화살 충돌 재질과 두께 정보를 연결하는 표지 컴포넌트 (§3.10.5, §4.4).
    /// 활성화 시 <see cref="ArrowSurfaceRegistry"/>에 등록되어 비행 중 GetComponent 호출 없이 조회된다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArrowSurfaceCollider : MonoBehaviour
    {
        [Tooltip("이 표면에 적용할 재질 ScriptableObject. 비어 있으면 설정 기본값(돌·금속)을 사용한다.")]
        [SerializeField] private ArrowSurfaceMaterialData _materialData;

        [Tooltip("true이면 재질 기본 두께 대신 아래 두께(m)를 관통 계산에 사용한다.")]
        [SerializeField] private bool _overrideThickness = false;

        [Min(0.001f)]
        [SerializeField] private float _thicknessMeters = 0.01f;

        [Tooltip("특정 Collider 하나만 표지할 때 지정. 비워 두면 이 오브젝트(또는 자식)의 모든 Collider를 등록한다.")]
        [SerializeField] private Collider _targetCollider;

        [Tooltip("Target Collider가 비어 있을 때 자식 오브젝트의 Collider까지 함께 표지할지 여부.")]
        [SerializeField] private bool _includeChildColliders = true;

        private ArrowSurfaceRegistry _registry;
        private readonly List<Collider> _registeredColliders = new List<Collider>(4);

        public ArrowSurfaceMaterialData MaterialData => _materialData;
        public bool IsThicknessOverridden => _overrideThickness;

        public ArrowSurfaceMaterialSpec GetMaterialSpec(ArrowSurfaceMaterialSpec fallbackSpec)
        {
            return _materialData != null ? _materialData.ToSpec() : fallbackSpec;
        }

        public float GetEffectiveThicknessMeters(ArrowSurfaceMaterialSpec resolvedSpec)
        {
            return _overrideThickness
                ? Mathf.Max(0.001f, _thicknessMeters)
                : resolvedSpec.DefaultThicknessMeters;
        }

        /// <summary>
        /// 런타임 또는 테스트에서 재질과 두께를 설정하고 Collider 등록을 즉시 갱신한다.
        /// </summary>
        public void Initialize(
            ArrowSurfaceRegistry registry,
            ArrowSurfaceMaterialData materialData,
            bool overrideThickness = false,
            float thicknessMeters = 0.01f,
            Collider targetCollider = null,
            bool? includeChildColliders = null)
        {
            Unbind();
            _registry = registry ?? throw new System.ArgumentNullException(nameof(registry));
            _materialData = materialData;
            _overrideThickness = overrideThickness;
            _thicknessMeters = Mathf.Max(0.001f, thicknessMeters);
            _targetCollider = targetCollider;
            if (includeChildColliders.HasValue) _includeChildColliders = includeChildColliders.Value;

            if (isActiveAndEnabled)
            {
                RefreshColliderRegistration();
            }
        }

        /// <summary>
        /// 동적으로 Collider가 추가·변경된 뒤 레지스트리 등록을 다시 맞춘다.
        /// </summary>
        public void RefreshColliderRegistration()
        {
            if (_registry == null || !isActiveAndEnabled) return;
            UnregisterAll();

            if (_targetCollider != null)
            {
                _registeredColliders.Add(_targetCollider);
                _registry.RegisterSurface(_targetCollider, this);
                return;
            }

            if (_includeChildColliders)
            {
                GetComponentsInChildren(true, _registeredColliders);
            }
            else
            {
                GetComponents(_registeredColliders);
            }

            for (int i = 0; i < _registeredColliders.Count; i++)
            {
                _registry.RegisterSurface(_registeredColliders[i], this);
            }
        }

        public void Unbind()
        {
            UnregisterAll();
            _registry = null;
        }

        private void OnEnable()
        {
            RefreshColliderRegistration();
        }

        private void OnDisable()
        {
            UnregisterAll();
        }

        private void OnDestroy()
        {
            UnregisterAll();
        }

        private void OnTransformChildrenChanged()
        {
            if (isActiveAndEnabled && _targetCollider == null && _includeChildColliders)
            {
                RefreshColliderRegistration();
            }
        }

        private void UnregisterAll()
        {
            if (_registry != null)
            {
                for (int i = 0; i < _registeredColliders.Count; i++)
                {
                    _registry.UnregisterSurface(_registeredColliders[i], this);
                }
            }

            _registeredColliders.Clear();
        }
    }
}

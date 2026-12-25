using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 충돌 재질별 튜닝 데이터를 보관하는 ScriptableObject (§3.10.5, §4.4).
    /// </summary>
    [CreateAssetMenu(
        fileName = "ArrowSurfaceMaterial",
        menuName = "BowSimulator/Flight/Arrow Surface Material",
        order = 1)]
    public sealed class ArrowSurfaceMaterialData : ScriptableObject
    {
        [Header("재질 분류")]
        [SerializeField] private ArrowSurfaceKind _surfaceKind = ArrowSurfaceKind.StoneMetal;

        [Header("1. 떨어짐 경계 (E < 값)")]
        [Min(0f)]
        [SerializeField] private float _dropEnergyThresholdJoules = 3.0f;

        [Header("2. 튕김 경계 (θ > 값 또는 항상)")]
        [SerializeField] private bool _alwaysRicochet = true;

        [Range(0f, 90f)]
        [SerializeField] private float _ricochetAngleThresholdDegrees = 0.0f;

        [Header("3. 관통 설정 (E >= W + 여유)")]
        [SerializeField] private bool _canPenetrate = false;

        [Min(0.001f)]
        [SerializeField] private float _defaultThicknessMeters = 0.80f;

        [Min(0f)]
        [SerializeField] private float _penetrationCostJoulesPerCm = 0.0f;

        [Min(0f)]
        [SerializeField] private float _penetrationExtraMarginJoules = 0.0f;

        [Header("4. 박힘 깊이 설정")]
        [Min(0f)]
        [SerializeField] private float _embedDepthCmPerJoule = 0.0f;

        [SerializeField] private bool _useCosineForEmbedDepth = true;

        [Min(0f)]
        [SerializeField] private float _minEmbedDepthCm = 0.0f;

        [Min(0f)]
        [SerializeField] private float _maxEmbedDepthCm = 0.0f;

        [Header("튕김 잔여 속도 배율")]
        [Range(0f, 1f)]
        [SerializeField] private float _tangentialRestitution = 0.70f;

        [Range(0f, 1f)]
        [SerializeField] private float _normalRestitution = 0.35f;

        public ArrowSurfaceKind SurfaceKind => _surfaceKind;
        public float DropEnergyThresholdJoules => _dropEnergyThresholdJoules;
        public bool AlwaysRicochet => _alwaysRicochet;
        public float RicochetAngleThresholdDegrees => _ricochetAngleThresholdDegrees;
        public bool CanPenetrate => _canPenetrate;
        public float DefaultThicknessMeters => _defaultThicknessMeters;
        public float PenetrationCostJoulesPerCm => _penetrationCostJoulesPerCm;
        public float PenetrationExtraMarginJoules => _penetrationExtraMarginJoules;
        public float EmbedDepthCmPerJoule => _embedDepthCmPerJoule;
        public bool UseCosineForEmbedDepth => _useCosineForEmbedDepth;
        public float MinEmbedDepthCm => _minEmbedDepthCm;
        public float MaxEmbedDepthCm => _maxEmbedDepthCm;
        public float TangentialRestitution => _tangentialRestitution;
        public float NormalRestitution => _normalRestitution;

        public ArrowSurfaceMaterialSpec ToSpec()
        {
            return new ArrowSurfaceMaterialSpec(
                _surfaceKind,
                _dropEnergyThresholdJoules,
                _alwaysRicochet,
                _ricochetAngleThresholdDegrees,
                _canPenetrate,
                _defaultThicknessMeters,
                _penetrationCostJoulesPerCm,
                _penetrationExtraMarginJoules,
                _embedDepthCmPerJoule,
                _useCosineForEmbedDepth,
                _minEmbedDepthCm,
                _maxEmbedDepthCm,
                _tangentialRestitution,
                _normalRestitution);
        }

        /// <summary>
        /// 지정된 재질 스펙을 현재 ScriptableObject 인스턴스에 적용한다.
        /// </summary>
        public void ApplySpec(ArrowSurfaceMaterialSpec spec)
        {
            _surfaceKind = spec.SurfaceKind;
            _dropEnergyThresholdJoules = spec.DropEnergyThresholdJoules;
            _alwaysRicochet = spec.AlwaysRicochet;
            _ricochetAngleThresholdDegrees = spec.RicochetAngleThresholdDegrees;
            _canPenetrate = spec.CanPenetrate;
            _defaultThicknessMeters = spec.DefaultThicknessMeters;
            _penetrationCostJoulesPerCm = spec.PenetrationCostJoulesPerCm;
            _penetrationExtraMarginJoules = spec.PenetrationExtraMarginJoules;
            _embedDepthCmPerJoule = spec.EmbedDepthCmPerJoule;
            _useCosineForEmbedDepth = spec.UseCosineForEmbedDepth;
            _minEmbedDepthCm = spec.MinEmbedDepthCm;
            _maxEmbedDepthCm = spec.MaxEmbedDepthCm;
            _tangentialRestitution = spec.TangentialRestitution;
            _normalRestitution = spec.NormalRestitution;
        }

        /// <summary>
        /// 확정 명세 §4.4 프리셋 값으로 런타임·테스트용 ScriptableObject 인스턴스를 생성한다.
        /// </summary>
        public static ArrowSurfaceMaterialData CreatePreset(ArrowSurfaceKind kind)
        {
            ArrowSurfaceMaterialData asset = CreateInstance<ArrowSurfaceMaterialData>();
            asset.name = $"ArrowSurfaceMaterial_{kind}";
            asset.ApplySpec(ArrowSurfaceMaterialSpec.CreatePreset(kind));
            return asset;
        }

        private void OnValidate()
        {
            _dropEnergyThresholdJoules = Mathf.Max(0f, _dropEnergyThresholdJoules);
            _ricochetAngleThresholdDegrees = Mathf.Clamp(_ricochetAngleThresholdDegrees, 0f, 90f);
            _defaultThicknessMeters = Mathf.Max(0.001f, _defaultThicknessMeters);
            _penetrationCostJoulesPerCm = Mathf.Max(0f, _penetrationCostJoulesPerCm);
            _penetrationExtraMarginJoules = Mathf.Max(0f, _penetrationExtraMarginJoules);
            _embedDepthCmPerJoule = Mathf.Max(0f, _embedDepthCmPerJoule);
            _minEmbedDepthCm = Mathf.Max(0f, _minEmbedDepthCm);
            _maxEmbedDepthCm = Mathf.Max(_minEmbedDepthCm, _maxEmbedDepthCm);
            _tangentialRestitution = Mathf.Clamp01(_tangentialRestitution);
            _normalRestitution = Mathf.Clamp01(_normalRestitution);
        }
    }
}

using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 화살 비행과 충돌 튜닝 값을 보관하는 ScriptableObject (§4.1~§4.4, §5.1).
    /// 고정 상수(중력 9.81, 5ms 간격, 4회 한계 등)는 <see cref="ArrowBallisticsConstants"/>를 따른다.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ArrowFlightConfig",
        menuName = "BowSimulator/Flight/Arrow Flight Config",
        order = 0)]
    public sealed class ArrowFlightConfig : ScriptableObject
    {
        [Header("공기 저항 및 비행 시간 (튜닝)")]
        [Range(ArrowBallisticsConstants.MinDragCoefficientKgPerMeter, ArrowBallisticsConstants.MaxDragCoefficientKgPerMeter)]
        [SerializeField] private float _dragCoefficientKgPerMeter = ArrowBallisticsConstants.DefaultDragCoefficientKgPerMeter;

        [Min(0.5f)]
        [SerializeField] private float _maxFlightTimeSeconds = ArrowBallisticsConstants.DefaultMaxFlightTimeSeconds;

        [Min(0.1f)]
        [SerializeField] private float _maxPredictionTimeSeconds = ArrowBallisticsConstants.DefaultMaxPredictionTimeSeconds;

        [Header("충돌 · 튕김 · 낙하 설정")]
        [Min(0f)]
        [SerializeField] private float _minRicochetEnergyJoules = ArrowBallisticsConstants.DefaultMinRicochetEnergyJoules;

        [Min(0f)]
        [SerializeField] private float _dropOutwardSpeedMetersPerSecond = ArrowBallisticsConstants.DefaultDropOutwardSpeedMetersPerSecond;

        [SerializeField] private LayerMask _collisionLayerMask = ~0;

        [Tooltip("재질 표지가 없는 Collider에 적용할 기본 재질. 비워 두면 돌·금속(§4.4) 시작값을 사용한다.")]
        [SerializeField] private ArrowSurfaceMaterialData _defaultSurfaceMaterial;

        [Header("사격장 구역 경계 (§5.1)")]
        [SerializeField] private bool _useRangeBounds = true;

        [SerializeField] private Vector3 _rangeBoundsMin = new Vector3(-18f, -2f, -10f);

        [SerializeField] private Vector3 _rangeBoundsMax = new Vector3(16f, 80f, 62f);

        public float DragCoefficientKgPerMeter => _dragCoefficientKgPerMeter;
        public float MaxFlightTimeSeconds => _maxFlightTimeSeconds;
        public float MaxPredictionTimeSeconds => _maxPredictionTimeSeconds;
        public float MinRicochetEnergyJoules => _minRicochetEnergyJoules;
        public float DropOutwardSpeedMetersPerSecond => _dropOutwardSpeedMetersPerSecond;
        public LayerMask CollisionLayerMask => _collisionLayerMask;
        public ArrowSurfaceMaterialData DefaultSurfaceMaterial => _defaultSurfaceMaterial;
        public bool UseRangeBounds => _useRangeBounds;
        public Vector3 RangeBoundsMin => _rangeBoundsMin;
        public Vector3 RangeBoundsMax => _rangeBoundsMax;

        /// <summary>
        /// 재질 미지정 물체에 적용할 기본 재질 스펙을 반환한다 (기본: 돌·금속).
        /// </summary>
        public ArrowSurfaceMaterialSpec ResolveDefaultMaterialSpec()
        {
            return _defaultSurfaceMaterial != null
                ? _defaultSurfaceMaterial.ToSpec()
                : ArrowSurfaceMaterialSpec.CreatePreset(ArrowSurfaceKind.StoneMetal);
        }

        /// <summary>
        /// 런타임 또는 테스트에서 설정 값을 직접 주입한다.
        /// </summary>
        public void Configure(
            float dragCoefficientKgPerMeter = ArrowBallisticsConstants.DefaultDragCoefficientKgPerMeter,
            float maxFlightTimeSeconds = ArrowBallisticsConstants.DefaultMaxFlightTimeSeconds,
            float maxPredictionTimeSeconds = ArrowBallisticsConstants.DefaultMaxPredictionTimeSeconds,
            float minRicochetEnergyJoules = ArrowBallisticsConstants.DefaultMinRicochetEnergyJoules,
            float dropOutwardSpeedMetersPerSecond = ArrowBallisticsConstants.DefaultDropOutwardSpeedMetersPerSecond,
            int collisionLayerMask = ~0,
            bool useRangeBounds = true,
            Vector3? rangeBoundsMin = null,
            Vector3? rangeBoundsMax = null,
            ArrowSurfaceMaterialData defaultSurfaceMaterial = null)
        {
            _dragCoefficientKgPerMeter = Mathf.Clamp(
                dragCoefficientKgPerMeter,
                ArrowBallisticsConstants.MinDragCoefficientKgPerMeter,
                ArrowBallisticsConstants.MaxDragCoefficientKgPerMeter);
            _maxFlightTimeSeconds = Mathf.Max(0.5f, maxFlightTimeSeconds);
            _maxPredictionTimeSeconds = Mathf.Max(0.1f, maxPredictionTimeSeconds);
            _minRicochetEnergyJoules = Mathf.Max(0f, minRicochetEnergyJoules);
            _dropOutwardSpeedMetersPerSecond = Mathf.Max(0f, dropOutwardSpeedMetersPerSecond);
            _collisionLayerMask = collisionLayerMask;
            _useRangeBounds = useRangeBounds;
            _rangeBoundsMin = rangeBoundsMin ?? ArrowBallisticsConstants.DefaultRangeBoundsMin;
            _rangeBoundsMax = rangeBoundsMax ?? ArrowBallisticsConstants.DefaultRangeBoundsMax;
            _defaultSurfaceMaterial = defaultSurfaceMaterial;
            NormalizeBounds();
        }

        /// <summary>
        /// 확정 명세 시작값으로 런타임·테스트용 설정 인스턴스를 생성한다.
        /// </summary>
        public static ArrowFlightConfig CreateDefault()
        {
            ArrowFlightConfig config = CreateInstance<ArrowFlightConfig>();
            config.name = "ArrowFlightConfig_Default";
            config.Configure();
            return config;
        }

        private void OnValidate()
        {
            _dragCoefficientKgPerMeter = Mathf.Clamp(
                _dragCoefficientKgPerMeter,
                ArrowBallisticsConstants.MinDragCoefficientKgPerMeter,
                ArrowBallisticsConstants.MaxDragCoefficientKgPerMeter);
            _maxFlightTimeSeconds = Mathf.Max(0.5f, _maxFlightTimeSeconds);
            _maxPredictionTimeSeconds = Mathf.Max(0.1f, _maxPredictionTimeSeconds);
            _minRicochetEnergyJoules = Mathf.Max(0f, _minRicochetEnergyJoules);
            _dropOutwardSpeedMetersPerSecond = Mathf.Max(0f, _dropOutwardSpeedMetersPerSecond);
            NormalizeBounds();
        }

        private void NormalizeBounds()
        {
            Vector3 min = Vector3.Min(_rangeBoundsMin, _rangeBoundsMax);
            Vector3 max = Vector3.Max(_rangeBoundsMin, _rangeBoundsMax);
            _rangeBoundsMin = min;
            _rangeBoundsMax = max;
        }
    }
}

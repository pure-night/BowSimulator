using UnityEngine;

namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 현장 화살 회수·뽑기·60발 제한 튜닝 값을 보관하는 ScriptableObject (§2.4, §3.1, §4.6, B7).
    /// </summary>
    [CreateAssetMenu(
        fileName = "ArrowRecoveryConfig",
        menuName = "BowSimulator/Flight/Arrow Recovery Config",
        order = 2)]
    public sealed class ArrowRecoveryConfig : ScriptableObject
    {
        public const float DefaultArrowLengthMeters = 0.90f;
        public const float DefaultGrabRadiusMeters = 0.08f;
        public const float DefaultMinPullDistanceMeters = 0.02f;
        public const float DefaultMaxPullDistanceMeters = 0.10f;
        public const float DefaultPullLateralCancelDistanceMeters = 0.30f;
        public const float DefaultPullCompleteAlignDurationSeconds = 0.10f;
        public const int DefaultMaxFieldArrows = 60;
        public const float DefaultFadeOutDurationSeconds = 0.30f;

        [Header("화살 치수 및 쥐기 범위 (§2.4, §3.1)")]
        [Min(0.10f)]
        [SerializeField] private float _arrowLengthMeters = DefaultArrowLengthMeters;

        [Min(0.01f)]
        [SerializeField] private float _grabRadiusMeters = DefaultGrabRadiusMeters;

        [Header("박힌 화살 뽑기 설정 (§4.6, §2.3 H23)")]
        [Min(0.005f)]
        [SerializeField] private float _minPullDistanceMeters = DefaultMinPullDistanceMeters;

        [Min(0.01f)]
        [SerializeField] private float _maxPullDistanceMeters = DefaultMaxPullDistanceMeters;

        [Min(0.05f)]
        [SerializeField] private float _pullLateralCancelDistanceMeters = DefaultPullLateralCancelDistanceMeters;

        [Min(0f)]
        [SerializeField] private float _pullCompleteAlignDurationSeconds = DefaultPullCompleteAlignDurationSeconds;

        [Header("현장 화살 상한 및 페이드 (§4.6, B7)")]
        [Min(1)]
        [SerializeField] private int _maxFieldArrows = DefaultMaxFieldArrows;

        [Min(0.01f)]
        [SerializeField] private float _fadeOutDurationSeconds = DefaultFadeOutDurationSeconds;

        [Tooltip("true이면 페이드 완료·구역 이탈·시간 초과 시 시각 루트 GameObject를 자동 파괴한다. 오브젝트 풀 사용 시 false.")]
        [SerializeField] private bool _autoDestroyOnRemoval = false;

        [Header("낙하 화살 구역 이탈 검사 (§5.1)")]
        [SerializeField] private bool _useRangeBoundsForDroppedArrows = true;

        [SerializeField] private Vector3 _rangeBoundsMin = new Vector3(-18f, -2f, -10f);

        [SerializeField] private Vector3 _rangeBoundsMax = new Vector3(16f, 80f, 62f);

        public float ArrowLengthMeters => _arrowLengthMeters;
        public float GrabRadiusMeters => _grabRadiusMeters;
        public float MinPullDistanceMeters => _minPullDistanceMeters;
        public float MaxPullDistanceMeters => _maxPullDistanceMeters;
        public float PullLateralCancelDistanceMeters => _pullLateralCancelDistanceMeters;
        public float PullCompleteAlignDurationSeconds => _pullCompleteAlignDurationSeconds;
        public int MaxFieldArrows => _maxFieldArrows;
        public float FadeOutDurationSeconds => _fadeOutDurationSeconds;
        public bool AutoDestroyOnRemoval => _autoDestroyOnRemoval;
        public bool UseRangeBoundsForDroppedArrows => _useRangeBoundsForDroppedArrows;
        public Vector3 RangeBoundsMin => _rangeBoundsMin;
        public Vector3 RangeBoundsMax => _rangeBoundsMax;

        /// <summary>
        /// 박힌 깊이에 대해 실제 필요한 뽑기 거리(박힌 깊이와 10cm 중 작은 값, 최소 2cm)를 계산한다 (§4.6).
        /// </summary>
        public float ComputeRequiredPullDistance(float embedDepthMeters)
        {
            float clampedToMax = Mathf.Min(Mathf.Max(0f, embedDepthMeters), _maxPullDistanceMeters);
            return Mathf.Max(_minPullDistanceMeters, clampedToMax);
        }

        public void Configure(
            float arrowLengthMeters = DefaultArrowLengthMeters,
            float grabRadiusMeters = DefaultGrabRadiusMeters,
            float minPullDistanceMeters = DefaultMinPullDistanceMeters,
            float maxPullDistanceMeters = DefaultMaxPullDistanceMeters,
            float pullLateralCancelDistanceMeters = DefaultPullLateralCancelDistanceMeters,
            float pullCompleteAlignDurationSeconds = DefaultPullCompleteAlignDurationSeconds,
            int maxFieldArrows = DefaultMaxFieldArrows,
            float fadeOutDurationSeconds = DefaultFadeOutDurationSeconds,
            bool autoDestroyOnRemoval = false,
            bool useRangeBoundsForDroppedArrows = true,
            Vector3? rangeBoundsMin = null,
            Vector3? rangeBoundsMax = null)
        {
            _arrowLengthMeters = Mathf.Max(0.10f, arrowLengthMeters);
            _grabRadiusMeters = Mathf.Max(0.01f, grabRadiusMeters);
            _minPullDistanceMeters = Mathf.Max(0.005f, minPullDistanceMeters);
            _maxPullDistanceMeters = Mathf.Max(_minPullDistanceMeters, maxPullDistanceMeters);
            _pullLateralCancelDistanceMeters = Mathf.Max(0.05f, pullLateralCancelDistanceMeters);
            _pullCompleteAlignDurationSeconds = Mathf.Max(0f, pullCompleteAlignDurationSeconds);
            _maxFieldArrows = Mathf.Max(1, maxFieldArrows);
            _fadeOutDurationSeconds = Mathf.Max(0.01f, fadeOutDurationSeconds);
            _autoDestroyOnRemoval = autoDestroyOnRemoval;
            _useRangeBoundsForDroppedArrows = useRangeBoundsForDroppedArrows;
            _rangeBoundsMin = rangeBoundsMin ?? ArrowBallisticsConstants.DefaultRangeBoundsMin;
            _rangeBoundsMax = rangeBoundsMax ?? ArrowBallisticsConstants.DefaultRangeBoundsMax;
            NormalizeBounds();
        }

        public static ArrowRecoveryConfig CreateDefault()
        {
            ArrowRecoveryConfig config = CreateInstance<ArrowRecoveryConfig>();
            config.name = "ArrowRecoveryConfig_Default";
            config.Configure();
            return config;
        }

        private void OnValidate()
        {
            _arrowLengthMeters = Mathf.Max(0.10f, _arrowLengthMeters);
            _grabRadiusMeters = Mathf.Max(0.01f, _grabRadiusMeters);
            _minPullDistanceMeters = Mathf.Max(0.005f, _minPullDistanceMeters);
            _maxPullDistanceMeters = Mathf.Max(_minPullDistanceMeters, _maxPullDistanceMeters);
            _pullLateralCancelDistanceMeters = Mathf.Max(0.05f, _pullLateralCancelDistanceMeters);
            _pullCompleteAlignDurationSeconds = Mathf.Max(0f, _pullCompleteAlignDurationSeconds);
            _maxFieldArrows = Mathf.Max(1, _maxFieldArrows);
            _fadeOutDurationSeconds = Mathf.Max(0.01f, _fadeOutDurationSeconds);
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

using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>
    /// 장궁 외형입니다. 프리팹 원점은 그립 중심, +Z가 전방, +Y가 위입니다.
    /// 당김 거리만 받아 활대 휨과 시위를 그립니다. 발사 판정은 하지 않습니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LongbowVisual : MonoBehaviour
    {
        private const int BendSampleCount = 37;

        [Header("부착 지점")]
        [SerializeField] private Transform _grip;
        [SerializeField] private Transform _nockPoint;
        [SerializeField] private Transform _restLeft;
        [SerializeField] private Transform _restRight;
        [SerializeField] private Transform _lockMarkerAnchor;

        [Header("뼈대")]
        [SerializeField] private Transform[] _upperBones;
        [SerializeField] private Transform[] _lowerBones;
        [SerializeField] private Transform _upperTip;
        [SerializeField] private Transform _lowerTip;
        [SerializeField] private Transform _upperString;
        [SerializeField] private Transform _lowerString;

        [Header("빛")]
        [SerializeField] private FlashVisual _upperTipFlash;
        [SerializeField] private FlashVisual _lowerTipFlash;

        [Header("튜닝")]
        [SerializeField, Min(0.01f)] private float _releaseSeconds = 0.08f;
        [SerializeField, Min(0.01f)] private float _letDownSeconds = 0.4f;
        [SerializeField, Min(0f)] private float _vibrationSeconds = 0.2f;
        [SerializeField, Range(0f, 5f)] private float _vibrationDegrees = 1.8f;
        [SerializeField, Min(1f)] private float _vibrationFrequency = 32f;

        private readonly float[] _bendSamples = new float[BendSampleCount];
        private Quaternion[] _upperRest;
        private Quaternion[] _lowerRest;
        private bool _isReady;
        private float _drawMeters;
        private float _returnFrom;
        private float _returnDuration;
        private float _returnTime = -1f;
        private float _vibrationTime = -1f;
        private bool _shouldVibrate;

        /// <summary>그립 중심입니다. 활 손의 GripPoint와 맞춥니다.</summary>
        public Transform Grip => _grip;

        /// <summary>오늬가 걸리는 점입니다. 당김에 따라 움직입니다.</summary>
        public Transform NockPoint => _nockPoint;

        public Transform UpperTip => _upperTip;
        public Transform LowerTip => _lowerTip;

        /// <summary>그립 옆 자물쇠 표시를 둘 자리입니다.</summary>
        public Transform LockMarkerAnchor => _lockMarkerAnchor;

        /// <summary>지금 화면에 보이는 당김 거리(m)입니다.</summary>
        public float DrawMeters => _drawMeters;

#if UNITY_INCLUDE_TESTS
        public static System.Action<LongbowVisual> D5BeforePlayRelease { get; set; }
        public static System.Action<LongbowVisual, float> D5OnSetDraw { get; set; }
        public static System.Action<LongbowVisual, bool> D5OnLateUpdate { get; set; }
#endif

        public void Configure(
            Transform grip, Transform nockPoint, Transform restLeft, Transform restRight,
            Transform lockMarkerAnchor, Transform[] upperBones, Transform[] lowerBones,
            Transform upperTip, Transform lowerTip, Transform upperString, Transform lowerString,
            FlashVisual upperTipFlash, FlashVisual lowerTipFlash)
        {
            _grip = grip;
            _nockPoint = nockPoint;
            _restLeft = restLeft;
            _restRight = restRight;
            _lockMarkerAnchor = lockMarkerAnchor;
            _upperBones = upperBones;
            _lowerBones = lowerBones;
            _upperTip = upperTip;
            _lowerTip = lowerTip;
            _upperString = upperString;
            _lowerString = lowerString;
            _upperTipFlash = upperTipFlash;
            _lowerTipFlash = lowerTipFlash;
        }

        public Transform GetRestPoint(ArrowSide side)
        {
            return side == ArrowSide.Left ? _restLeft : _restRight;
        }

        /// <summary>
        /// 당김 거리(m)를 바로 적용합니다. 진행 중이던 시위 복귀와 떨림은 멈춥니다.
        /// 멈춘 활(안전 잠금)은 마지막 값을 그대로 두면 됩니다.
        /// </summary>
        public void SetDraw(float drawMeters)
        {
#if UNITY_INCLUDE_TESTS
            D5OnSetDraw?.Invoke(this, drawMeters);
#endif
            _returnTime = -1f;
            _vibrationTime = -1f;
            ApplyDraw(drawMeters, 0f);
        }

        /// <summary>발사: 시위가 0.08초에 돌아오고 활대가 0.2초 떱니다.</summary>
        public void PlayRelease()
        {
#if UNITY_INCLUDE_TESTS
            D5BeforePlayRelease?.Invoke(this);
#endif
            BeginReturn(_releaseSeconds, true);
        }

        /// <summary>조준 취소: 시위가 0.4초에 걸쳐 힘없이 풀립니다.</summary>
        public void PlayLetDown()
        {
            BeginReturn(_letDownSeconds, false);
        }

        /// <summary>최대 당김에 닿은 순간 활대 끝의 짧은 빛입니다.</summary>
        public void PlayFullDrawFlash()
        {
            _upperTipFlash.Play();
            _lowerTipFlash.Play();
        }

        /// <summary>오늬에서 받침점을 지나는 화살의 월드 자세를 구합니다.</summary>
        public void GetArrowPose(ArrowSide side, out Vector3 nockPosition, out Quaternion rotation)
        {
            nockPosition = _nockPoint.position;
            rotation = Quaternion.LookRotation(GetRestPoint(side).position - nockPosition, transform.up);
        }

        private void Awake()
        {
            EnsureReady();
            ApplyDraw(0f, 0f);
        }

        private void OnDisable()
        {
            if (!_isReady || (_returnTime < 0f && _vibrationTime < 0f))
            {
                return;
            }

            _returnTime = -1f;
            _vibrationTime = -1f;
            ApplyDraw(0f, 0f);
        }

        private void LateUpdate()
        {
#if UNITY_INCLUDE_TESTS
            D5OnLateUpdate?.Invoke(this, false);
#endif
            if (_returnTime >= 0f)
            {
                _returnTime += Time.deltaTime;
                float progress = Mathf.Clamp01(_returnTime / _returnDuration);
                float remaining = _shouldVibrate ? 1f - progress * progress : 1f - Mathf.SmoothStep(0f, 1f, progress);
                ApplyDraw(_returnFrom * remaining, 0f);
                if (progress >= 1f)
                {
                    _returnTime = -1f;
                    _vibrationTime = _shouldVibrate ? 0f : -1f;
                }

#if UNITY_INCLUDE_TESTS
                D5OnLateUpdate?.Invoke(this, true);
#endif
                return;
            }

            if (_vibrationTime < 0f)
            {
#if UNITY_INCLUDE_TESTS
                D5OnLateUpdate?.Invoke(this, true);
#endif
                return;
            }

            _vibrationTime += Time.deltaTime;
            if (_vibrationTime >= _vibrationSeconds)
            {
                _vibrationTime = -1f;
                ApplyDraw(0f, 0f);
#if UNITY_INCLUDE_TESTS
                D5OnLateUpdate?.Invoke(this, true);
#endif
                return;
            }

            float fade = 1f - _vibrationTime / _vibrationSeconds;
            float wave = Mathf.Sin(_vibrationTime * _vibrationFrequency * Mathf.PI * 2f);
            ApplyDraw(0f, wave * fade * fade * _vibrationDegrees * Mathf.Deg2Rad);
#if UNITY_INCLUDE_TESTS
            D5OnLateUpdate?.Invoke(this, true);
#endif
        }

        private void BeginReturn(float duration, bool shouldVibrate)
        {
            _returnFrom = _drawMeters;
            _returnDuration = duration;
            _returnTime = 0f;
            _vibrationTime = -1f;
            _shouldVibrate = shouldVibrate;
        }

        private void EnsureReady()
        {
            if (_isReady)
            {
                return;
            }

            for (int i = 0; i < BendSampleCount; i++)
            {
                _bendSamples[i] = LongbowShape.SolveExtraBend(
                    LongbowShape.MaxVisualDraw * i / (BendSampleCount - 1));
            }

            _upperRest = CaptureRotations(_upperBones);
            _lowerRest = CaptureRotations(_lowerBones);
            _isReady = true;
        }

        private static Quaternion[] CaptureRotations(Transform[] bones)
        {
            Quaternion[] rotations = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                rotations[i] = bones[i].localRotation;
            }

            return rotations;
        }

        private void ApplyDraw(float drawMeters, float vibrationRadians)
        {
            EnsureReady();
            _drawMeters = Mathf.Clamp(drawMeters, 0f, LongbowShape.MaxVisualDraw);
            float bend = SampleBend(_drawMeters) + vibrationRadians;
            for (int i = 0; i < _upperBones.Length; i++)
            {
                float angle = bend * LongbowShape.GetBendWeight(i);
                _upperBones[i].localRotation = _upperRest[i] * LongbowShape.RotateAroundX(-angle);
                _lowerBones[i].localRotation = _lowerRest[i] * LongbowShape.RotateAroundX(angle);
            }

            Vector3 nock = LongbowShape.GetNockPoint(_drawMeters);
            Vector3 upper = LongbowShape.GetStringTip(bend);
            Vector3 lower = new Vector3(upper.x, -upper.y, upper.z);
            if (vibrationRadians != 0f)
            {
                nock.z = upper.z;
            }

            _nockPoint.localPosition = nock;
            PlaceString(_upperString, upper, nock, LongbowShape.StringTipHeight - LongbowShape.NockHeight);
            PlaceString(_lowerString, lower, nock, LongbowShape.StringTipHeight + LongbowShape.NockHeight);
        }

        // 시위 뼈는 활대 끝에 있고 -Y(위쪽) 또는 +Y(아래쪽)가 오늬를 향합니다.
        private static void PlaceString(Transform bone, Vector3 tip, Vector3 nock, float restLength)
        {
            Vector3 toNock = nock - tip;
            float length = toNock.magnitude;
            float direction = tip.y > nock.y ? -1f : 1f;
            Vector3 up = toNock * (direction / length);
            bone.localPosition = tip;
            bone.localRotation = LongbowShape.RotateAroundX(Mathf.Atan2(up.z, up.y));
            bone.localScale = new Vector3(1f, length / restLength, 1f);
        }

        private float SampleBend(float drawMeters)
        {
            float scaled = drawMeters / LongbowShape.MaxVisualDraw * (BendSampleCount - 1);
            int index = Mathf.Min((int)scaled, BendSampleCount - 2);
            return Mathf.Lerp(_bendSamples[index], _bendSamples[index + 1], scaled - index);
        }
    }
}

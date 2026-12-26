using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>화살 외형입니다. 프리팹 원점은 오늬, +Z가 촉 방향입니다. 비행과 충돌은 계산하지 않습니다.</summary>
    [DisallowMultipleComponent]
    public sealed class ArrowVisual : MonoBehaviour
    {
        private readonly ArtTint _tint = new ArtTint();
        public const float LengthMeters = 0.90f;
        public const float ShaftRadiusMeters = 0.004f;

        [Header("부착 지점")]
        [SerializeField] private Transform _nock;
        [SerializeField] private Transform _shaftCenter;
        [SerializeField] private Transform _tip;

        [Header("모양")]
        [SerializeField] private Transform _tremorPivot;
        [SerializeField] private Renderer _model;
        [SerializeField] private Renderer _blockedStripes;
        [SerializeField] private MarkerVisual _blockedMarker;
        [SerializeField] private FlashVisual _nockFlash;
        [SerializeField] private Material _opaqueMaterial;
        [SerializeField] private Material _fadeMaterial;

        [Header("튜닝")]
        [SerializeField] private Color _blockedColor = new Color(1f, 0.48f, 0.08f, 1f);
        [SerializeField, Min(0.01f)] private float _tremorSeconds = 0.3f;
        [SerializeField, Range(0f, 5f)] private float _tremorDegrees = 1.6f;
        [SerializeField, Min(1f)] private float _tremorFrequency = 26f;

        private float _tremorTime = -1f;
        private bool _isBlocked;

        public Transform Nock => _nock;
        public Transform ShaftCenter => _shaftCenter;
        public Transform Tip => _tip;

        internal void SetViewer(Transform viewer)
        {
            if (_blockedMarker) _blockedMarker.SetViewer(viewer);
        }

        public void Configure(
            Transform nock, Transform shaftCenter, Transform tip, Transform tremorPivot, Renderer model,
            Renderer blockedStripes, MarkerVisual blockedMarker, FlashVisual nockFlash,
            Material opaqueMaterial, Material fadeMaterial)
        {
            _nock = nock;
            _shaftCenter = shaftCenter;
            _tip = tip;
            _tremorPivot = tremorPivot;
            _model = model;
            _blockedStripes = blockedStripes;
            _blockedMarker = blockedMarker;
            _nockFlash = nockFlash;
            _opaqueMaterial = opaqueMaterial;
            _fadeMaterial = fadeMaterial;
        }

        /// <summary>벽에 막힘 표시입니다. 화살의 주황 줄무늬와 촉의 금지 표시를 함께 켭니다.</summary>
        public void SetBlocked(bool isBlocked)
        {
            if (_isBlocked == isBlocked)
            {
                return;
            }

            _isBlocked = isBlocked;
            _blockedStripes.enabled = isBlocked;
            _blockedMarker.SetVisible(isBlocked);
        }

        /// <summary>화살이 걸리는 순간의 흰빛입니다.</summary>
        public void PlayNockFlash()
        {
            _nockFlash.Play();
        }

        /// <summary>박힌 직후 촉을 축으로 떱니다. 화살의 실제 위치와 방향은 바뀌지 않습니다.</summary>
        public void PlayImpactTremor()
        {
            _tremorTime = 0f;
        }

        /// <summary>1이면 불투명, 0이면 사라집니다. 60발 제한으로 없앨 때 씁니다.</summary>
        public void SetOpacity(float opacity)
        {
            float value = Mathf.Clamp01(opacity);
            _model.enabled = value > 0f;
            if (value >= 1f)
            {
                _model.sharedMaterial = _opaqueMaterial;
                ArtTint.Clear(_model);
                return;
            }

            _model.sharedMaterial = _fadeMaterial;
            _tint.Apply(_model, new Color(1f, 1f, 1f, value));
        }

        /// <summary>회수하거나 재사용할 때 새 화살의 모습으로 되돌립니다.</summary>
        public void ResetVisual()
        {
            _tremorTime = -1f;
            _tremorPivot.localRotation = Quaternion.identity;
            SetOpacity(1f);
            SetBlocked(false);
        }

        private void Awake()
        {
            _tint.Apply(_blockedStripes, _blockedColor);
            _blockedStripes.enabled = _isBlocked;
        }

        private void OnDisable()
        {
            SetBlocked(false);
            _tremorTime = -1f;
            _tremorPivot.localRotation = Quaternion.identity;
        }

        private void LateUpdate()
        {
            if (_tremorTime < 0f)
            {
                return;
            }

            _tremorTime += Time.deltaTime;
            if (_tremorTime >= _tremorSeconds)
            {
                _tremorTime = -1f;
                _tremorPivot.localRotation = Quaternion.identity;
                return;
            }

            float fade = 1f - _tremorTime / _tremorSeconds;
            float angle = Mathf.Sin(_tremorTime * _tremorFrequency * Mathf.PI * 2f) * _tremorDegrees * fade * fade;
            _tremorPivot.localRotation = Quaternion.AngleAxis(angle, Vector3.right);
        }
    }
}

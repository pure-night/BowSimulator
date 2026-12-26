using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>
    /// 가상 손과 실제 손이 벌어졌을 때 보이는 반투명 컨트롤러입니다.
    /// 원점은 손잡이의 중심, +Y가 엄지 쪽(윗면), +Z가 앞쪽입니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GhostControllerVisual : MonoBehaviour
    {
        private readonly ArtTint _tint = new ArtTint();
        public const float MinOpacity = 0.20f;
        public const float MaxOpacity = 0.80f;

        [SerializeField] private Renderer _renderer;
        [SerializeField] private Color _color = new Color(0.749f, 0.937f, 1f, 0.45f);
        [SerializeField, Min(0.001f)] private float _fadeSeconds = 0.1f;

        private float _visibility;
        private bool _isVisible;
        private bool _hasFrameAlpha;

        public bool IsVisible => _isVisible;

        public void Configure(Renderer controllerRenderer, Color color)
        {
            _renderer = controllerRenderer;
            _color = color;
        }

        /// <summary>0.1초에 걸쳐 나타나거나 사라집니다.</summary>
        public void SetVisible(bool isVisible)
        {
            _hasFrameAlpha = false;
            _isVisible = isVisible;
        }

        public void ApplyFrame(bool isVisible, float alpha)
        {
            _hasFrameAlpha = true;
            _isVisible = isVisible;
            if (_visibility == alpha) return;
            _visibility = Mathf.Clamp01(alpha);
            Refresh();
        }

        private void OnDisable()
        {
            _visibility = 0f;
            SetVisible(false);
            if (_renderer) _renderer.enabled = false;
        }

        /// <summary>설정 메뉴의 컨트롤러 투명도(20~80%)입니다.</summary>
        public void SetOpacity(float opacity)
        {
            _color.a = Mathf.Clamp(opacity, MinOpacity, MaxOpacity);
            Refresh();
        }

        private void Awake()
        {
            Refresh();
        }

        private void LateUpdate()
        {
            if (_hasFrameAlpha) return;
            float target = _isVisible ? 1f : 0f;
            if (_visibility == target)
            {
                return;
            }

            _visibility = Mathf.MoveTowards(_visibility, target, Time.deltaTime / _fadeSeconds);
            Refresh();
        }

        private void Refresh()
        {
            _renderer.enabled = _visibility > 0f;
            if (_visibility <= 0f)
            {
                return;
            }

            Color color = _color;
            color.a *= _visibility;
            _tint.Apply(_renderer, color);
        }
    }
}

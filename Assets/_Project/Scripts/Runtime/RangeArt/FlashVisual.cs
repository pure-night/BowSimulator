using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>짧게 나타났다 흐려지는 빛입니다. 오늬와 활대 끝에 씁니다.</summary>
    [DisallowMultipleComponent]
    public sealed class FlashVisual : MonoBehaviour
    {
        private readonly ArtTint _tint = new ArtTint();
        [SerializeField] private Renderer _renderer;
        [SerializeField] private Color _color = Color.white;
        [SerializeField, Min(0.01f)] private float _durationSeconds = 0.15f;

        private float _remaining;

        public void Configure(Renderer targetRenderer, Color color, float durationSeconds)
        {
            _renderer = targetRenderer;
            _color = color;
            _durationSeconds = durationSeconds;
        }

        public void Play()
        {
            _remaining = _durationSeconds;
            _renderer.enabled = true;
            Refresh();
        }

        private void Awake()
        {
            _renderer.enabled = _remaining > 0f;
        }

        private void OnDisable()
        {
            _remaining = 0f;
            _renderer.enabled = false;
        }

        private void LateUpdate()
        {
            if (_remaining <= 0f)
            {
                return;
            }

            _remaining -= Time.deltaTime;
            if (_remaining <= 0f)
            {
                _renderer.enabled = false;
                return;
            }

            Refresh();
        }

        private void Refresh()
        {
            Color color = _color;
            color.a *= Mathf.Clamp01(_remaining / _durationSeconds);
            _tint.Apply(_renderer, color);
        }
    }
}

using UnityEngine;

namespace BowSimulator.Weapons
{
    public sealed class GhostControllerTracker
    {
        private bool _isVisible;
        private float _alpha;

        public bool IsVisible => _isVisible;
        public float Alpha => _alpha;

        public void Reset()
        {
            _isVisible = false;
            _alpha = 0f;
        }

        public void Update(float handOffsetMeters, float deltaTime, BowInteractionConfig config)
        {
            if (!_isVisible && handOffsetMeters > config.GhostShowOffsetMeters)
            {
                _isVisible = true;
            }
            else if (_isVisible && handOffsetMeters < config.GhostHideOffsetMeters)
            {
                _isVisible = false;
            }

            float targetAlpha = _isVisible ? 1f : 0f;
            float fadeDuration = config.GhostFadeDurationSeconds;
            if (fadeDuration <= 1e-6f)
            {
                _alpha = targetAlpha;
                return;
            }

            float step = Mathf.Max(0f, deltaTime) / fadeDuration;
            _alpha = Mathf.MoveTowards(_alpha, targetAlpha, step);
        }
    }
}

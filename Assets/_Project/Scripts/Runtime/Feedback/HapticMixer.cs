using UnityEngine;

namespace BowSimulator.Feedback
{
    // Separate channels keep short, simultaneous impulses from extending one another.
    public sealed class HapticMixer
    {
        private const float ArrowSeconds = 0.020f;
        private const float NockSeconds = 0.030f;
        private const float MaximumSeconds = 0.040f;
        private const float ReleaseSeconds = 0.060f;
        private const float BowSeconds = 0.120f;
        private const float CancelSeconds = 0.060f;
        private const float RejectSeconds = 0.040f;
        private const float RejectGap = 0.060f;
        private const float QuietRate = 0.02f;
        private const float QuietFactor = 0.4f;
        private const float MinimumDraw = 0.05f;
        private readonly double[] _arrow = { -1, -1 };
        private readonly double[] _release = { -1, -1 };
        private readonly double[] _bow = { -1, -1 };
        private readonly float[] _strength = new float[2];
        private readonly double[] _cancel = { -1, -1 };
        private double _nock = -1;
        private double _maximum = -1;
        private double _reject = -1;
        private float _lastRatio;

        public void TakeArrow(bool isLeft, double now) => _arrow[isLeft ? 0 : 1] = now + ArrowSeconds;
        public void Nock(double now) => _nock = now + NockSeconds;
        public void Maximum(double now) => _maximum = now + MaximumSeconds;
        public void Cancel(bool isLeft, double now) => _cancel[isLeft ? 0 : 1] = now + CancelSeconds;
        public void Reject(double now) => _reject = now;

        public void Release(bool isBowLeft, float ratio, double now)
        {
            _strength[0] = _strength[1] = 0.4f + 0.6f * Mathf.Clamp01(ratio);
            _bow[isBowLeft ? 0 : 1] = now + BowSeconds;
            _release[isBowLeft ? 1 : 0] = now + ReleaseSeconds;
        }

        public void Silence()
        {
            _nock = _maximum = _reject = -1;
            for (int i = 0; i < 2; i++)
                _arrow[i] = _release[i] = _bow[i] = _cancel[i] = -1;
            _lastRatio = 0;
        }

        public Vector2 Sample(double now, float dt, float gain, bool isLocked, bool isBlocked,
            bool isBowLeft, float ratio, float force)
        {
            if (isLocked || gain <= 0f)
            {
                Silence();
                return Vector2.zero;
            }
            float draw = isBlocked || ratio < MinimumDraw ? 0f : 0.1f + 0.5f * Mathf.Clamp01(force);
            if (Mathf.Abs(ratio - _lastRatio) < dt * QuietRate) draw *= QuietFactor;
            _lastRatio = ratio;
            float left = Impulse(0, now);
            float right = Impulse(1, now);
            if (left <= 0) left = isBowLeft ? draw * 0.5f : draw;
            if (right <= 0) right = isBowLeft ? draw : draw * 0.5f;
            return new Vector2(left, right) * Mathf.Clamp01(gain);
        }

        private float Impulse(int hand, double now)
        {
            float value = 0;
            if (_arrow[hand] > now) value = 0.30f;
            if (_cancel[hand] > now) value = Mathf.Max(value, 0.25f);
            if (_nock > now) value = 0.5f;
            if (_maximum > now) value = 0.8f;
            if (_release[hand] > now) value = Mathf.Max(value, _strength[hand]);
            if (_bow[hand] > now)
                value = Mathf.Max(value, _strength[hand] * Mathf.Clamp01((float)(_bow[hand] - now) / BowSeconds));
            double elapsed = now - _reject;
            if (hand == 1 && elapsed >= 0 && (elapsed < RejectSeconds ||
                (elapsed >= RejectSeconds + RejectGap && elapsed < 2 * RejectSeconds + RejectGap)))
                value = Mathf.Max(value, 0.4f);
            return value;
        }
    }
}

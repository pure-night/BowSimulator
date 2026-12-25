using UnityEngine;

namespace BowSimulator.Locomotion
{
    public sealed class TeleportArc
    {
        private const float SampleTime = 0.025f;
        private const float Gravity = 9.81f;
        private readonly MovementProfile _profile;
        private readonly int _mask;
        private readonly Vector3[] _points = new Vector3[129];
        public int Count { get; private set; }
        public Vector3 End => _points[Count - 1];
        public Vector3 this[int index] => _points[index];

        public TeleportArc(MovementProfile profile, int mask)
        {
            _profile = profile;
            _mask = mask;
        }

        public bool Trace(Pose hand, Vector3 floorMin, Vector3 floorMax)
        {
            Count = 1;
            _points[0] = hand.position;
            var velocity = hand.rotation * Vector3.forward * _profile.ArcSpeed;
            float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            float maxTime = _profile.MaxDistance / Mathf.Max(horizontalSpeed, 0.001f);
            for (int i = 1; i < _points.Length; i++)
            {
                float t = Mathf.Min(maxTime, i * SampleTime);
                Vector3 next = hand.position + velocity * t + Vector3.down * (0.5f * Gravity * t * t);
                if (Physics.Linecast(End, next, out var hit, _mask, QueryTriggerInteraction.Ignore))
                {
                    _points[Count++] = hit.point;
                    if (hit.point.x < floorMin.x || hit.point.x > floorMax.x ||
                        hit.point.z < floorMin.z || hit.point.z > floorMax.z ||
                        Mathf.Abs(hit.point.y - floorMin.y) > 0.001f ||
                        Vector3.Angle(hit.normal, Vector3.up) > _profile.MaxSlope) return false;
                    float r = _profile.BodyRadius;
                    return !Physics.CheckCapsule(hit.point + Vector3.up * (r + 0.002f),
                        hit.point + Vector3.up * (_profile.Clearance - r), r,
                        _mask, QueryTriggerInteraction.Ignore);
                }
                _points[Count++] = next;
                if (t >= maxTime || next.y < floorMin.y) break;
            }
            return false;
        }
    }
}

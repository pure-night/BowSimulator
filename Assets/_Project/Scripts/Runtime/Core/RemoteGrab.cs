using System;
using BowSimulator.Flight;
using BowSimulator.Gear;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Core
{
    // One instance per hand. Only offers a candidate. Grip edges, ownership and
    // arbitration between hands remain in WeaponExecutionSession.
    internal sealed class RemoteGrab : IDisposable
    {
        private const float Reach = 3f;
        private const double GraceSeconds = 0.5;
        private const float AimSlack = 0.055f;
        private const int RingSegments = 32;
        private static readonly Color Idle = new Color(0.65f, 0.9f, 1f, 0.48f);
        private static readonly Color Focus = new Color(1f, 0.8f, 0.25f, 0.92f);
        private readonly UnityPhysicsSegmentCaster _caster;
        private readonly RangeGear _gear;
        private readonly RangeArrows _arrows;
        private readonly Transform _bow;
        private readonly Transform _quiver;
        private readonly LineRenderer _ray;
        private readonly LineRenderer _ring;
        private bool _wasPressed;
        private double _expiresAt;
        private GrabCandidate _target;
        private Vector3 _localPoint;
        private Vector3 _origin;
        private Vector3 _direction;
        private float _depth;

        public RemoteGrab(Transform parent, Material material, UnityPhysicsSegmentCaster caster,
            RangeGear gear, RangeArrows arrows, Transform bow, Transform quiver, HandSide side)
        {
            _caster = caster;
            _gear = gear;
            _arrows = arrows;
            _bow = bow;
            _quiver = quiver;
            _ray = CreateLine("PickupRay" + side, parent, material, 0.003f, 2);
            _ring = CreateLine("PickupHighlight" + side, _ray.transform, material, 0.007f, RingSegments);
            _ring.useWorldSpace = false;
            _ring.loop = true;
            _ring.startColor = _ring.endColor = Focus;
            for (int i = 0; i < RingSegments; i++)
            {
                float angle = i * (2f * Mathf.PI / RingSegments);
                _ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 0.083f);
            }
        }

        private static LineRenderer CreateLine(string name, Transform parent, Material material,
            float width, int count)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = material;
            line.startWidth = line.endWidth = width;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = count;
            line.enabled = false;
            return line;
        }

        public void Clear()
        {
            _ray.enabled = _ring.enabled = false;
            _target = default;
            _wasPressed = false;
        }

        public void Prepare(ref HandFrameInput hand, Vector3 direction, double now, bool permitted)
        {
            hand.RemoteTarget = null;
            hand.HasTargetPulse = false;
            if (!permitted || !hand.IsConnected || !hand.HasValidPosition || !hand.HasValidButtons ||
                !hand.HasValidRotation || hand.IsTeleportAiming || hand.IsTeleportStartRequested)
            {
                Clear();
                return;
            }

            _origin = hand.Position;
            bool pressed = hand.TriggerValue >= 0.5f;
            _ray.enabled = pressed;
            if (pressed)
            {
                var previous = _target;
                _target = default;
                _direction = direction.normalized;
                Vector3 end = _origin + _direction * Reach;
                if (Obstructed(end, out var wall)) end = wall.HitPoint;
                _depth = Vector3.Distance(_origin, end);
                if (_gear.BowLocation == GearLocation.Ground) ScanBow();
                if (_gear.QuiverLocation == GearLocation.Ground)
                {
                    Vector3 half = _quiver.up * (QuiverVisual.LengthMeters * 0.5f);
                    Consider(GrabCandidateKind.GroundQuiver, RangeGear.QuiverGroundTargetId, _quiver,
                        _quiver.position - half, _quiver.position + half, QuiverVisual.DiameterMeters * 0.5f);
                }
                _arrows.ScanDropped(this);
                bool hit = _target.Kind != GrabCandidateKind.None;
                hand.HasTargetPulse = hit && (!_wasPressed || previous.Kind != _target.Kind ||
                    previous.TargetId != _target.TargetId);
                _ray.startColor = _ray.endColor = hit ? Focus : Idle;
                _ray.SetPosition(0, _origin);
                _ray.SetPosition(1, hit ? _target.CenterPosition : end);
            }
            else if (_target.Kind != GrabCandidateKind.None)
            {
                if (_wasPressed) _expiresAt = now + GraceSeconds;
                if (now > _expiresAt + 1e-6 || !RefreshReleasedTarget()) _target = default;
            }
            _wasPressed = pressed;
            _ring.enabled = _target.Kind != GrabCandidateKind.None;
            if (!_ring.enabled) return;
            hand.RemoteTarget = _target;
            Vector3 toward = (_target.CenterPosition - _origin).normalized;
            _ring.transform.SetPositionAndRotation(_target.CenterPosition - toward * 0.045f,
                Quaternion.LookRotation(toward));
        }

        private bool Obstructed(Vector3 point, out ArrowSegmentHit hit) =>
            _caster.TryCastSegment(_origin, point, Physics.DefaultRaycastLayers, default,
                null, null, 0, out hit);

        private bool RefreshReleasedTarget()
        {
            Transform root;
            switch (_target.Kind)
            {
                case GrabCandidateKind.GroundBow when _gear.BowLocation == GearLocation.Ground:
                    root = _bow;
                    break;
                case GrabCandidateKind.GroundQuiver when _gear.QuiverLocation == GearLocation.Ground:
                    root = _quiver;
                    break;
                case GrabCandidateKind.DroppedArrow when _arrows.TryGetDropped(_target.TargetId, out var arrow):
                    root = arrow;
                    break;
                default:
                    return false;
            }
            Vector3 point = root.TransformPoint(_localPoint);
            float distance = (point - _origin).sqrMagnitude;
            if (distance < 1e-6f || distance > Reach * Reach || Obstructed(point, out _)) return false;
            _target = new GrabCandidate(_target.Kind, _target.TargetId, point);
            return true;
        }

        private void ScanBow()
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 start = _bow.position;
                for (int i = 0; i <= LongbowShape.LimbBoneCount; i++)
                {
                    Vector3 point = LongbowShape.GetBracedPoint(LongbowShape.LimbLength * i / LongbowShape.LimbBoneCount);
                    point.y *= sign;
                    Vector3 end = _bow.TransformPoint(point);
                    Consider(GrabCandidateKind.GroundBow, RangeGear.BowTargetId, _bow, start, end, 0.02f);
                    start = end;
                }
            }
        }

        // Closest point on the physical shaft or limb projected onto the plane
        // normal to the ray. Test actual line of sight as well as the ray depth.
        internal void Consider(GrabCandidateKind kind, int id, Transform root, Vector3 a, Vector3 b, float radius)
        {
            Vector3 offset = a - _origin;
            Vector3 span = b - a;
            Vector3 projected = Vector3.ProjectOnPlane(span, _direction);
            float t = projected.sqrMagnitude > 1e-7f
                ? Mathf.Clamp01(-Vector3.Dot(offset, projected) / projected.sqrMagnitude)
                : (Vector3.Dot(span, _direction) >= 0f ? 0f : 1f);
            Vector3 point = a + span * t;
            Vector3 delta = point - _origin;
            float depth = Vector3.Dot(delta, _direction);
            float tolerance = radius + AimSlack;
            if (depth < 0.001f || depth > _depth || delta.sqrMagnitude > Reach * Reach ||
                (delta - depth * _direction).sqrMagnitude > tolerance * tolerance ||
                Obstructed(point, out _)) return;
            _depth = depth;
            _target = new GrabCandidate(kind, id, point);
            _localPoint = root.InverseTransformPoint(point);
        }

        public void Dispose()
        {
            if (_ray) UnityEngine.Object.Destroy(_ray.gameObject);
        }
    }
}

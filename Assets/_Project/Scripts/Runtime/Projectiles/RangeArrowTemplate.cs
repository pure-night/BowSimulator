using System;
using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.RangeArt;
using UnityEngine;

namespace BowSimulator.Projectiles
{
    [DisallowMultipleComponent]
    public sealed class RangeArrowTemplate : MonoBehaviour
    {
        [SerializeField] private ArrowVisual _visual;
        [SerializeField] private Transform _tip;
        [SerializeField] private Rigidbody _dropRigidbody;
        [SerializeField] private ArrowFlightController _flightController;
        [SerializeField] private ArrowFlightIgnoreMarker _ignoreMarker;
        [SerializeField] private Collider[] _colliders;
        [SerializeField] private MonoBehaviour _fadeTarget;

        public ArrowVisual Visual => _visual;
        public Transform Tip => _tip;
        public Rigidbody DropRigidbody => _dropRigidbody;
        public ArrowFlightController FlightController => _flightController;
        public ArrowFlightIgnoreMarker IgnoreMarker => _ignoreMarker;
        public IReadOnlyList<Collider> Colliders => _colliders;

        // 직접 대상이 없는 기본 화살은 기존 페이드 이벤트로 표시한다.
        public IArrowFadeTarget FadeTarget => _fadeTarget as IArrowFadeTarget;

        internal Collider[] CollisionParts => _colliders;

        // 기존 씬과 합성 시험의 외형 원본을 비활성 부모 아래에서 한 번만 준비한다.
        internal static RangeArrowTemplate PrepareVisual(ArrowVisual prefab, Transform staging)
        {
            if (!prefab) throw new ArgumentNullException(nameof(prefab));
            var visual = Instantiate(prefab, staging);
            var root = visual.gameObject;
            root.SetActive(false);
            root.layer = LayerMask.NameToLayer("Ignore Raycast");
            var template = root.GetComponent<RangeArrowTemplate>();
            if (template) return template;

            template = root.AddComponent<RangeArrowTemplate>();
            template._visual = visual;
            template._tip = visual.Tip;
            if (!root.TryGetComponent(out template._dropRigidbody))
            {
                template._dropRigidbody = root.AddComponent<Rigidbody>();
                template._dropRigidbody.mass = ArrowBallisticsConstants.DefaultArrowMassKg;
                template._dropRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            template._dropRigidbody.isKinematic = true;
            template._dropRigidbody.useGravity = false;
            template._colliders = root.GetComponentsInChildren<Collider>(true);
            if (template._colliders.Length == 0)
            {
                var shaft = root.AddComponent<CapsuleCollider>();
                shaft.direction = 2;
                shaft.radius = ArrowVisual.ShaftRadiusMeters;
                shaft.height = ArrowVisual.LengthMeters;
                shaft.center = Vector3.forward * (ArrowVisual.LengthMeters * 0.5f);
                template._colliders = new Collider[] { shaft };
            }

            if (!root.TryGetComponent(out template._ignoreMarker))
                template._ignoreMarker = root.AddComponent<ArrowFlightIgnoreMarker>();
            if (!root.TryGetComponent(out template._flightController))
                template._flightController = root.AddComponent<ArrowFlightController>();
            template._fadeTarget = root.GetComponentInChildren<IArrowFadeTarget>(true) as MonoBehaviour;
            return template;
        }

        public void Validate()
        {
            if (!_visual) throw new InvalidOperationException(nameof(Visual));
            if (!_tip) throw new InvalidOperationException(nameof(Tip));
            if (!_dropRigidbody) throw new InvalidOperationException(nameof(DropRigidbody));
            if (!_flightController) throw new InvalidOperationException(nameof(FlightController));
            if (!_ignoreMarker) throw new InvalidOperationException(nameof(IgnoreMarker));
            if (_visual.transform != transform || _dropRigidbody.transform != transform ||
                _flightController.transform != transform || _ignoreMarker.transform != transform ||
                _tip != _visual.Tip || !_tip.IsChildOf(transform))
                throw new InvalidOperationException("Arrow root / Tip");

            if (_colliders == null || _colliders.Length == 0)
                throw new InvalidOperationException(nameof(Colliders));
            foreach (Collider part in _colliders)
                if (!part || !part.transform.IsChildOf(transform))
                    throw new InvalidOperationException(nameof(Colliders));

            if (_fadeTarget && (FadeTarget == null || !_fadeTarget.transform.IsChildOf(transform)))
                throw new InvalidOperationException(nameof(FadeTarget));
        }
    }
}

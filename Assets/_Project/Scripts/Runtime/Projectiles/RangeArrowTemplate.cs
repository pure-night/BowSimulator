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

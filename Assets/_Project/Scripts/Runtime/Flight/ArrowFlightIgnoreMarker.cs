using System;
using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>준비된 충돌체 목록은 유지하고 활성 기간에만 등록한다.</summary>
    [DisallowMultipleComponent]
    public sealed class ArrowFlightIgnoreMarker : MonoBehaviour
    {
        private ArrowSurfaceRegistry _registry;
        private Collider[] _colliders;
        private bool _isRegistered;

        public void Initialize(ArrowSurfaceRegistry registry, Collider[] colliders)
        {
            Unregister();
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _colliders = colliders ?? throw new ArgumentNullException(nameof(colliders));
            if (isActiveAndEnabled) Register();
        }

        private void OnEnable() => Register();
        private void OnDisable() => Unregister();

        private void Register()
        {
            if (_registry == null || _isRegistered) return;
            foreach (Collider part in _colliders) _registry.RegisterIgnored(part);
            _isRegistered = true;
        }

        private void Unregister()
        {
            if (!_isRegistered) return;
            foreach (Collider part in _colliders) _registry.UnregisterIgnored(part);
            _isRegistered = false;
        }
    }
}

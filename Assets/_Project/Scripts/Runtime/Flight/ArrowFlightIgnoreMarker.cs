using System.Collections.Generic;
using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 비행 중인 화살이 반드시 통과해야 하는 오브젝트(다른 화살, 손, 플레이어 몸, 활, 화살통)에 붙이는 표지 (§4.2.4).
    /// LayerMask와 병행해 레이어 설정 전 단계에서도 안전하게 통과를 보장한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArrowFlightIgnoreMarker : MonoBehaviour
    {
        [SerializeField] private bool _includeChildColliders = true;

        private readonly List<Collider> _registeredColliders = new List<Collider>(4);

        public void RefreshRegistration()
        {
            UnregisterAll();

            if (_includeChildColliders)
            {
                GetComponentsInChildren(true, _registeredColliders);
            }
            else
            {
                GetComponents(_registeredColliders);
            }

            for (int i = 0; i < _registeredColliders.Count; i++)
            {
                ArrowSurfaceRegistry.RegisterIgnored(_registeredColliders[i]);
            }
        }

        private void OnEnable()
        {
            RefreshRegistration();
        }

        private void OnDisable()
        {
            UnregisterAll();
        }

        private void OnDestroy()
        {
            UnregisterAll();
        }

        private void OnTransformChildrenChanged()
        {
            if (isActiveAndEnabled && _includeChildColliders)
            {
                RefreshRegistration();
            }
        }

        private void UnregisterAll()
        {
            for (int i = 0; i < _registeredColliders.Count; i++)
            {
                ArrowSurfaceRegistry.UnregisterIgnored(_registeredColliders[i]);
            }

            _registeredColliders.Clear();
        }
    }
}

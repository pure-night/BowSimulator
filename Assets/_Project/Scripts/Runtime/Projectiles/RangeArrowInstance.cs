using System;
using BowSimulator.Flight;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using UnityEngine;

namespace BowSimulator.Projectiles
{
    /// <summary>
    /// 풀링·재사용되는 단일 화살의 시각(<see cref="ArrowVisual"/>),
    /// 비행(<see cref="ArrowFlightController"/>), 낙하 물리, 득점 티켓(<see cref="ShotTicket"/>) 묶음.
    /// 오늬가 루트, 진행 축 +Z, 길이 0.9m 규약을 따른다.
    /// </summary>
    internal sealed class RangeArrowInstance
    {
        private readonly Action<RangeArrowInstance, ArrowImpactInfo> _onImpact;
        private readonly Action<ArrowImpactInfo> _impactHandler;

        private bool _isBlendActive;
        private float _blendElapsed;
        private float _blendDuration;
        private Vector3 _blendStartPosition;
        private Quaternion _blendStartRotation = Quaternion.identity;

        public GameObject RootObject { get; }
        public Transform VisualRoot { get; }
        public ArrowVisual Visual { get; }
        public ArrowFlightController FlightController { get; }
        public Rigidbody DropRigidbody { get; }
        public ShotTicket Ticket { get; }

        public int ArrowId { get; set; }
        public bool IsInUse { get; set; }

        public RangeArrowInstance(
            ArrowVisual arrowPrefab,
            Transform poolParent,
            ArrowFlightConfig flightConfig,
            bool useManualStep,
            int instanceIndex,
            Action<RangeArrowInstance, ArrowImpactInfo> onImpact)
        {
            _onImpact = onImpact;
            _impactHandler = HandleAnyImpact;
            Ticket = new ShotTicket();

            if (arrowPrefab != null)
            {
                Visual = UnityEngine.Object.Instantiate(arrowPrefab, poolParent);
                RootObject = Visual.gameObject;
                RootObject.name = $"RangeArrow_{instanceIndex:00}";
            }
            else
            {
                RootObject = new GameObject($"RangeArrow_{instanceIndex:00}");
                RootObject.transform.SetParent(poolParent, false);
                Visual = null;
            }

            VisualRoot = RootObject.transform;
            RootObject.layer = LayerMask.NameToLayer("Ignore Raycast");

            // §4.2.4: 비행 중인 다른 화살은 현장/보유 화살을 통과해야 한다.
            var ignore = RootObject.GetComponent<ArrowFlightIgnoreMarker>();

            // 낙하 굴림용 기본 Rigidbody 및 얇은 화살대 충돌체(오늬 0 -> 촉 +0.9m)를 보장한다.
            DropRigidbody = RootObject.GetComponent<Rigidbody>();
            if (DropRigidbody == null)
            {
                DropRigidbody = RootObject.AddComponent<Rigidbody>();
                DropRigidbody.mass = ArrowBallisticsConstants.DefaultArrowMassKg;
                DropRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            DropRigidbody.isKinematic = true;
            DropRigidbody.useGravity = false;

            if (RootObject.GetComponentInChildren<Collider>(true) == null)
            {
                CapsuleCollider shaftCollider = RootObject.AddComponent<CapsuleCollider>();
                shaftCollider.direction = 2; // +Z 축
                shaftCollider.radius = ArrowVisual.ShaftRadiusMeters;
                shaftCollider.height = ArrowVisual.LengthMeters;
                shaftCollider.center = new Vector3(0f, 0f, ArrowVisual.LengthMeters * 0.5f);
            }

            if (ignore == null) RootObject.AddComponent<ArrowFlightIgnoreMarker>();
            else ignore.RefreshRegistration();
            FlightController = RootObject.GetComponent<ArrowFlightController>();
            if (FlightController == null)
            {
                FlightController = RootObject.AddComponent<ArrowFlightController>();
            }

            Transform tipTransform = Visual != null ? Visual.Tip : null;
            FlightController.Configure(
                config: flightConfig,
                visualRoot: VisualRoot,
                tipPoint: tipTransform,
                tipLocalOffset: new Vector3(0f, 0f, ArrowVisual.LengthMeters),
                useManualStepping: useManualStep,
                enableDynamicRigidbodyOnDrop: true,
                autoDestroyOnOutOfBoundsOrTimeout: false);

            FlightController.OnAnyImpact += _impactHandler;
            RootObject.SetActive(false);
        }

        public void ActivateForUse()
        {
            IsInUse = true;
            ArrowId = 0;
            ClearPoseBlend();
            Ticket.End();
            FlightController.SetDropPhysicsActive(false);
            FlightController.ResetToIdle();
            RootObject.SetActive(true);
            Visual?.ResetVisual();
        }

        public void ReleaseToPool()
        {
            IsInUse = false;
            ArrowId = 0;
            ClearPoseBlend();
            Ticket.End();
            if (FlightController != null)
            {
                FlightController.SetDropPhysicsActive(false);
                FlightController.ResetToIdle();
            }

            if (Visual != null)
            {
                Visual.ResetVisual();
            }

            if (RootObject != null)
            {
                RootObject.SetActive(false);
            }
        }

        public void StartPoseBlendFromCurrent(float durationSeconds)
        {
            if (durationSeconds <= 1e-4f || VisualRoot == null)
            {
                ClearPoseBlend();
                return;
            }

            _isBlendActive = true;
            _blendElapsed = 0f;
            _blendDuration = durationSeconds;
            _blendStartPosition = VisualRoot.position;
            _blendStartRotation = VisualRoot.rotation;
        }

        public void ClearPoseBlend()
        {
            _isBlendActive = false;
            _blendElapsed = 0f;
            _blendDuration = 0f;
        }

        public void ApplyTargetPose(Vector3 targetPosition, Quaternion targetRotation, float deltaTime)
        {
            if (VisualRoot == null)
            {
                return;
            }

            if (!_isBlendActive)
            {
                FlightController.ApplyExternalRootPose(targetPosition, targetRotation);
                return;
            }

            _blendElapsed += Mathf.Max(0f, deltaTime);
            float t = _blendDuration > 1e-4f ? Mathf.Clamp01(_blendElapsed / _blendDuration) : 1f;
            float smooth = t * t * (3f - (2f * t));

            Vector3 pos = Vector3.Lerp(_blendStartPosition, targetPosition, smooth);
            Quaternion rot = Quaternion.Slerp(_blendStartRotation, targetRotation, smooth);
            FlightController.ApplyExternalRootPose(pos, rot);

            if (t >= 1f)
            {
                ClearPoseBlend();
            }
        }

        public void DestroyInstance()
        {
            if (FlightController != null)
            {
                FlightController.OnAnyImpact -= _impactHandler;
            }

            Ticket.End();
            if (RootObject != null)
            {
                UnityEngine.Object.Destroy(RootObject);
            }
        }

        private void HandleAnyImpact(ArrowImpactInfo impact)
        {
            _onImpact?.Invoke(this, impact);
        }
    }
}

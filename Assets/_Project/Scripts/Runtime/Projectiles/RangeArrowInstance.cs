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

        private const float TrailSeconds = 0.22f;
        private static readonly Color TrailColor = new Color(1f, 0.88f, 0.48f, 0.76f);
        private readonly TrailRenderer _trail;
        private readonly ArrowFlightIgnoreMarker _ignoreMarker;
        private float _fadeRemaining;
        private bool _isBlendActive;
        private float _blendElapsed;
        private float _blendDuration;
        private Vector3 _blendStartPosition;
        private Quaternion _blendStartRotation = Quaternion.identity;
        private bool _isShutdownBlocked;
        private bool _isDisposed;

        public GameObject RootObject { get; }
        public Transform VisualRoot { get; }
        public ArrowVisual Visual { get; }
        public ArrowFlightController FlightController { get; }
        public Rigidbody DropRigidbody { get; }
        public ShotTicket Ticket { get; }

        public int ArrowId { get; set; }
        public bool IsInUse { get; set; }
        public bool IsShutdownBlocked => _isShutdownBlocked;
        public bool IsDisposed => _isDisposed;

        public RangeArrowInstance(
            RangeArrowTemplate template,
            UnityPhysicsSegmentCaster caster,
            Transform poolParent,
            ArrowFlightConfig flightConfig,
            bool useManualStep,
            int instanceIndex,
            Action<RangeArrowInstance, ArrowImpactInfo> onImpact, Material line)
        {
            _onImpact = onImpact;
            _impactHandler = HandleAnyImpact;
            Ticket = new ShotTicket();

            var arrow = UnityEngine.Object.Instantiate(template, poolParent);
            RootObject = arrow.gameObject;
            RootObject.SetActive(false);
            RootObject.name = $"RangeArrow_{instanceIndex:00}";
            Visual = arrow.Visual;
            VisualRoot = arrow.transform;
            DropRigidbody = arrow.DropRigidbody;
            FlightController = arrow.FlightController;
            _ignoreMarker = arrow.IgnoreMarker;
            _ignoreMarker.Initialize(caster.Registry, arrow.CollisionParts);
            FlightController.BindReferences(caster, DropRigidbody, arrow.CollisionParts, arrow.FadeTarget);
            FlightController.Configure(
                config: flightConfig,
                visualRoot: VisualRoot,
                tipPoint: arrow.Tip,
                tipLocalOffset: new Vector3(0f, 0f, ArrowVisual.LengthMeters),
                useManualStepping: useManualStep,
                enableDynamicRigidbodyOnDrop: true,
                autoDestroyOnOutOfBoundsOrTimeout: false);

            _trail = arrow.Tip.gameObject.AddComponent<TrailRenderer>();
            _trail.emitting = false;
            _trail.time = TrailSeconds;
            _trail.minVertexDistance = 0.025f;
            _trail.startWidth = 0.009f;
            _trail.endWidth = 0.001f;
            _trail.startColor = TrailColor;
            _trail.endColor = new Color(1f, 0.75f, 0.36f, 0f);
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.sharedMaterial = line;
            FlightController.OnFlightEnded += StopTrail;
            FlightController.OnAnyImpact += _impactHandler;
            FlightController.PrimeEventCaches();
        }

        public void StartTrail()
        {
            if (_isDisposed || _isShutdownBlocked || _trail == null) return;
            // Launch has already placed the tip. Never join this shot to an old pose.
            ClearTrail();
            _trail.startColor = TrailColor;
            _trail.emitting = true;
            _trail.AddPosition(_trail.transform.position);
        }

        private void StopTrail(ArrowFlightEndInfo end)
        {
            if (_isDisposed || _isShutdownBlocked || _trail == null) return;
            _trail.AddPosition(end.FinalTipPosition);
            _trail.emitting = false;
            _fadeRemaining = TrailSeconds;
        }

        // Explicitly fade the newest vertex too, including when the trail is culled.
        public void FadeTrail(float dt)
        {
            if (_isDisposed || _isShutdownBlocked || _trail == null || _fadeRemaining <= 0f) return;
            _fadeRemaining -= dt;
            if (_fadeRemaining <= 0f)
            {
                ClearTrail();
                return;
            }
            Color color = TrailColor;
            color.a *= _fadeRemaining / TrailSeconds;
            _trail.startColor = color;
        }

        private void ClearTrail()
        {
            _fadeRemaining = 0f;
            if (_trail == null) return;
            _trail.emitting = false;
            _trail.Clear();
        }

        public void ActivateForUse()
        {
            if (_isDisposed || _isShutdownBlocked) return;
            ClearTrail();
            IsInUse = true;
            ArrowId = 0;
            ClearPoseBlend();
            Ticket.End();
            FlightController.SetDropPhysicsActive(false);
            FlightController.ResetToIdle();
            RootObject.SetActive(true);
            Visual?.ResetVisual();
            FlightController.FadeTarget?.SetFadeAlpha(1f);
        }

        public void ReleaseToPool()
        {
            if (_isDisposed || _isShutdownBlocked) return;
            ClearTrail();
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
            if (_isDisposed || _isShutdownBlocked || durationSeconds <= 1e-4f || VisualRoot == null)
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
            if (_isDisposed || _isShutdownBlocked || VisualRoot == null)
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

        /// <summary>
        /// T0 종료 차단: 비행·낙하 물리·잔상·무시 등록·통지를 즉시 정지하고 시각 루트를 비활성화한다(실물 파괴는 DestroyInstance 단일 소유).
        /// </summary>
        public void StopForShutdown()
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            _isShutdownBlocked = true;
            IsInUse = false;
            ArrowId = 0;
            ClearPoseBlend();
            Ticket.End();
            ClearTrail();
            if (_trail != null)
            {
                _trail.enabled = false;
            }

            if (_ignoreMarker != null)
            {
                _ignoreMarker.ShutdownForDispose();
            }

            if (FlightController != null)
            {
                FlightController.OnFlightEnded -= StopTrail;
                FlightController.OnAnyImpact -= _impactHandler;
                FlightController.StopForShutdown();
            }

            if (RootObject != null && RootObject.activeSelf)
            {
                RootObject.SetActive(false);
            }
        }

        public void DestroyInstance()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            StopForShutdown();

            if (RootObject != null)
            {
                if (RootObject.activeSelf)
                {
                    RootObject.SetActive(false);
                }

                UnityEngine.Object.Destroy(RootObject);
            }
        }

        private void HandleAnyImpact(ArrowImpactInfo impact)
        {
            if (_isDisposed || _isShutdownBlocked)
            {
                return;
            }

            _onImpact?.Invoke(this, impact);
        }
    }
}

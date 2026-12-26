using System;
using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.Scoring;
using BowSimulator.Weapons;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BowSimulator.Tests.PlayMode.Extensions
{
    /// <summary>
    /// 실제 ArrowFlightController, 실제 표적 재질 Collider(ArrowSurfaceCollider),
    /// 공통 ScoreSession을 가짜 대체물 없이 연결하는 PlayMode 파이프라인 하네스.
    /// </summary>
    internal sealed class WeaponPipelineTestHarness : IDisposable
    {
        public const float TargetThicknessMeters = 0.25f;
        private const int MaxSimulationSteps = 2500;

        private readonly UnityPhysicsSegmentCaster _caster = new UnityPhysicsSegmentCaster(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene(), new ArrowSurfaceRegistry());
        private readonly List<Object> _ownedObjects = new List<Object>();
        private readonly ArrowFlightConfig _flightConfig;
        private readonly ArrowSurfaceMaterialData _targetMaterial;

        public ScoreSession ScoreSession { get; }
        public ArrowFlightConfig FlightConfig => _flightConfig;
        public ArrowSurfaceMaterialData TargetMaterial => _targetMaterial;

        public GameObject TargetObject { get; private set; }
        public BoxCollider TargetCollider { get; private set; }
        public TargetFace TargetFace { get; private set; }

        public WeaponPipelineTestHarness()
        {
            _flightConfig = ArrowFlightConfig.CreateDefault();
            _targetMaterial = ArrowSurfaceMaterialData.CreatePreset(ArrowSurfaceKind.Target);
            _ownedObjects.Add(_flightConfig);
            _ownedObjects.Add(_targetMaterial);
            ScoreSession = new ScoreSession();
        }

        /// <summary>
        /// 실제 TargetFace 치수와 ArrowSurfaceKind.Target 재질이 적용된 씬 표적을 생성하거나 재배치한다.
        /// frontFaceCenter는 표적 앞면(-Z 방향을 바라보는 면)의 월드 중심 좌표다.
        /// </summary>
        public void ConfigureTarget(int rangeMeters, Vector3 frontFaceCenter)
        {
            TargetFace = new TargetFace(rangeMeters);
            float diameter = TargetFace.BodyDiameter;

            if (TargetObject == null)
            {
                TargetObject = new GameObject($"PipelineTarget_{rangeMeters}m");
                TargetCollider = TargetObject.AddComponent<BoxCollider>();
                ArrowSurfaceCollider surface = TargetObject.AddComponent<ArrowSurfaceCollider>();
                surface.Initialize(
                    _caster.Registry,
                    _targetMaterial,
                    overrideThickness: false,
                    thicknessMeters: TargetThicknessMeters,
                    targetCollider: TargetCollider);
                _ownedObjects.Add(TargetObject);
            }
            else
            {
                TargetObject.name = $"PipelineTarget_{rangeMeters}m";
            }

            TargetCollider.size = new Vector3(diameter, diameter, TargetThicknessMeters);
            TargetObject.transform.position = frontFaceCenter + new Vector3(0f, 0f, TargetThicknessMeters * 0.5f);
            TargetObject.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
        }

        public void DestroyTargetIfPresent()
        {
            if (TargetObject != null)
            {
                Object.DestroyImmediate(TargetObject);
                TargetObject = null;
                TargetCollider = null;
                Physics.SyncTransforms();
            }
        }

        /// <summary>
        /// 무기 세션에서 생성된 실제 ArrowShotResult를 ArrowFlightController에 전달해
        /// 실제 물리 충돌과 공통 ScoreSession 기록까지 완주한다.
        /// </summary>
        public WeaponPipelineShotOutcome LaunchAndSimulateToScore(
            in ArrowShotResult shot,
            bool hasAssist = false,
            string arrowName = "PipelineArrow")
        {
            if (!shot.HasShot)
            {
                throw new InvalidOperationException("발사되지 않은 ArrowShotResult는 비행시킬 수 없습니다.");
            }

            ShotTicket ticket = new ShotTicket();
            ScoreSession.Launch(ticket, shot.TipPosition, hasAssist);

            GameObject arrowObj = new GameObject(arrowName);
            arrowObj.AddComponent<Rigidbody>();
            ArrowFlightController controller = arrowObj.AddComponent<ArrowFlightController>();
            controller.BindReferences(_caster, arrowObj.GetComponent<Rigidbody>(), arrowObj.GetComponentsInChildren<Collider>(true));
            controller.Configure(
                _flightConfig,
                useManualStepping: true,
                enableDynamicRigidbodyOnDrop: true,
                autoDestroyOnOutOfBoundsOrTimeout: false);
            _ownedObjects.Add(arrowObj);

            bool hasImpact = false;
            ArrowImpactInfo firstImpact = default;
            ArrowFlightEndInfo flightEnd = default;
            bool wasRecorded = false;
            ShotRecord recordedScore = default;

            void HandleAnyImpact(ArrowImpactInfo impact)
            {
                if (!hasImpact)
                {
                    hasImpact = true;
                    firstImpact = impact;
                }

                if (impact.Outcome == ArrowImpactOutcome.Ricochet)
                {
                    ticket.Rebound();
                }

                if (!wasRecorded
                    && TargetCollider != null
                    && impact.HitCollider == TargetCollider
                    && impact.SurfaceKind == ArrowSurfaceKind.Target)
                {
                    Vector3 frontNormal = -TargetObject.transform.forward;
                    if (Vector3.Dot(impact.HitNormal, frontNormal) > 0.5f)
                    {
                        Vector3 localHit = TargetObject.transform.InverseTransformPoint(impact.HitPoint);
                        Vector2 faceOffset = new Vector2(localHit.x, localHit.y);
                        ImpactKind impactKind = MapImpactKind(impact.Outcome);
                        if (ScoreSession.TryRecord(ticket, TargetFace, impact.HitPoint, faceOffset, impactKind))
                        {
                            wasRecorded = true;
                            recordedScore = ScoreSession.Recent(0);
                        }
                    }
                }
            }

            void HandleFlightEnded(ArrowFlightEndInfo endInfo)
            {
                flightEnd = endInfo;
            }

            controller.OnAnyImpact += HandleAnyImpact;
            controller.OnFlightEnded += HandleFlightEnded;

            try
            {
                controller.Launch(
                    shot.TipPosition,
                    shot.Direction,
                    shot.InitialSpeedMetersPerSecond,
                    shot.ArrowMassKg);

                int steps = 0;
                while (controller.IsFlying && steps < MaxSimulationSteps)
                {
                    controller.StepFlight(ArrowBallisticsConstants.StepSeconds);
                    steps++;
                }

                if (!wasRecorded)
                {
                    ticket.End();
                }
            }
            finally
            {
                controller.OnAnyImpact -= HandleAnyImpact;
                controller.OnFlightEnded -= HandleFlightEnded;
            }

            return new WeaponPipelineShotOutcome(
                shot,
                controller,
                hasImpact,
                firstImpact,
                flightEnd,
                wasRecorded,
                recordedScore);
        }

        /// <summary>
        /// 장애물 없는 공간에서 실제 ArrowFlightController를 지정 시간만큼 비행시켜
        /// 종단 촉 위치와 속도 벡터를 측정한다 (S8 이동 중 발사 궤적 비교용).
        /// </summary>
        public ArrowFlightController LaunchAndSimulateDuration(
            in ArrowShotResult shot,
            float durationSeconds,
            out Vector3 finalTipPosition,
            out Vector3 finalVelocity,
            string arrowName = "PipelineFreeFlightArrow")
        {
            if (!shot.HasShot)
            {
                throw new InvalidOperationException("발사되지 않은 ArrowShotResult는 비행시킬 수 없습니다.");
            }

            GameObject arrowObj = new GameObject(arrowName);
            ArrowFlightController controller = arrowObj.AddComponent<ArrowFlightController>();
            controller.BindReferences(_caster, arrowObj.GetComponent<Rigidbody>(), arrowObj.GetComponentsInChildren<Collider>(true));
            controller.Configure(
                _flightConfig,
                useManualStepping: true,
                enableDynamicRigidbodyOnDrop: false,
                autoDestroyOnOutOfBoundsOrTimeout: false);
            _ownedObjects.Add(arrowObj);

            controller.Launch(
                shot.TipPosition,
                shot.Direction,
                shot.InitialSpeedMetersPerSecond,
                shot.ArrowMassKg);

            int stepCount = Mathf.Max(1, Mathf.RoundToInt(durationSeconds / ArrowBallisticsConstants.StepSeconds));
            for (int i = 0; i < stepCount && controller.IsFlying; i++)
            {
                controller.StepFlight(ArrowBallisticsConstants.StepSeconds);
            }

            finalTipPosition = controller.CurrentTipPosition;
            finalVelocity = controller.CurrentVelocity;
            return controller;
        }

        public void Dispose()
        {
            for (int i = _ownedObjects.Count - 1; i >= 0; i--)
            {
                if (_ownedObjects[i] != null)
                {
                    Object.Destroy(_ownedObjects[i]);
                }
            }

            _ownedObjects.Clear();
            TargetObject = null;
            TargetCollider = null;
        }

        private static ImpactKind MapImpactKind(ArrowImpactOutcome outcome)
        {
            switch (outcome)
            {
                case ArrowImpactOutcome.Embed:
                    return ImpactKind.Stuck;
                case ArrowImpactOutcome.Ricochet:
                    return ImpactKind.Rebounded;
                default:
                    return ImpactKind.Dropped;
            }
        }
    }
}

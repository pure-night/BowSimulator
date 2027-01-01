using System;
using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

namespace BowSimulator.Projectiles
{
    /// <summary>
    /// 확정 명세 §4.3 조준 보조 3종(조준점, 궤적, 예상 착탄점)을 실제 비행과 동일한
    /// <see cref="ArrowTrajectoryPredictor"/>로 계산·표시한다.
    /// 막힘과 안전 잠금 중에는 세 가지 모두 숨기며, 실제 비행 파라미터를 변경하지 않는다 (B3, B4).
    /// </summary>
    internal sealed class ArrowAimAssistVisual : IDisposable
    {
        private const float MaxReticleDistanceMeters = 100f;
        private const float SurfaceVisualOffsetMeters = 0.004f;
        private const float ReticleRadiusMeters = 0.014f;
        private const float ImpactRingRadiusMeters = 0.032f;
        private const int RingSegments = 24;

        private readonly GameObject _rootObject;
        private const float GuideLength = 5.8f;
        private readonly LineRenderer _guide;
        private readonly LineRenderer _reticleRenderer;
        private readonly LineRenderer _trajectoryRenderer;
        private readonly LineRenderer _impactRingRenderer;
        private readonly Material _ownedFallbackMaterial;

        private readonly List<Vector3> _trajectoryBuffer = new List<Vector3>(640);
        private readonly Vector3[] _ringPoints = new Vector3[RingSegments + 1];
        private Vector3[] _trajectoryArrayBuffer = new Vector3[640];

        private bool _isShutdownBlocked;
        private bool _isDisposed;

        public bool IsReticleVisible { get; private set; }
        public bool HasReticleHit { get; private set; }
        public Vector3 ReticleHitPoint { get; private set; }

        public bool IsTrajectoryVisible { get; private set; }
        public int TrajectoryPointCount { get; private set; }
        public ArrowPredictionResult LastPrediction { get; private set; }

        public bool IsImpactMarkerVisible { get; private set; }
        public Vector3 ImpactMarkerPoint { get; private set; }

        private readonly IArrowSegmentCaster _caster;

        public ArrowAimAssistVisual(Transform parent, Material lineMaterial, IArrowSegmentCaster caster)
        {
            _caster = caster;
            _rootObject = new GameObject("ArrowAimAssist");
            _rootObject.transform.SetParent(parent, false);

            Material resolvedMaterial = lineMaterial;
            if (resolvedMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                {
                    shader = Shader.Find("Sprites/Default");
                }

                if (shader != null)
                {
                    _ownedFallbackMaterial = new Material(shader);
                    resolvedMaterial = _ownedFallbackMaterial;
                }
            }

            _guide = CreateLineRenderer("ShortGuide", _rootObject.transform, resolvedMaterial,
                0.003f, new Color(0.72f, 0.97f, 1f, 0.60f), false);
            _guide.positionCount = 3;
            var gradient = new Gradient();
            var mint = new Color(0.72f, 0.97f, 1f);
            gradient.SetKeys(new[] { new GradientColorKey(mint, 0f), new GradientColorKey(mint, 1f) },
                new[] { new GradientAlphaKey(0.60f, 0f), new GradientAlphaKey(0.48f, 0.65f),
                    new GradientAlphaKey(0f, 1f) });
            _guide.colorGradient = gradient;

            _reticleRenderer = CreateLineRenderer(
                "ReticleDot",
                _rootObject.transform,
                resolvedMaterial,
                width: 0.005f,
                color: new Color(0.95f, 0.98f, 1.0f, 0.90f),
                loop: true);

            _trajectoryRenderer = CreateLineRenderer(
                "TrajectoryArc",
                _rootObject.transform,
                resolvedMaterial,
                width: 0.0045f,
                color: new Color(0.55f, 0.90f, 1.0f, 0.72f),
                loop: false);

            _impactRingRenderer = CreateLineRenderer(
                "ImpactRing",
                _rootObject.transform,
                resolvedMaterial,
                width: 0.006f,
                color: new Color(1.0f, 0.85f, 0.30f, 0.92f),
                loop: true);

            HideAll();
        }

        public void UpdateAssist(
            in WeaponVisualPose weapon,
            ArrowAimAssistOptions options,
            ArrowFlightConfig flightConfig,
            float arrowMassKg,
            Collider[] ignoredColliders, bool showGuide)
        {
            if (_isDisposed || _isShutdownBlocked)
            {
                return;
            }

            // §4.3: 걸림·당김 상태가 아니거나, 막힘 또는 안전 잠금 중이면 세 가지 모두 숨긴다.
            if (!weapon.HasArrowNocked ||
                weapon.IsWallBlocked ||
                weapon.IsSafetyLocked ||
                (!showGuide && !options.IsAnyEnabled))
            {
                HideAll();
                return;
            }

            Vector3 tipPosition = weapon.ArrowTipPosition;
            Vector3 direction = weapon.ArrowDirection;
            if (!float.IsFinite(direction.sqrMagnitude) ||
                direction.sqrMagnitude < ArrowBallisticsConstants.MinValidVectorSqrMagnitude)
            {
                HideAll();
                return;
            }

            direction.Normalize();

            _guide.enabled = showGuide && weapon.DrawRatio >= BowInteractionConfig.FixedMinDrawRatio;
            if (_guide.enabled)
            {
                Vector3 end = tipPosition + direction * GuideLength;
                if (ArrowTrajectoryPredictor.TryPredictReticleHit(tipPosition, direction, GuideLength,
                    flightConfig, out var hit, segmentCaster: _caster, selfIgnoredColliders: ignoredColliders))
                    end = hit.HitPoint;
                _guide.SetPosition(0, tipPosition);
                _guide.SetPosition(1, Vector3.Lerp(tipPosition, end, 0.65f));
                _guide.SetPosition(2, end);
            }

            // 1) 조준점 (걸림·당김): 낙차 미반영 직선 첫 충돌점
            if (options.IsReticleEnabled &&
                ArrowTrajectoryPredictor.TryPredictReticleHit(
                    tipPosition,
                    direction,
                    MaxReticleDistanceMeters,
                    flightConfig,
                    out ArrowSegmentHit reticleHit,
                    segmentCaster: _caster,
                    selfIgnoredColliders: ignoredColliders))
            {
                HasReticleHit = true;
                ReticleHitPoint = reticleHit.HitPoint;
                IsReticleVisible = true;
                DrawSurfaceRing(_reticleRenderer, reticleHit.HitPoint, reticleHit.HitNormal, ReticleRadiusMeters);
                _reticleRenderer.enabled = true;
            }
            else
            {
                HasReticleHit = false;
                ReticleHitPoint = Vector3.zero;
                IsReticleVisible = false;
                _reticleRenderer.enabled = false;
            }

            // 2) 궤적 및 예상 착탄점 (당김 5% 이상): 실제 비행과 동일한 5ms 중점 적분·선분 충돌
            bool canShowBallisticAssist =
                (options.IsTrajectoryEnabled || options.IsImpactMarkerEnabled) &&
                weapon.DrawRatio >= BowInteractionConfig.FixedMinDrawRatio &&
                weapon.PredictedSpeedMetersPerSecond > 0f;

            if (!canShowBallisticAssist)
            {
                IsTrajectoryVisible = false;
                TrajectoryPointCount = 0;
                LastPrediction = default;
                IsImpactMarkerVisible = false;
                ImpactMarkerPoint = Vector3.zero;
                _trajectoryRenderer.enabled = false;
                _impactRingRenderer.enabled = false;
                return;
            }

            ArrowLaunchParams launchParams = new ArrowLaunchParams(
                tipPosition,
                direction,
                weapon.PredictedSpeedMetersPerSecond,
                arrowMassKg > 0f ? arrowMassKg : ArrowBallisticsConstants.DefaultArrowMassKg);

            List<Vector3> buffer = options.IsTrajectoryEnabled ? _trajectoryBuffer : null;
            ArrowPredictionResult prediction = ArrowTrajectoryPredictor.PredictTrajectory(
                launchParams,
                flightConfig,
                trajectoryPointBuffer: buffer,
                segmentCaster: _caster,
                selfIgnoredColliders: ignoredColliders);
            LastPrediction = prediction;

            if (options.IsTrajectoryEnabled && _trajectoryBuffer.Count >= 2)
            {
                int count = _trajectoryBuffer.Count;
                if (_trajectoryArrayBuffer.Length < count)
                {
                    _trajectoryArrayBuffer = new Vector3[count];
                }

                for (int i = 0; i < count; i++)
                {
                    _trajectoryArrayBuffer[i] = _trajectoryBuffer[i];
                }

                _trajectoryRenderer.positionCount = count;
                _trajectoryRenderer.SetPositions(_trajectoryArrayBuffer);
                _trajectoryRenderer.enabled = true;
                IsTrajectoryVisible = true;
                TrajectoryPointCount = count;
            }
            else
            {
                IsTrajectoryVisible = false;
                TrajectoryPointCount = 0;
                _trajectoryRenderer.enabled = false;
            }

            if (options.IsImpactMarkerEnabled && prediction.HasImpact)
            {
                IsImpactMarkerVisible = true;
                ImpactMarkerPoint = prediction.ImpactPoint;
                DrawSurfaceRing(
                    _impactRingRenderer,
                    prediction.ImpactPoint,
                    prediction.ImpactNormal,
                    ImpactRingRadiusMeters);
                _impactRingRenderer.enabled = true;
            }
            else
            {
                IsImpactMarkerVisible = false;
                ImpactMarkerPoint = Vector3.zero;
                _impactRingRenderer.enabled = false;
            }
        }

        public void HideAll()
        {
            _guide.enabled = false;
            IsReticleVisible = false;
            HasReticleHit = false;
            ReticleHitPoint = Vector3.zero;

            IsTrajectoryVisible = false;
            TrajectoryPointCount = 0;
            LastPrediction = default;

            IsImpactMarkerVisible = false;
            ImpactMarkerPoint = Vector3.zero;

            if (_reticleRenderer != null)
            {
                _reticleRenderer.enabled = false;
            }

            if (_trajectoryRenderer != null)
            {
                _trajectoryRenderer.enabled = false;
            }

            if (_impactRingRenderer != null)
            {
                _impactRingRenderer.enabled = false;
            }
        }

        /// <summary>
        /// T0 종료 차단: 조준 보조 표시를 즉시 숨기고 비활성화한다(실물 파괴는 Dispose 단일 소유).
        /// </summary>
        internal void StopForShutdown()
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            _isShutdownBlocked = true;
            HideAll();
            if (_rootObject != null && _rootObject.activeSelf)
            {
                _rootObject.SetActive(false);
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            StopForShutdown();
            if (_rootObject != null)
            {
                if (_rootObject.activeSelf)
                {
                    _rootObject.SetActive(false);
                }

                UnityEngine.Object.Destroy(_rootObject);
            }

            if (_ownedFallbackMaterial != null)
            {
                UnityEngine.Object.Destroy(_ownedFallbackMaterial);
            }
        }

        private void DrawSurfaceRing(LineRenderer renderer, Vector3 point, Vector3 normal, float radius)
        {
            Vector3 n = normal.sqrMagnitude >= ArrowBallisticsConstants.MinValidVectorSqrMagnitude
                ? normal.normalized
                : Vector3.up;
            Vector3 refAxis = Mathf.Abs(Vector3.Dot(n, Vector3.up)) < 0.99f ? Vector3.up : Vector3.right;
            Vector3 tangent = Vector3.Cross(refAxis, n).normalized;
            Vector3 bitangent = Vector3.Cross(n, tangent).normalized;
            Vector3 center = point + (n * SurfaceVisualOffsetMeters);

            float stepAngle = (Mathf.PI * 2f) / RingSegments;
            for (int i = 0; i <= RingSegments; i++)
            {
                float angle = stepAngle * i;
                Vector3 offset = (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * radius;
                _ringPoints[i] = center + offset;
            }

            renderer.positionCount = _ringPoints.Length;
            renderer.SetPositions(_ringPoints);
        }

        private static LineRenderer CreateLineRenderer(
            string name,
            Transform parent,
            Material material,
            float width,
            Color color,
            bool loop)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startColor = color;
            lr.endColor = color;
            if (material != null)
            {
                lr.sharedMaterial = material;
            }

            lr.enabled = false;
            return lr;
        }
    }
}

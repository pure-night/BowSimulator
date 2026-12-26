using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BowSimulator.Gear
{
    /// <summary>
    /// 장착 자리 고리(가능=실선 청백 고리, 사용 중=주황 고리 안 ✕)를 LineRenderer로 그립니다 (§2.6, §6.8).
    /// </summary>
    internal sealed class GearSlotRingVisual : IDisposable
    {
        private const int CircleSegments = 32;
        private const float RingRadiusMeters = 0.085f;
        private const float LineWidthMeters = 0.006f;

        private static readonly Color AvailableColor = new Color(0.75f, 0.94f, 1.0f, 0.95f);
        private static readonly Color OccupiedColor = new Color(1.0f, 0.55f, 0.15f, 0.95f);

        private readonly GameObject _root;
        private readonly LineRenderer _ringLine;
        private readonly LineRenderer _crossLineA;
        private readonly LineRenderer _crossLineB;
        private readonly Vector3[] _circlePoints = new Vector3[CircleSegments];
        private readonly Vector3[] _crossPointsA = new Vector3[2];
        private readonly Vector3[] _crossPointsB = new Vector3[2];

        private bool _isVisible;
        private bool _isOccupied;

        public bool IsVisible => _isVisible;
        public bool IsOccupied => _isOccupied;

        public GearSlotRingVisual(string name, Material lineMaterial, Transform parent)
        {
            _root = new GameObject(name);
            _root.transform.SetParent(parent, false);
            _ringLine = CreateLine(_root.transform, "Ring", lineMaterial, loop: true, CircleSegments);
            _crossLineA = CreateLine(_root.transform, "CrossA", lineMaterial, loop: false, 2);
            _crossLineB = CreateLine(_root.transform, "CrossB", lineMaterial, loop: false, 2);

            for (int i = 0; i < CircleSegments; i++)
            {
                float angle = (Mathf.PI * 2f * i) / CircleSegments;
                _circlePoints[i] = new Vector3(
                    Mathf.Cos(angle) * RingRadiusMeters,
                    Mathf.Sin(angle) * RingRadiusMeters,
                    0f);
            }

            float halfCross = RingRadiusMeters * 0.55f;
            _crossPointsA[0] = new Vector3(-halfCross, -halfCross, 0f);
            _crossPointsA[1] = new Vector3(halfCross, halfCross, 0f);
            _crossPointsB[0] = new Vector3(-halfCross, halfCross, 0f);
            _crossPointsB[1] = new Vector3(halfCross, -halfCross, 0f);

            _ringLine.SetPositions(_circlePoints);
            _crossLineA.SetPositions(_crossPointsA);
            _crossLineB.SetPositions(_crossPointsB);

            Hide();
        }

        public void Show(Vector3 worldCenter, Quaternion worldRotation, bool isOccupied)
        {
            if (_root == null)
            {
                return;
            }

            _root.transform.SetPositionAndRotation(worldCenter, worldRotation);
            Color color = isOccupied ? OccupiedColor : AvailableColor;

            if (!_isVisible || _isOccupied != isOccupied)
            {
                SetColor(_ringLine, color);
                SetColor(_crossLineA, OccupiedColor);
                SetColor(_crossLineB, OccupiedColor);
            }

            _ringLine.enabled = true;
            _crossLineA.enabled = isOccupied;
            _crossLineB.enabled = isOccupied;
            _isVisible = true;
            _isOccupied = isOccupied;
        }

        public void Hide()
        {
            if (_root == null)
            {
                return;
            }

            _ringLine.enabled = false;
            _crossLineA.enabled = false;
            _crossLineB.enabled = false;
            _isVisible = false;
            _isOccupied = false;
        }

        public void Dispose()
        {
            if (_root != null)
            {
                Object.Destroy(_root);
            }
        }

        private static LineRenderer CreateLine(
            Transform parent,
            string childName,
            Material material,
            bool loop,
            int positionCount)
        {
            GameObject obj = new GameObject(childName);
            obj.transform.SetParent(parent, false);
            LineRenderer line = obj.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = loop;
            line.positionCount = positionCount;
            line.startWidth = LineWidthMeters;
            line.endWidth = LineWidthMeters;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            if (material != null)
            {
                line.sharedMaterial = material;
            }

            return line;
        }

        private static void SetColor(LineRenderer line, Color color)
        {
            line.startColor = color;
            line.endColor = color;
        }
    }
}

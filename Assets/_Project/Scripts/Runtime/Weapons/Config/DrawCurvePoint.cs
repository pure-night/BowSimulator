using System;
using UnityEngine;

namespace BowSimulator.Weapons
{
    [Serializable]
    public struct DrawCurvePoint
    {
        [SerializeField] private float _drawRatio;
        [SerializeField] private float _forceRatio;

        public float DrawRatio => _drawRatio;
        public float ForceRatio => _forceRatio;

        public DrawCurvePoint(float drawRatio, float forceRatio)
        {
            _drawRatio = Mathf.Clamp01(drawRatio);
            _forceRatio = Mathf.Max(0f, forceRatio);
        }
    }
}

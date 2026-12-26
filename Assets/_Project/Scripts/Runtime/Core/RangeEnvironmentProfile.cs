using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace BowSimulator.Core
{
    public sealed class RangeEnvironmentProfile : ScriptableObject
    {
        [SerializeField] private Material _skybox;
        [SerializeField] private AmbientMode _ambientMode;
        [SerializeField] private float _ambientIntensity;
        [SerializeField] private Color _ambientSkyColor;
        [SerializeField] private Color _ambientEquatorColor;
        [SerializeField] private Color _ambientGroundColor;
        [SerializeField] private bool _isFogEnabled;
        [SerializeField] private FogMode _fogMode;
        [SerializeField] private Color _fogColor;
        [SerializeField] private float _fogStartDistance;
        [SerializeField] private float _fogEndDistance;

        public Material Skybox => _skybox;
        public AmbientMode AmbientMode => _ambientMode;
        public float AmbientIntensity => _ambientIntensity;
        public Color AmbientSkyColor => _ambientSkyColor;
        public Color AmbientEquatorColor => _ambientEquatorColor;
        public Color AmbientGroundColor => _ambientGroundColor;
        public bool IsFogEnabled => _isFogEnabled;
        public FogMode FogMode => _fogMode;
        public Color FogColor => _fogColor;
        public float FogStartDistance => _fogStartDistance;
        public float FogEndDistance => _fogEndDistance;

        public void Validate()
        {
            if (!_skybox) throw new InvalidOperationException(nameof(Skybox));
            if (_isFogEnabled && _fogMode == FogMode.Linear && !(_fogStartDistance < _fogEndDistance))
                throw new InvalidOperationException(nameof(FogEndDistance));
        }
    }
}

using UnityEngine;

namespace BowSimulator.Weapons
{
    [CreateAssetMenu(
        fileName = "WeaponProfile",
        menuName = "BowSimulator/Weapons/Weapon Profile")]
    public sealed class WeaponProfile : ScriptableObject
    {
        public const float ReferenceBodyDrawLengthMeters = 0.55f;
        public const float FixedArrowMassKg = 0.030f;
        public const float FixedArrowShaftRadiusMeters = 0.004f;
        public const float FixedMinFireDrawRatio = 0.05f;

        [Header("Identity")]
        [SerializeField] private string _weaponId = "longbow_mvp";

        [Header("Geometry (meters)")]
        [SerializeField] private float _totalLengthMeters = 1.70f;
        [SerializeField] private float _braceHeightMeters = 0.16f;
        [SerializeField] private float _restHeightMeters = 0.04f;
        [SerializeField] private float _restLateralOffsetMeters = 0.015f;
        [SerializeField] private float _arrowLengthMeters = 0.90f;
        [SerializeField] private float _arrowMassKg = FixedArrowMassKg;
        [SerializeField] private float _arrowShaftRadiusMeters = FixedArrowShaftRadiusMeters;

        [Header("Draw & Energy")]
        [SerializeField] private float _standardDrawLengthMeters = 0.55f;
        [SerializeField] private float _maxArrowEnergyJoules = 34.56f;
        [SerializeField] private float _peakDrawForceNewtons = 180.0f;
        [SerializeField] private bool _usesFixedLatchedEnergy = false;
        [SerializeField] private bool _usesTwoHandAlignment = true;
        [SerializeField] private DrawCurvePoint[] _drawForceCurve =
        {
            new DrawCurvePoint(0f, 0f),
            new DrawCurvePoint(1f, 1f)
        };

        public string WeaponId => _weaponId;
        public float TotalLengthMeters => _totalLengthMeters;
        public float BraceHeightMeters => _braceHeightMeters;
        public float RestHeightMeters => _restHeightMeters;
        public float RestLateralOffsetMeters => _restLateralOffsetMeters;
        public float ArrowLengthMeters => _arrowLengthMeters;
        public float ArrowMassKg => _arrowMassKg;
        public float ArrowShaftRadiusMeters => _arrowShaftRadiusMeters;
        public float StandardDrawLengthMeters => _standardDrawLengthMeters;
        public float MaxArrowEnergyJoules => _maxArrowEnergyJoules;
        public float PeakDrawForceNewtons => _peakDrawForceNewtons;
        public bool UsesFixedLatchedEnergy => _usesFixedLatchedEnergy;
        public bool UsesTwoHandAlignment => _usesTwoHandAlignment;
        public DrawCurvePoint[] DrawForceCurve => _drawForceCurve;

        public void Configure(
            string weaponId,
            float standardDrawLengthMeters,
            float maxArrowEnergyJoules,
            float peakDrawForceNewtons,
            DrawCurvePoint[] drawForceCurve,
            bool usesFixedLatchedEnergy = false,
            bool usesTwoHandAlignment = true,
            float totalLengthMeters = 1.70f,
            float braceHeightMeters = 0.16f,
            float restHeightMeters = 0.04f,
            float restLateralOffsetMeters = 0.015f,
            float arrowLengthMeters = 0.90f,
            float arrowMassKg = FixedArrowMassKg,
            float arrowShaftRadiusMeters = FixedArrowShaftRadiusMeters)
        {
            _weaponId = string.IsNullOrEmpty(weaponId) ? "weapon" : weaponId;
            _standardDrawLengthMeters = Mathf.Max(0.05f, standardDrawLengthMeters);
            _maxArrowEnergyJoules = Mathf.Max(0f, maxArrowEnergyJoules);
            _peakDrawForceNewtons = Mathf.Max(0f, peakDrawForceNewtons);
            _drawForceCurve = drawForceCurve != null && drawForceCurve.Length >= 2
                ? drawForceCurve
                : new[] { new DrawCurvePoint(0f, 0f), new DrawCurvePoint(1f, 1f) };
            _usesFixedLatchedEnergy = usesFixedLatchedEnergy;
            _usesTwoHandAlignment = usesTwoHandAlignment;
            _totalLengthMeters = Mathf.Max(0.3f, totalLengthMeters);
            _braceHeightMeters = Mathf.Max(0.02f, braceHeightMeters);
            _restHeightMeters = Mathf.Max(0f, restHeightMeters);
            _restLateralOffsetMeters = Mathf.Max(0f, restLateralOffsetMeters);
            _arrowLengthMeters = Mathf.Max(0.3f, arrowLengthMeters);
            _arrowMassKg = Mathf.Max(0.001f, arrowMassKg);
            _arrowShaftRadiusMeters = Mathf.Max(0.001f, arrowShaftRadiusMeters);
        }

        public static WeaponProfile CreateDefaultLongbow()
        {
            WeaponProfile profile = CreateInstance<WeaponProfile>();
            profile.Configure(
                weaponId: "longbow_mvp",
                standardDrawLengthMeters: 0.55f,
                maxArrowEnergyJoules: 34.56f,
                peakDrawForceNewtons: 180.0f,
                drawForceCurve: new[]
                {
                    new DrawCurvePoint(0f, 0f),
                    new DrawCurvePoint(1f, 1f)
                },
                usesFixedLatchedEnergy: false,
                usesTwoHandAlignment: true,
                totalLengthMeters: 1.70f,
                braceHeightMeters: 0.16f,
                restHeightMeters: 0.04f,
                restLateralOffsetMeters: 0.015f,
                arrowLengthMeters: 0.90f,
                arrowMassKg: FixedArrowMassKg,
                arrowShaftRadiusMeters: FixedArrowShaftRadiusMeters);
            return profile;
        }

        public float ComputePersonalMaxDrawMeters(float personalMaxDrawMeters)
        {
            float clampedPersonal = Mathf.Clamp(
                personalMaxDrawMeters,
                BowInteractionConfig.MinPersonalMaxDrawMeters,
                BowInteractionConfig.MaxPersonalMaxDrawMeters);
            float bodyScale = clampedPersonal / ReferenceBodyDrawLengthMeters;
            return _standardDrawLengthMeters * bodyScale;
        }

        public float EvaluateForceRatio(float drawRatio)
        {
            float x = Mathf.Clamp01(drawRatio);
            if (_drawForceCurve == null || _drawForceCurve.Length < 2)
            {
                return x;
            }

            if (x <= _drawForceCurve[0].DrawRatio)
            {
                return _drawForceCurve[0].ForceRatio;
            }

            int lastIndex = _drawForceCurve.Length - 1;
            if (x >= _drawForceCurve[lastIndex].DrawRatio)
            {
                return _drawForceCurve[lastIndex].ForceRatio;
            }

            for (int i = 0; i < lastIndex; i++)
            {
                DrawCurvePoint a = _drawForceCurve[i];
                DrawCurvePoint b = _drawForceCurve[i + 1];
                if (x >= a.DrawRatio && x <= b.DrawRatio)
                {
                    float span = b.DrawRatio - a.DrawRatio;
                    if (span <= 1e-6f)
                    {
                        return b.ForceRatio;
                    }

                    float t = (x - a.DrawRatio) / span;
                    return Mathf.Lerp(a.ForceRatio, b.ForceRatio, t);
                }
            }

            return _drawForceCurve[lastIndex].ForceRatio;
        }

        public float ComputeTotalCurveArea()
        {
            return ComputeAreaUpTo(1f);
        }

        public float EvaluateEnergyRatio(float drawRatio)
        {
            float x = Mathf.Clamp01(drawRatio);
            if (x <= 0f)
            {
                return 0f;
            }

            if (_drawForceCurve == null || _drawForceCurve.Length < 2)
            {
                return x * x;
            }

            float totalArea = ComputeAreaUpTo(1f);
            if (totalArea <= 1e-7f)
            {
                return 0f;
            }

            float partialArea = ComputeAreaUpTo(x);
            return Mathf.Clamp01(partialArea / totalArea);
        }

        public float EvaluateEnergyJoules(float drawRatio)
        {
            if (_usesFixedLatchedEnergy)
            {
                return _maxArrowEnergyJoules;
            }

            return _maxArrowEnergyJoules * EvaluateEnergyRatio(drawRatio);
        }

        public float EvaluateInitialSpeedMetersPerSecond(float drawRatio)
        {
            float energy = EvaluateEnergyJoules(drawRatio);
            if (energy <= 0f || _arrowMassKg <= 0f)
            {
                return 0f;
            }

            return Mathf.Sqrt(2f * energy / _arrowMassKg);
        }

        public Vector3 GetLocalRestingNockPosition()
        {
            return new Vector3(0f, _restHeightMeters, -_braceHeightMeters);
        }

        public Vector3 GetLocalDrawnNockPosition(float drawDistanceMeters)
        {
            float clampedDraw = Mathf.Max(0f, drawDistanceMeters);
            return new Vector3(0f, _restHeightMeters, -(_braceHeightMeters + clampedDraw));
        }

        public Vector3 GetLocalArrowRestPosition(NockSide nockSide)
        {
            float sideSign = nockSide == NockSide.Left ? -1f : (nockSide == NockSide.Right ? 1f : 0f);
            return new Vector3(sideSign * _restLateralOffsetMeters, _restHeightMeters, 0f);
        }

        private float ComputeAreaUpTo(float targetX)
        {
            float clampedX = Mathf.Clamp01(targetX);
            if (clampedX <= 0f)
            {
                return 0f;
            }

            if (_drawForceCurve == null || _drawForceCurve.Length < 2)
            {
                return 0.5f * clampedX * clampedX;
            }

            float area = 0f;
            int lastIndex = _drawForceCurve.Length - 1;
            for (int i = 0; i < lastIndex; i++)
            {
                DrawCurvePoint a = _drawForceCurve[i];
                DrawCurvePoint b = _drawForceCurve[i + 1];
                if (clampedX <= a.DrawRatio)
                {
                    break;
                }

                float segEnd = Mathf.Min(clampedX, b.DrawRatio);
                float dx = segEnd - a.DrawRatio;
                if (dx <= 0f)
                {
                    continue;
                }

                float span = b.DrawRatio - a.DrawRatio;
                float endForce = span > 1e-6f
                    ? Mathf.Lerp(a.ForceRatio, b.ForceRatio, dx / span)
                    : b.ForceRatio;
                area += 0.5f * (a.ForceRatio + endForce) * dx;

                if (clampedX <= b.DrawRatio)
                {
                    break;
                }
            }

            return area;
        }
    }
}

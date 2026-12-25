using UnityEngine;

namespace BowSimulator.Flight
{
    /// <summary>
    /// 재질별 충돌 판정 수치의 불변 값 표현 (§4.4).
    /// 런타임에서는 <see cref="ArrowSurfaceMaterialData"/> ScriptableObject에서 변환해 사용한다.
    /// </summary>
    public readonly struct ArrowSurfaceMaterialSpec
    {
        public ArrowSurfaceKind SurfaceKind { get; }
        public float DropEnergyThresholdJoules { get; }
        public bool AlwaysRicochet { get; }
        public float RicochetAngleThresholdDegrees { get; }
        public bool CanPenetrate { get; }
        public float DefaultThicknessMeters { get; }
        public float PenetrationCostJoulesPerCm { get; }
        public float PenetrationExtraMarginJoules { get; }
        public float EmbedDepthCmPerJoule { get; }
        public bool UseCosineForEmbedDepth { get; }
        public float MinEmbedDepthCm { get; }
        public float MaxEmbedDepthCm { get; }
        public float TangentialRestitution { get; }
        public float NormalRestitution { get; }

        public ArrowSurfaceMaterialSpec(
            ArrowSurfaceKind surfaceKind,
            float dropEnergyThresholdJoules,
            bool alwaysRicochet,
            float ricochetAngleThresholdDegrees,
            bool canPenetrate,
            float defaultThicknessMeters,
            float penetrationCostJoulesPerCm,
            float penetrationExtraMarginJoules,
            float embedDepthCmPerJoule,
            bool useCosineForEmbedDepth,
            float minEmbedDepthCm,
            float maxEmbedDepthCm,
            float tangentialRestitution,
            float normalRestitution)
        {
            SurfaceKind = surfaceKind;
            DropEnergyThresholdJoules = Mathf.Max(0f, dropEnergyThresholdJoules);
            AlwaysRicochet = alwaysRicochet;
            RicochetAngleThresholdDegrees = Mathf.Clamp(ricochetAngleThresholdDegrees, 0f, 90f);
            CanPenetrate = canPenetrate;
            DefaultThicknessMeters = Mathf.Max(0.001f, defaultThicknessMeters);
            PenetrationCostJoulesPerCm = Mathf.Max(0f, penetrationCostJoulesPerCm);
            PenetrationExtraMarginJoules = Mathf.Max(0f, penetrationExtraMarginJoules);
            EmbedDepthCmPerJoule = Mathf.Max(0f, embedDepthCmPerJoule);
            UseCosineForEmbedDepth = useCosineForEmbedDepth;
            MinEmbedDepthCm = Mathf.Max(0f, minEmbedDepthCm);
            MaxEmbedDepthCm = Mathf.Max(MinEmbedDepthCm, maxEmbedDepthCm);
            TangentialRestitution = Mathf.Clamp01(tangentialRestitution);
            NormalRestitution = Mathf.Clamp01(normalRestitution);
        }

        /// <summary>
        /// 확정 명세 §4.4 시작값과 일치하는 5종 재질 프리셋을 생성한다.
        /// </summary>
        public static ArrowSurfaceMaterialSpec CreatePreset(ArrowSurfaceKind kind)
        {
            switch (kind)
            {
                case ArrowSurfaceKind.Target:
                    return new ArrowSurfaceMaterialSpec(
                        surfaceKind: ArrowSurfaceKind.Target,
                        dropEnergyThresholdJoules: 1.0f,
                        alwaysRicochet: false,
                        ricochetAngleThresholdDegrees: 80.0f,
                        canPenetrate: false,
                        defaultThicknessMeters: 0.25f,
                        penetrationCostJoulesPerCm: 0f,
                        penetrationExtraMarginJoules: 0f,
                        embedDepthCmPerJoule: 0.55f,
                        useCosineForEmbedDepth: true,
                        minEmbedDepthCm: 2.0f,
                        maxEmbedDepthCm: 20.0f,
                        tangentialRestitution: 0.70f,
                        normalRestitution: 0.20f);

                case ArrowSurfaceKind.ThickWoodBox:
                    return new ArrowSurfaceMaterialSpec(
                        surfaceKind: ArrowSurfaceKind.ThickWoodBox,
                        dropEnergyThresholdJoules: 4.0f,
                        alwaysRicochet: false,
                        ricochetAngleThresholdDegrees: 50.0f,
                        canPenetrate: false,
                        defaultThicknessMeters: 0.60f,
                        penetrationCostJoulesPerCm: 0f,
                        penetrationExtraMarginJoules: 0f,
                        embedDepthCmPerJoule: 0.12f,
                        useCosineForEmbedDepth: true,
                        minEmbedDepthCm: 1.0f,
                        maxEmbedDepthCm: 5.0f,
                        tangentialRestitution: 0.60f,
                        normalRestitution: 0.25f);

                case ArrowSurfaceKind.ThinWoodBoard:
                    return new ArrowSurfaceMaterialSpec(
                        surfaceKind: ArrowSurfaceKind.ThinWoodBoard,
                        dropEnergyThresholdJoules: 4.0f,
                        alwaysRicochet: false,
                        ricochetAngleThresholdDegrees: 60.0f,
                        canPenetrate: true,
                        defaultThicknessMeters: 0.01f,
                        penetrationCostJoulesPerCm: 10.0f,
                        penetrationExtraMarginJoules: 2.0f,
                        embedDepthCmPerJoule: 0.50f,
                        useCosineForEmbedDepth: false,
                        minEmbedDepthCm: 1.5f,
                        maxEmbedDepthCm: 6.0f,
                        tangentialRestitution: 0.60f,
                        normalRestitution: 0.25f);

                case ArrowSurfaceKind.SoilGrass:
                    return new ArrowSurfaceMaterialSpec(
                        surfaceKind: ArrowSurfaceKind.SoilGrass,
                        dropEnergyThresholdJoules: 2.0f,
                        alwaysRicochet: false,
                        ricochetAngleThresholdDegrees: 70.0f,
                        canPenetrate: false,
                        defaultThicknessMeters: 1.0f,
                        penetrationCostJoulesPerCm: 0f,
                        penetrationExtraMarginJoules: 0f,
                        embedDepthCmPerJoule: 0.60f,
                        useCosineForEmbedDepth: true,
                        minEmbedDepthCm: 3.0f,
                        maxEmbedDepthCm: 20.0f,
                        tangentialRestitution: 0.60f,
                        normalRestitution: 0.15f);

                case ArrowSurfaceKind.StoneMetal:
                default:
                    return new ArrowSurfaceMaterialSpec(
                        surfaceKind: ArrowSurfaceKind.StoneMetal,
                        dropEnergyThresholdJoules: 3.0f,
                        alwaysRicochet: true,
                        ricochetAngleThresholdDegrees: 0.0f,
                        canPenetrate: false,
                        defaultThicknessMeters: 0.80f,
                        penetrationCostJoulesPerCm: 0f,
                        penetrationExtraMarginJoules: 0f,
                        embedDepthCmPerJoule: 0.0f,
                        useCosineForEmbedDepth: true,
                        minEmbedDepthCm: 0.0f,
                        maxEmbedDepthCm: 0.0f,
                        tangentialRestitution: 0.70f,
                        normalRestitution: 0.35f);
            }
        }
    }
}

using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Weapons
{
    internal static class PlayModeF1ProfileFactory
    {
        public static WeaponProfile CreateLetOffTestProfile()
        {
            WeaponProfile profile = ScriptableObject.CreateInstance<WeaponProfile>();
            profile.Configure(
                weaponId: "f1_letoff_playmode",
                standardDrawLengthMeters: 0.50f,
                maxArrowEnergyJoules: 45.0f,
                peakDrawForceNewtons: 220.0f,
                drawForceCurve: new[]
                {
                    new DrawCurvePoint(0.00f, 0.00f),
                    new DrawCurvePoint(0.15f, 0.55f),
                    new DrawCurvePoint(0.35f, 1.00f),
                    new DrawCurvePoint(0.65f, 1.00f),
                    new DrawCurvePoint(0.80f, 0.60f),
                    new DrawCurvePoint(0.92f, 0.25f),
                    new DrawCurvePoint(1.00f, 0.25f)
                },
                usesFixedLatchedEnergy: false,
                usesTwoHandAlignment: true);
            return profile;
        }
    }
}

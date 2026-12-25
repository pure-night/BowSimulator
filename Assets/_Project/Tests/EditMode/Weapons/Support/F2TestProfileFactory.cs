using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Weapons
{
    internal static class F2TestProfileFactory
    {
        public static WeaponProfile CreateLatchedTestProfile()
        {
            WeaponProfile profile = ScriptableObject.CreateInstance<WeaponProfile>();
            profile.Configure(
                weaponId: "f2_latched_test",
                standardDrawLengthMeters: 0.40f,
                maxArrowEnergyJoules: 50.0f,
                peakDrawForceNewtons: 300.0f,
                drawForceCurve: new[]
                {
                    new DrawCurvePoint(0f, 0f),
                    new DrawCurvePoint(1f, 1f)
                },
                usesFixedLatchedEnergy: true,
                usesTwoHandAlignment: false);
            return profile;
        }
    }
}

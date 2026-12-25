using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Weapons
{
    internal static class PlayModeF2ProfileFactory
    {
        public static WeaponProfile CreateLatchedTestProfile()
        {
            WeaponProfile profile = ScriptableObject.CreateInstance<WeaponProfile>();
            profile.Configure(
                weaponId: "f2_latched_playmode",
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

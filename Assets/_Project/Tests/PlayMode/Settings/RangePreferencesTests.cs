using System;
using BowSimulator.Settings;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Settings
{
    public sealed class RangePreferencesTests
    {
        [Test]
        public void A9_ReloadsElevenOptionsAndRecoversOnlyCorruptedValue()
        {
            string prefix = Guid.NewGuid().ToString("N") + ".";
            int[] values = { 1, 1, 0, 1, 70, 1, 1, 1, 75, 60, 20 };
            try
            {
                var preferences = new RangePreferences(prefix);
                Assert.That(RangePreferences.Count, Is.EqualTo(values.Length));
                for (int i = 0; i < values.Length; i++)
                    Assert.That(preferences.Set((RangeOption)i, values[i]), Is.True);
                Assert.That(preferences.Set(RangeOption.DrawCentimeters, 44), Is.False);
                Assert.That(preferences.Set(RangeOption.DrawCentimeters, 71), Is.False);
                Assert.That(preferences.Set(RangeOption.ControllerOpacity, 22), Is.False);
                preferences.Save();
                var loaded = new RangePreferences(prefix);
                for (int i = 0; i < values.Length; i++)
                    Assert.That(loaded[(RangeOption)i], Is.EqualTo(values[i]));

                PlayerPrefs.SetString(prefix + "opacity.body", "broken");
                PlayerPrefs.SetString(prefix + "draw.maxCm", "71");
                loaded = new RangePreferences(prefix);
                values[(int)RangeOption.BodyOpacity] = 25;
                values[(int)RangeOption.DrawCentimeters] = 55;
                for (int i = 0; i < values.Length; i++)
                    Assert.That(loaded[(RangeOption)i], Is.EqualTo(values[i]));
            }
            finally
            {
                for (int i = 0; i < values.Length; i++)
                    PlayerPrefs.DeleteKey(prefix + RangePreferences.Key((RangeOption)i));
                PlayerPrefs.Save();
            }
        }
    }
}

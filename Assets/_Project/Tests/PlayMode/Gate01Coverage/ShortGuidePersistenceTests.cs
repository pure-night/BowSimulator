using System;
using System.Collections;
using System.Linq;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>R0-B4 기존 11개 설정과 따로 둔 초반선 키의 저장, 예약, 손상 격리입니다.</summary>
    public sealed class ShortGuidePersistenceTests
    {
        private const string RestartPhaseVariable = "GATE01_RESTART_PHASE";
        private const string RestartPrefix = "Gate01Restart.";
        private static readonly int[] Changed = { 1, 1, 1, 1, 60, 1, 1, 1, 75, 40, 70 };
        private UserSettingsSnapshot _userSettings;
        private string _prefix;

        [SetUp]
        public void SetUp()
        {
            _userSettings = new UserSettingsSnapshot();
            _prefix = "Gate01." + Guid.NewGuid().ToString("N") + ".";
        }

        [TearDown]
        public void TearDown()
        {
            Delete(_prefix);
            _userSettings.AssertUnchanged();
        }

        private static void Delete(string prefix)
        {
            foreach (string key in UserSettingsSnapshot.Keys()) PlayerPrefs.DeleteKey(prefix + key);
            PlayerPrefs.Save();
        }

        private static double SaveAt(RangePreferences preferences) => FlowProbe.Read<double>(preferences, "_saveAt");

        private static void ChangeAll(RangePreferences preferences)
        {
            Assert.AreEqual(Changed.Length, RangePreferences.Count);
            for (int i = 0; i < Changed.Length; i++)
            {
                Assert.AreNotEqual(Changed[i], preferences[(RangeOption)i], "기본값과 다른 값으로 시험해야 합니다.");
                Assert.IsTrue(preferences.Set((RangeOption)i, Changed[i]));
            }
            preferences.SetShortGuide(false);
        }

        private static void AssertAllChanged(RangePreferences preferences, int exceptIndex = -1)
        {
            for (int i = 0; i < Changed.Length; i++)
                if (i != exceptIndex) Assert.AreEqual(Changed[i], preferences[(RangeOption)i], ((RangeOption)i).ToString());
        }

        [Test]
        public void GuideHasItsOwnKeyOutsideTheElevenOptions()
        {
            Assert.AreEqual(11, RangePreferences.Count);
            Assert.AreEqual("guide.shortLine", RangePreferences.GuideKey);
            Assert.AreEqual(12, UserSettingsSnapshot.Keys().Distinct().Count());
            var fresh = new RangePreferences(_prefix);
            Assert.IsTrue(fresh.ShowShortGuide);
            Assert.IsFalse(fresh.HasAssist);
        }

        [Test]
        public void ElevenOptionsAndGuideSurviveARestart()
        {
            // 기본 실행은 한 프로세스에서 두 단계를 모두 확인한다. 환경 변수를 주면 Unity를 껐다 켜며 나눠 확인한다.
            string phase = Environment.GetEnvironmentVariable(RestartPhaseVariable);
            bool canWrite = phase != "verify";
            bool canVerify = phase != "write";
            if (canWrite)
            {
                Delete(RestartPrefix);
                var written = new RangePreferences(RestartPrefix);
                ChangeAll(written);
                written.Save();
            }
            TestContext.WriteLine($"재시작 단계={phase ?? "한 프로세스"}, 저장={canWrite}, 확인={canVerify}");
            if (!canVerify) return;
            try
            {
                var loaded = new RangePreferences(RestartPrefix);
                AssertAllChanged(loaded);
                Assert.IsFalse(loaded.ShowShortGuide);
            }
            finally
            {
                Delete(RestartPrefix);
            }
        }

        [TestCase("")]
        [TestCase("garbage")]
        [TestCase("2")]
        [TestCase("-1")]
        public void BrokenGuideValueRestoresOnlyTheGuide(string broken)
        {
            var preferences = new RangePreferences(_prefix);
            ChangeAll(preferences);
            PlayerPrefs.SetString(_prefix + RangePreferences.GuideKey, broken);
            PlayerPrefs.Save();
            var loaded = new RangePreferences(_prefix);
            Assert.IsTrue(loaded.ShowShortGuide);
            AssertAllChanged(loaded);
        }

        [Test]
        public void BrokenOptionRestoresOnlyThatOption([Values] RangeOption option, [Values("", "garbage", "9999")] string broken)
        {
            var defaults = new RangePreferences(null);
            var preferences = new RangePreferences(_prefix);
            ChangeAll(preferences);
            PlayerPrefs.SetString(_prefix + RangePreferences.Key(option), broken);
            PlayerPrefs.Save();
            var loaded = new RangePreferences(_prefix);
            Assert.AreEqual(defaults[option], loaded[option]);
            AssertAllChanged(loaded, (int)option);
            Assert.IsFalse(loaded.ShowShortGuide, "초반선 값은 다른 항목의 손상에 영향을 받지 않아야 합니다.");
        }

        [Test]
        public void ChangeWritesImmediatelyAndReservesTheSave()
        {
            var preferences = new RangePreferences(_prefix);
            preferences.SetShortGuide(true);
            Assert.IsFalse(PlayerPrefs.HasKey(_prefix + RangePreferences.GuideKey), "같은 값은 쓰지 않습니다.");
            Assert.IsTrue(double.IsPositiveInfinity(SaveAt(preferences)));

            double before = Time.realtimeSinceStartupAsDouble;
            preferences.SetShortGuide(false);
            double after = Time.realtimeSinceStartupAsDouble;
            Assert.AreEqual("0", PlayerPrefs.GetString(_prefix + RangePreferences.GuideKey));
            Assert.That(SaveAt(preferences), Is.InRange(before + 0.75, after + 0.75));
        }

        [UnityTest]
        public IEnumerator LaterChangesKeepTheEarlierReservation([Values] bool isGuideFirst)
        {
            var preferences = new RangePreferences(_prefix);
            if (isGuideFirst) preferences.SetShortGuide(false);
            else preferences.Set(RangeOption.Haptics, 75);
            double reserved = SaveAt(preferences);
            yield return new WaitForSecondsRealtime(0.2f);
            if (isGuideFirst) preferences.Set(RangeOption.Haptics, 75);
            else preferences.SetShortGuide(false);
            Assert.AreEqual(reserved, SaveAt(preferences));
            preferences.SaveIfDue();
            Assert.AreEqual(reserved, SaveAt(preferences), "예약 시각 전에는 저장하지 않습니다.");
            while (Time.realtimeSinceStartupAsDouble < reserved) yield return null;
            Assert.AreEqual(reserved, SaveAt(preferences), "시각이 지나도 다음 갱신 전에는 저장하지 않습니다.");
            preferences.SaveIfDue();
            Assert.IsTrue(double.IsPositiveInfinity(SaveAt(preferences)));
            var loaded = new RangePreferences(_prefix);
            Assert.IsFalse(loaded.ShowShortGuide);
            Assert.AreEqual(75, loaded[RangeOption.Haptics]);
        }

        [Test]
        public void UnsavedPreferencesNeverTouchStorage()
        {
            var preferences = new RangePreferences(null);
            preferences.SetShortGuide(false);
            Assert.IsFalse(preferences.ShowShortGuide);
            Assert.IsTrue(double.IsPositiveInfinity(SaveAt(preferences)));
            _userSettings.AssertUnchanged();
        }
    }
}

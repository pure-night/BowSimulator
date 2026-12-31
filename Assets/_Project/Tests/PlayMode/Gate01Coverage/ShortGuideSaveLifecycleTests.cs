using System;
using System.Collections;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Core;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>R0-B4 실제 게임 흐름에서 초반선을 바꾼 뒤 저장되는 시점입니다.</summary>
    public sealed class ShortGuideSaveLifecycleTests : RangeSceneTest
    {
        private readonly string _prefix = "Gate01Scene." + Guid.NewGuid().ToString("N") + ".";

        protected override string PreferencePrefix => _prefix;

        private bool IsReserved => !double.IsPositiveInfinity(FlowProbe.Read<double>(Options, "_saveAt"));

        [TearDown]
        public void DeleteKeys()
        {
            foreach (string key in UserSettingsSnapshot.Keys()) PlayerPrefs.DeleteKey(_prefix + key);
            PlayerPrefs.Save();
        }

        private void HideGuide()
        {
            Options.SetShortGuide(false);
            Assert.IsTrue(IsReserved);
        }

        private void AssertSaved()
        {
            Assert.IsFalse(IsReserved);
            Assert.IsFalse(new RangePreferences(_prefix).ShowShortGuide);
        }

        [UnityTest]
        public IEnumerator FirstTickAfterTheReservationSaves()
        {
            Aim(HandSide.Right, false);
            HideGuide();
            Aim(HandSide.Right, false);
            Assert.IsTrue(IsReserved, "0.75초 전에는 저장하지 않습니다.");
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsTrue(IsReserved, "갱신이 없으면 저장하지 않습니다.");
            Aim(HandSide.Right, false);
            AssertSaved();
        }

        [Test]
        public void PauseSavesWithoutWaiting()
        {
            HideGuide();
            Game.SendMessage("OnApplicationPause", true);
            AssertSaved();
        }

        [Test]
        public void QuitSavesWithoutWaiting()
        {
            HideGuide();
            Game.SendMessage("OnApplicationQuit");
            AssertSaved();
        }

        [Test]
        public void DisposeSavesWithoutWaiting()
        {
            HideGuide();
            Game.Dispose();
            AssertSaved();
        }
    }
}

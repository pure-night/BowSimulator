using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Core;
using BowSimulator.UI;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Unit1Scope
{
    /// <summary>§7.3.1: 메뉴 조작의 콜백 안에서 패널이 분리되면 진행 중이던 Tick도 그 뒤로는 상태를 쓰지 않습니다.</summary>
    public sealed class SettingsPanelShutdownPlayModeTests
    {
        private static readonly Vector3 DrawPlusOffset = new Vector3(-0.036f, -0.188f, 0f);
        private static readonly Vector3 RecallBowOffset = new Vector3(-0.219f, -0.376f, 0f);
        private GameObject _parent;
        private Font _font;

        [SetUp]
        public void SetUp()
        {
            _parent = new GameObject("Panel shutdown test");
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 42);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_parent);
            Object.Destroy(_font);
        }

        [Test]
        public void CallbackDetachesPanel_RunningTickWritesNothingAfterwards(
            [Values] bool isRecall, [Values] bool isDetaching)
        {
            var preferences = new RangePreferences(null);
            var panel = new SettingsPanel(_parent.transform, _font, null, preferences);
            var pressed = FlowProbe.Read<bool[]>(panel, "_isPressed");
            var eye = new Pose(Vector3.up * 1.6f, Quaternion.identity);
            var hand = new Pose(eye.position + (isRecall ? RecallBowOffset : DrawPlusOffset), Quaternion.identity);
            bool[] atCallback = null;
            int calls = 0;
            void HandleAction()
            {
                calls++;
                if (isDetaching) panel.Detach();
                atCallback = (bool[])pressed.Clone();
            }
            preferences.OnChanged += _ => HandleAction();
            panel.OnRecall += _ => HandleAction();

            panel.Tick(eye, true, hand, hand, false, true, false, false);
            panel.Tick(eye, false, hand, hand, false, true, false, false);
            Assert.IsTrue(panel.IsOpen);
            CollectionAssert.AreEqual(new[] { true, false }, pressed);

            // 왼손은 복귀(참→거짓), 오른손은 누름(거짓→참)이므로 정상 Tick은 두 칸을 모두 새로 쓴다.
            panel.Tick(eye, false, hand, hand, true, true, false, true);

            Assert.AreEqual(1, calls);
            Assert.AreEqual(isRecall ? 55 : 56, preferences[RangeOption.DrawCentimeters]);
            CollectionAssert.AreEqual(new[] { true, false }, atCallback);
            CollectionAssert.AreEqual(isDetaching ? atCallback : new[] { false, true }, pressed,
                "콜백 뒤 눌림 상태 쓰기");
            panel.Detach();
        }
    }
}

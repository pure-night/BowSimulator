using System.Linq;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>C3: 점수판의 보조 표시는 발사 순간의 설정으로 고정되고 초반선은 세지 않습니다.</summary>
    public sealed class ShotSettingSnapshotTests : RangeSceneTest
    {
        private static readonly RangeOption[] Assists = { RangeOption.Reticle, RangeOption.Trajectory, RangeOption.Impact };

        private string[] BoardTexts()
        {
            object flow = FlowProbe.Read<object>(Game, "_game");
            object board = FlowProbe.Read<object>(FlowProbe.Read<object>(flow, "_ui"), "_board");
            return new[]
            {
                FlowProbe.Read<Text>(board, "_kind").text,
                FlowProbe.Read<Text[,]>(board, "_rows")[0, 4].text
            };
        }

        private void AssertRecord(bool hasAssist)
        {
            Assert.AreEqual(1, Game.Score.Entries);
            Assert.AreEqual(hasAssist, Game.Score.Recent(0).HasAssist);
            foreach (string text in BoardTexts()) Assert.AreEqual(hasAssist, text.Contains("보조"), text);
        }

        [Test]
        public void AssistTurnedOffAfterReleaseIsStillRecorded(
            [Values(RangeOption.Reticle, RangeOption.Trajectory, RangeOption.Impact)] RangeOption option)
        {
            Options.Set(option, 1);
            Options.SetShortGuide(false);
            DrawBow(out Vector3 bow, out Vector3 pull);
            Assert.IsTrue(Step(bow, pull, 1f, 0f).Shot.HasShot);
            Options.Set(option, 0);
            Options.SetShortGuide(true);
            Assert.AreEqual(0, Game.Score.Entries, "아직 날아가는 중이어야 합니다.");
            Game.Arrows.StepSimulation(0.2f);
            AssertRecord(true);
        }

        [Test]
        public void AssistTurnedOnAfterReleaseIsNotRecorded([Values] bool isGuideShown)
        {
            Options.SetShortGuide(isGuideShown);
            DrawBow(out Vector3 bow, out Vector3 pull);
            Assert.IsTrue(Step(bow, pull, 1f, 0f).Shot.HasShot);
            foreach (var option in Assists) Options.Set(option, 1);
            Options.SetShortGuide(!isGuideShown);
            Assert.AreEqual(0, Game.Score.Entries, "아직 날아가는 중이어야 합니다.");
            Game.Arrows.StepSimulation(0.2f);
            AssertRecord(false);
            // 기록된 뒤에 바꿔도 그대로다.
            foreach (var option in Assists.Reverse()) Options.Set(option, 0);
            Options.SetShortGuide(isGuideShown);
            Step(bow, pull, 1f, 0f);
            AssertRecord(false);
        }

        [Test]
        public void SettingAtReleaseWinsOverTheSettingWhileDrawing([Values] bool hasAssistAtRelease)
        {
            Options.Set(RangeOption.Reticle, hasAssistAtRelease ? 0 : 1);
            DrawBow(out Vector3 bow, out Vector3 pull);
            Options.Set(RangeOption.Reticle, hasAssistAtRelease ? 1 : 0);
            Assert.IsTrue(Step(bow, pull, 1f, 0f).Shot.HasShot);
            Game.Arrows.StepSimulation(0.2f);
            AssertRecord(hasAssistAtRelease);
        }
    }
}

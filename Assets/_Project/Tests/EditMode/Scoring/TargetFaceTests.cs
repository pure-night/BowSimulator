using BowSimulator.Scoring;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Scoring
{
    public sealed class TargetFaceTests
    {
        [TestCase(5, 0.020f)]
        [TestCase(10, 0.020f)]
        [TestCase(20, 0.030f)]
        [TestCase(30, 0.040f)]
        [TestCase(50, 0.061f)]
        public void C1_AllLinesIncludeShaftContact(int range, float width)
        {
            var face = new TargetFace(range);
            var direction = new Vector2(0.6f, -0.8f);
            for (int ring = 1; ring <= 10; ring++)
            {
                float radius = width * ring;
                Assert.That(face.Score(direction * (radius + 0.0039f)), Is.EqualTo(11 - ring));
                Assert.That(face.Score(direction * (radius + 0.0040f)), Is.EqualTo(11 - ring));
                Assert.That(face.Score(direction * (radius + 0.0041f)), Is.EqualTo(10 - ring));
            }
        }

        [Test]
        public void ResetInvalidatesFlyingArrowsWithoutDiscardingNewShots()
        {
            var scores = new ScoreSession();
            var old = new ShotTicket();
            scores.Launch(old, Vector3.zero, false);
            scores.Clear();
            var face = new TargetFace(20);
            Assert.That(scores.TryRecord(old, face, Vector3.forward, Vector2.zero, ImpactKind.Stuck), Is.False);
            Assert.That(scores.Average, Is.Null);
            Assert.That(scores.MarkCount(20), Is.Zero);
            for (int i = 0; i < 13; i++)
            {
                scores.Launch(old, Vector3.zero, false);
                Assert.That(scores.TryRecord(old, face, Vector3.forward, Vector2.zero, ImpactKind.Stuck), Is.True);
            }
            Assert.That(scores.HistoryCount, Is.EqualTo(10));
            Assert.That(scores.Recent(9).Number, Is.EqualTo(4));
            Assert.That(scores.MarkCount(20), Is.EqualTo(12));
            Assert.That(scores.Mark(20, 11).Number, Is.EqualTo(2));
            Assert.That(scores.Total, Is.EqualTo(130));
            scores.Clear();
            Assert.That(scores.Shots + scores.HistoryCount + scores.MarkCount(20), Is.Zero);
        }
    }
}

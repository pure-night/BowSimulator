using BowSimulator.Scoring;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Scoring
{
    public sealed class ScoreSessionTests
    {
        [TestCase(0f, 49.3f)]
        [TestCase(48f, 1.3f)]
        public void C2_RangeAndTipDistanceAreIndependent(float shooterZ, float distance)
        {
            var session = new ScoreSession();
            var shot = new ShotTicket();
            var hit = new Vector3(8f, 1.3f, 50f);
            session.Launch(shot, new Vector3(8f, 1.3f, shooterZ + 0.7f), false);
            session.TryRecord(shot, new TargetFace(50), hit, Vector2.zero, ImpactKind.Stuck);
            Assert.That(session.Recent(0).Distance, Is.EqualTo(distance).Within(0.01f));
            Assert.That(session.Recent(0).Face.Range, Is.EqualTo(50));
        }

        [Test]
        public void C3_OnlyFirstFrontFaceCountsAndAssistBelongsToRelease()
        {
            var session = new ScoreSession();
            var ticket = new ShotTicket();
            var face = new TargetFace(5);
            session.Launch(ticket, Vector3.zero, true);
            ticket.Rebound();
            var point = new Vector2(-0.1f, 0.03f);
            Assert.That(session.TryRecord(ticket, face, Vector3.forward, point, ImpactKind.Stuck), Is.True);
            Assert.That(session.TryRecord(ticket, face, Vector3.forward, point, ImpactKind.Stuck), Is.False);
            session.Launch(ticket, Vector3.zero, false);
            session.TryRecord(ticket, face, Vector3.forward, Vector2.zero, ImpactKind.Dropped);
            session.Launch(ticket, Vector3.zero, false);
            ticket.End();
            Assert.That(session.Shots, Is.EqualTo(3));
            Assert.That(session.Entries, Is.EqualTo(2));
            Assert.That(session.Average, Is.Zero);
            Assert.That(session.Recent(0).Kind, Is.EqualTo(ImpactKind.Dropped));
            Assert.That(session.Recent(0).HasAssist, Is.False);
            Assert.That(session.Recent(1).HasAssist, Is.True);
            Assert.That(session.Recent(1).Kind, Is.EqualTo(ImpactKind.Rebounded));
            Assert.That(Vector2.Distance(session.Mark(5, 1).BoardOffset / 2.4f, point), Is.LessThan(0.001f));
        }
    }
}

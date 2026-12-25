using BowSimulator.Flight;
using BowSimulator.Scoring;
using BowSimulator.Weapons;

namespace BowSimulator.Tests.PlayMode.Extensions
{
    internal readonly struct WeaponPipelineShotOutcome
    {
        public ArrowShotResult Shot { get; }
        public ArrowFlightController Controller { get; }
        public bool HasImpact { get; }
        public ArrowImpactInfo FirstImpact { get; }
        public ArrowFlightEndInfo FlightEnd { get; }
        public bool WasRecordedInScoreSession { get; }
        public ShotRecord RecordedScore { get; }

        public WeaponPipelineShotOutcome(
            ArrowShotResult shot,
            ArrowFlightController controller,
            bool hasImpact,
            ArrowImpactInfo firstImpact,
            ArrowFlightEndInfo flightEnd,
            bool wasRecordedInScoreSession,
            ShotRecord recordedScore)
        {
            Shot = shot;
            Controller = controller;
            HasImpact = hasImpact;
            FirstImpact = firstImpact;
            FlightEnd = flightEnd;
            WasRecordedInScoreSession = wasRecordedInScoreSession;
            RecordedScore = recordedScore;
        }
    }
}

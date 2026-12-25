using UnityEngine;

namespace BowSimulator.Scoring
{
    // One live ticket per launched arrow. Retrieval cannot change past records.
    public sealed class ShotTicket
    {
        internal ScoreSession Session { get; private set; }
        internal int Generation { get; private set; }
        internal Vector3 Origin { get; private set; }
        internal bool HasAssist { get; private set; }
        public bool HasRebounded { get; private set; }

        internal void Begin(ScoreSession session, int generation, Vector3 origin, bool hasAssist)
        {
            Session = session;
            Generation = generation;
            Origin = origin;
            HasAssist = hasAssist;
            HasRebounded = false;
        }

        public void Rebound() => HasRebounded = true;
        public void End() => Session = null;
    }
}

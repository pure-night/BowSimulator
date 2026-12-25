using UnityEngine;

namespace BowSimulator.Weapons
{
    public readonly struct GrabCandidate
    {
        public GrabCandidateKind Kind { get; }
        public int TargetId { get; }
        public Vector3 CenterPosition { get; }
        public bool IsWithinRange { get; }

        public GrabCandidate(
            GrabCandidateKind kind,
            int targetId,
            Vector3 centerPosition,
            bool isWithinRange = true)
        {
            Kind = kind;
            TargetId = targetId;
            CenterPosition = centerPosition;
            IsWithinRange = isWithinRange;
        }
    }
}

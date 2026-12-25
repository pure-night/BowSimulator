using UnityEngine;

namespace BowSimulator.Scoring
{
    public readonly struct ShotRecord
    {
        public int Number { get; }
        public TargetFace Face { get; }
        public Vector2 Offset { get; }
        public float Distance { get; }
        public int Points { get; }
        public bool HasAssist { get; }
        public ImpactKind Kind { get; }
        public Vector2 BoardOffset => Offset * (1.2f / Face.BodyDiameter);
        public float MarkDiameter => Mathf.Max(0.01f, 2f * TargetFace.ShaftRadius * 1.2f / Face.BodyDiameter);

        internal ShotRecord(int number, TargetFace face, Vector2 offset, float distance,
            bool hasAssist, ImpactKind kind)
        {
            Number = number;
            Face = face;
            Offset = offset;
            Distance = distance;
            Points = kind == ImpactKind.Stuck ? face.Score(offset) : 0;
            HasAssist = hasAssist;
            Kind = kind;
        }
    }
}

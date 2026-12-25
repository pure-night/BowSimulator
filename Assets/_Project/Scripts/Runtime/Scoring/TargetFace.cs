using System;
using UnityEngine;

namespace BowSimulator.Scoring
{
    public readonly struct TargetFace
    {
        public const float ShaftRadius = 0.004f;
        public int Range { get; }
        public float RingWidth { get; }
        public float BodyDiameter => RingWidth * 20f + 0.1f;

        public TargetFace(int range)
        {
            Range = range;
            RingWidth = range switch
            {
                5 or 10 => 0.020f,
                20 => 0.030f,
                30 => 0.040f,
                50 => 0.061f,
                _ => throw new ArgumentOutOfRangeException(nameof(range))
            };
        }

        public int Score(Vector2 offset)
        {
            // Account for world-to-target float roundoff on the inclusive line.
            const float coordinateTolerance = 0.000001f;
            float radius = offset.magnitude - ShaftRadius;
            for (int ring = 1; ring <= 10; ring++)
                if (radius <= RingWidth * ring + coordinateTolerance) return 11 - ring;
            return 0;
        }
    }
}

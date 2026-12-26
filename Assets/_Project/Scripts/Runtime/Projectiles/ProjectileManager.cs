using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Projectiles
{
    internal sealed class ProjectileManager : IProjectileManager
    {
        public RangeArrows Arrows { get; }

        public ProjectileManager(RangeVisual range, RangeArrowTemplate arrow, ImpactEffectVisual impact,
            ArrowFlightConfig flight, ArrowRecoveryConfig recovery, Material line, ScoreSession score,
            RangePreferences preferences, UnityPhysicsSegmentCaster caster, RangeSurfaceBinder binder,
            Transform viewer, bool isManual, Transform parent, int initialArrowCount)
        {
            Arrows = new RangeArrows(range, arrow.Visual, impact, flight, recovery, line, score, preferences,
                caster, binder, viewer, isManual, parent, initialArrowCount, arrow);
        }

        public void Prepare(HandSide side, ref HandFrameInput input, List<GrabCandidate> candidates,
            bool isPullCanceled) => Arrows.Prepare(side, ref input, candidates, isPullCanceled);

        public void Apply(in WeaponFrameOutput frame) => Arrows.Apply(in frame);
        public void StepSimulation(float deltaTime) => Arrows.StepSimulation(deltaTime);
        public void Dispose() => Arrows.Dispose();
    }
}

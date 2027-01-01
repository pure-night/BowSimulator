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
        private bool _isShutdownBlocked;
        private bool _isDisposed;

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
            bool isPullCanceled)
        {
            if (_isDisposed || _isShutdownBlocked) return;
            Arrows.Prepare(side, ref input, candidates, isPullCanceled);
        }

        public void Apply(in WeaponFrameOutput frame)
        {
            if (_isDisposed || _isShutdownBlocked) return;
            Arrows.Apply(in frame);
        }

        public void StepSimulation(float deltaTime)
        {
            if (_isDisposed || _isShutdownBlocked) return;
            Arrows.StepSimulation(deltaTime);
        }

        internal void StopForShutdown()
        {
            if (_isShutdownBlocked) return;
            _isShutdownBlocked = true;
            Arrows.StopForShutdown();
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _isShutdownBlocked = true;
            Arrows.Dispose();
        }
    }
}

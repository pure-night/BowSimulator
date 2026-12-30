using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Feedback
{
    public sealed class RangeHaptics
    {
        private readonly HapticMixer _mixer = new HapticMixer();
        private bool _isStringLeft;

        public void Touch(HandSide side, double now) => _mixer.TakeArrow(side == HandSide.Left, now);

        public Vector2 Evaluate(in WeaponFrameOutput frame, double now, float dt, float gain)
        {
            var action = frame.Events;
            var bow = frame.Weapon;
            if (action.HasLeftTargetPulse) Touch(HandSide.Left, now);
            if (action.HasRightTargetPulse) Touch(HandSide.Right, now);
            if (action.LeftGrabbedKind == GrabCandidateKind.WornQuiverArrow)
                _mixer.TakeArrow(true, now);
            if (action.RightGrabbedKind == GrabCandidateKind.WornQuiverArrow)
                _mixer.TakeArrow(false, now);
            if (action.HasArrowNocked) _mixer.Nock(now);
            if (action.HasReachedMaxDraw) _mixer.Maximum(now);
            if (action.HasAimCancelled) _mixer.Cancel(_isStringLeft, now);
            if (action.HasTeleportRejected) _mixer.Reject(now);
            if (frame.Shot.HasShot)
                _mixer.Release(frame.Shot.ShooterBowHand == HandSide.Left, frame.Shot.DrawRatio, now);
            _isStringLeft = bow.StringHand == HandSide.Left;
            return _mixer.Sample(now, dt, gain, action.ShouldPauseLocomotion || bow.IsSafetyLocked,
                bow.IsWallBlocked, bow.BowHand == HandSide.Left, bow.DrawRatio, bow.ForceRatio);
        }
    }
}

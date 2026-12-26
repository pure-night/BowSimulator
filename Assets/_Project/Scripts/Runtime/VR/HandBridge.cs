using System.Collections.Generic;
using BowSimulator.RangeArt;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.VR
{
    public sealed class HandBridge
    {
        private readonly GloveVisual _glove;
        private readonly GhostControllerVisual _ghost;
        private readonly MarkerVisual _return;
        private readonly MarkerVisual _warning;
        private bool _isTriggerSuppressed;
        public readonly List<GrabCandidate> Candidates = new List<GrabCandidate>(72);

        public HandBridge(GloveVisual glove, GhostControllerVisual ghost, MarkerVisual ring, MarkerVisual warning)
        {
            _glove = glove;
            _ghost = ghost;
            _return = ring;
            _warning = warning;
        }

        internal void SetViewer(Transform viewer)
        {
            if (_return) _return.SetViewer(viewer);
            if (_warning) _warning.SetViewer(viewer);
        }

        internal void SetOpacity(float opacity) => _ghost.SetOpacity(opacity);

        public HandFrameInput ToWorld(in HandSample sample, Transform tracking, bool isMenuOrOverlay)
        {
            Candidates.Clear();
            var hand = HandFrameInput.CreateConnected(tracking.TransformPoint(sample.LocalPose.position),
                tracking.rotation * sample.LocalPose.rotation, sample.Grip,
                tracking.TransformDirection(sample.Velocity), Candidates);
            hand.IsConnected = sample.IsConnected;
            hand.HasValidButtons = sample.HasButtons;
            hand.HasValidPosition = sample.HasPosition;
            hand.HasEstimatedPosition = sample.HasEstimate;
            hand.HasValidRotation = sample.HasRotation;
            if (isMenuOrOverlay || !sample.HasButtons) _isTriggerSuppressed = true;
            else if (!sample.IsSelectPressed) _isTriggerSuppressed = false;
            hand.TriggerValue = !_isTriggerSuppressed && sample.IsSelectPressed ? 1f : 0f;
            return hand;
        }

        public void Draw(in HandVisualState hand, bool isPointing)
        {
            _glove.transform.SetPositionAndRotation(hand.VirtualPosition, hand.VirtualRotation);
            _glove.SetPose(hand.State switch
            {
                HandState.HoldingBow => HandPose.BowGrip,
                HandState.HoldingQuiver => HandPose.Fist,
                HandState.HoldingArrow or HandState.HoldingEmbeddedArrow => HandPose.ArrowPinch,
                HandState.HoldingString or HandState.Drawing or HandState.ArrowNocked => HandPose.StringDraw,
                _ when isPointing => HandPose.Point,
                _ => hand.IsShowingFistPose ? HandPose.Fist : HandPose.Open
            });
            _ghost.transform.SetPositionAndRotation(hand.ActualPosition, hand.ActualRotation);
            _ghost.ApplyFrame(hand.IsGhostControllerVisible, hand.GhostControllerAlpha);
            _return.SetVisible(hand.RequiresRealignment);
            if (hand.RequiresRealignment)
            {
                _return.transform.position = hand.ReturnTargetPosition;
                _return.SetProgress(hand.RealignmentProgress);
            }
            _warning.SetVisible(hand.HasPendingHoldDropWarning);
            if (hand.HasPendingHoldDropWarning)
                _warning.transform.position = hand.VirtualPosition + Vector3.up * 0.11f;
        }
    }
}

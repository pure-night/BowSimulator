using System;
using UnityEngine;

namespace BowSimulator.Flight.Recovery
{
    internal sealed class FieldArrowRecord
    {
        public readonly int ArrowId;
        public readonly ArrowFlightController FlightController;
        public readonly Transform VisualRoot;
        public readonly IArrowFadeTarget FadeTarget;

        public FieldArrowState State;
        public long ReleaseSequence;
        public float PlacedTime;
        public bool HasPlacedOrder;

        public float EmbedDepthMeters;
        public Vector3 EmbeddedForward;

        public Vector3 OriginalEmbeddedRootPosition;
        public Quaternion OriginalEmbeddedRootRotation;
        public Vector3 GrabStartHandPosition;
        public Vector3 PullDirection;
        public float RequiredPullDistanceMeters;
        public float CurrentPullDistanceMeters;

        public float FadeElapsedSeconds;
        public float FadeAlpha;
        public FieldArrowRemovalReason PendingRemovalReason;

        public bool IsSubscribedToFlightEnded;
        public Action<ArrowFlightEndInfo> FlightEndedHandler;

        public FieldArrowRecord(
            int arrowId,
            ArrowFlightController flightController,
            Transform visualRoot,
            IArrowFadeTarget fadeTarget,
            FieldArrowState state,
            long releaseSequence)
        {
            ArrowId = arrowId;
            FlightController = flightController;
            VisualRoot = visualRoot;
            FadeTarget = fadeTarget;
            State = state;
            ReleaseSequence = releaseSequence;
            FadeAlpha = 1f;
        }
    }
}

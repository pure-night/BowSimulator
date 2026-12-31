using UnityEngine;

namespace BowSimulator.Tests.PlayMode.D5
{
    public struct D5TimelineEvent
    {
        public int Seq;
        public double TimestampMs;
        public int FrameCount;
        public float DeltaTime;
        public float UnscaledDeltaTime;
        public D5TimelineEventKind Kind;
        public int ArrowInstanceId;
        public float SimulatedFlightTime;
        public Vector3 TipWorldPosition;
        public Vector3 RenderMatrixTipPosition;
        public float DisplacementMeters;
        public int StepIndex;
        public float Alpha;
        public string CameraName;
        public CameraType CameraType;
        public bool IsStereoEnabled;
        public StereoTargetEyeMask StereoTargetEye;
        public int SubmissionIndexInFrame;
        public string Note;
    }
}

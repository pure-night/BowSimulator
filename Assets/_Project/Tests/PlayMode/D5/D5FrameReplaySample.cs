using BowSimulator.VR;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.D5
{
    public struct D5FrameReplaySample
    {
        public int AutoFrameCount;
        public int SampleSeqId;
        public float DeltaTime;
        public float UnscaledDeltaTime;
        public double UnscaledTimeAsDouble;
        public Pose HeadLocalPose;
        public HandSample LeftHand;
        public HandSample RightHand;
        public bool CanOperateHeadset;
        public bool IsReleaseFrame;
        public int ShotNumberInBlock;
    }
}

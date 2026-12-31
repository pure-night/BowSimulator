using UnityEngine;

namespace BowSimulator.Tests.PlayMode.D5
{
    public struct D5LongbowSnapshot
    {
        public bool HasCaptured;
        public bool HasValidAnchors;
        public int FrameCount;
        public int EventSeq;
        public double TimestampMs;
        public Vector3 NockWorldPosition;
        public Vector3 RestLeftWorldPosition;
        public Vector3 RestRightWorldPosition;
        public Vector3 GripWorldPosition;
        public Vector3 BowRootPosition;
        public Quaternion BowRootRotation;
        public Vector3 BowRootForward;
        public float DrawMeters;
        public bool HasSetDrawCalledOnFrame;
        public int LastSetDrawFrame;
        public float LastSetDrawMeters;
    }
}

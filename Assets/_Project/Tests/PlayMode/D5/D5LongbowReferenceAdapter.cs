using BowSimulator.RangeArt;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.D5
{
    /// <summary>
    /// 04 §9.1·§9.2 장궁 전용 읽기 전용 시험 어댑터.
    /// F의 실제 장궁 루트 자세 적용 직후, PlayRelease/BeginReturn 및 LateUpdate 복귀 전의
    /// N(LongbowVisual.NockPoint), R(선택 좌우 GetRestPoint), L(실제 화살 Nock→Tip 길이)을 독립 채취한다.
    /// </summary>
    public sealed class D5LongbowReferenceAdapter
    {
        private LongbowVisual _targetBow;
        private int _lastSetDrawFrame = -1;
        private float _lastSetDrawMeters;
        private D5LongbowSnapshot _latestReleaseSnapshot;

        public D5LongbowSnapshot LatestReleaseSnapshot => _latestReleaseSnapshot;
        public int LastSetDrawFrame => _lastSetDrawFrame;
        public float LastSetDrawMeters => _lastSetDrawMeters;

        public void Attach(LongbowVisual bow)
        {
            _targetBow = bow;
            _lastSetDrawFrame = -1;
            _lastSetDrawMeters = 0f;
            _latestReleaseSnapshot = default;
        }

        public void ResetShotCapture()
        {
            _latestReleaseSnapshot = default;
        }

        public void NotifySetDraw(LongbowVisual bow, float drawMeters, int frameCount)
        {
            if (bow != _targetBow)
            {
                return;
            }

            _lastSetDrawFrame = frameCount;
            _lastSetDrawMeters = drawMeters;
        }

        public void CaptureBeforePlayRelease(LongbowVisual bow, int frameCount, int eventSeq, double timestampMs)
        {
            if (bow != _targetBow)
            {
                return;
            }

            Transform nock = bow.NockPoint;
            Transform restLeft = bow.GetRestPoint(ArrowSide.Left);
            Transform restRight = bow.GetRestPoint(ArrowSide.Right);
            Transform grip = bow.Grip;
            bool hasValid = nock != null && restLeft != null && restRight != null && grip != null;

            _latestReleaseSnapshot = new D5LongbowSnapshot
            {
                HasCaptured = true,
                HasValidAnchors = hasValid,
                FrameCount = frameCount,
                EventSeq = eventSeq,
                TimestampMs = timestampMs,
                NockWorldPosition = nock != null ? nock.position : Vector3.zero,
                RestLeftWorldPosition = restLeft != null ? restLeft.position : Vector3.zero,
                RestRightWorldPosition = restRight != null ? restRight.position : Vector3.zero,
                GripWorldPosition = grip != null ? grip.position : Vector3.zero,
                BowRootPosition = bow.transform.position,
                BowRootRotation = bow.transform.rotation,
                BowRootForward = bow.transform.forward,
                DrawMeters = bow.DrawMeters,
                HasSetDrawCalledOnFrame = _lastSetDrawFrame == frameCount,
                LastSetDrawFrame = _lastSetDrawFrame,
                LastSetDrawMeters = _lastSetDrawMeters
            };
        }

        public static bool MeasureArrowLengthBeforeLaunch(
            ArrowVisual visual,
            Transform visualRoot,
            out float lengthMeters,
            out float scaledAxisLengthMeters,
            out float axisAngleDegrees)
        {
            lengthMeters = 0f;
            scaledAxisLengthMeters = 0f;
            axisAngleDegrees = 0f;

            if (visual == null || visualRoot == null || visual.Nock == null || visual.Tip == null)
            {
                return false;
            }

            Vector3 nockWorld = visual.Nock.position;
            Vector3 tipWorld = visual.Tip.position;
            Vector3 deltaWorld = tipWorld - nockWorld;
            lengthMeters = deltaWorld.magnitude;

            Vector3 nockLocal = visualRoot.InverseTransformPoint(nockWorld);
            Vector3 tipLocal = visualRoot.InverseTransformPoint(tipWorld);
            Vector3 scaledLocal = Vector3.Scale(tipLocal - nockLocal, visualRoot.lossyScale);
            scaledAxisLengthMeters = scaledLocal.magnitude;

            if (lengthMeters > 1e-6f && visualRoot.forward.sqrMagnitude > 1e-6f)
            {
                axisAngleDegrees = Vector3.Angle(visualRoot.forward.normalized, deltaWorld / lengthMeters);
            }

            return lengthMeters > 1e-4f && scaledAxisLengthMeters > 1e-4f;
        }

        public static bool ComputeIndependentReferenceTip(
            in D5LongbowSnapshot snapshot,
            NockSide selectedSide,
            float arrowLengthL,
            out Vector3 selectedRestWorld,
            out Vector3 nockToRestDirection,
            out Vector3 independentTipWorld,
            out float bowForwardToNockRestAngleDeg)
        {
            selectedRestWorld = Vector3.zero;
            nockToRestDirection = Vector3.zero;
            independentTipWorld = Vector3.zero;
            bowForwardToNockRestAngleDeg = 0f;

            if (!snapshot.HasCaptured || !snapshot.HasValidAnchors || arrowLengthL <= 1e-4f)
            {
                return false;
            }

            selectedRestWorld = selectedSide == NockSide.Left
                ? snapshot.RestLeftWorldPosition
                : snapshot.RestRightWorldPosition;

            Vector3 nockToRest = selectedRestWorld - snapshot.NockWorldPosition;
            if (nockToRest.sqrMagnitude <= 1e-10f)
            {
                return false;
            }

            nockToRestDirection = nockToRest.normalized;
            independentTipWorld = snapshot.NockWorldPosition + (nockToRestDirection * arrowLengthL);
            bowForwardToNockRestAngleDeg = Vector3.Angle(snapshot.BowRootForward.normalized, nockToRestDirection);
            return true;
        }
    }
}

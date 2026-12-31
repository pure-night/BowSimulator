using System;
using System.Collections.Generic;
using BowSimulator.VR;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.D5
{
    /// <summary>
    /// 04 §9.3 실제 GameManager.Update -> GameFlow.Tick(float) 입력 경계에서
    /// 양손·머리·포인터 한 묶음을 동기 공급하고 양손 표본 번호 일치를 기록한다.
    /// </summary>
    public sealed class D5SynchronizedInputAdapter : ID5InputOverride
    {
        private readonly List<D5FrameReplaySample> _recordedFrames = new List<D5FrameReplaySample>(256);
        private Transform _eyesTransform;
        private Func<D5FrameReplaySample> _frameSupplier;

        private bool _hasLockedFrame;
        private D5FrameReplaySample _lockedBundle;
        private int _nextSampleSeqId;

        private int _lastUpdateFrame = -1;
        private int _leftReadCountOnFrame;
        private int _rightReadCountOnFrame;
        private int _leftSampleSeqOnFrame = -1;
        private int _rightSampleSeqOnFrame = -1;
        private int _headsetCheckCountOnFrame;
        private int _vibrateCallsTotal;

        public IReadOnlyList<D5FrameReplaySample> RecordedFrames => _recordedFrames;
        public int LeftReadCountOnFrame => _leftReadCountOnFrame;
        public int RightReadCountOnFrame => _rightReadCountOnFrame;
        public int LeftSampleSeqOnFrame => _leftSampleSeqOnFrame;
        public int RightSampleSeqOnFrame => _rightSampleSeqOnFrame;
        public int CurrentSampleSeqId => _lockedBundle.SampleSeqId;
        public int HeadsetCheckCountOnFrame => _headsetCheckCountOnFrame;
        public int VibrateCallsTotal => _vibrateCallsTotal;
        public bool IsRecordingReplay { get; set; }

        public event Action<bool, int> OnHandSampleRead;

        public void Configure(Transform eyesTransform, Func<D5FrameReplaySample> frameSupplier)
        {
            _eyesTransform = eyesTransform;
            _frameSupplier = frameSupplier;
            _hasLockedFrame = false;
            _lastUpdateFrame = -1;
            _leftReadCountOnFrame = 0;
            _rightReadCountOnFrame = 0;
            _leftSampleSeqOnFrame = -1;
            _rightSampleSeqOnFrame = -1;
            _headsetCheckCountOnFrame = 0;
        }

        public void ClearReplayBuffer()
        {
            _recordedFrames.Clear();
        }

        /// <summary>
        /// GameManager.Update 직전 경계에서 호출되어 이 프레임의 머리·양손·포인터 묶음을 1회 고정한다.
        /// </summary>
        public void PrepareFrameBundle()
        {
            int frame = Time.frameCount;
            _lastUpdateFrame = frame;
            _leftReadCountOnFrame = 0;
            _rightReadCountOnFrame = 0;
            _leftSampleSeqOnFrame = -1;
            _rightSampleSeqOnFrame = -1;
            _headsetCheckCountOnFrame = 0;

            D5FrameReplaySample sample = _frameSupplier != null
                ? _frameSupplier()
                : default;

            sample.AutoFrameCount = frame;
            sample.SampleSeqId = ++_nextSampleSeqId;
            sample.DeltaTime = Time.deltaTime;
            sample.UnscaledDeltaTime = Time.unscaledDeltaTime;
            sample.UnscaledTimeAsDouble = Time.unscaledTimeAsDouble;

            _lockedBundle = sample;
            _hasLockedFrame = true;

            if (_eyesTransform != null)
            {
                _eyesTransform.localPosition = sample.HeadLocalPose.position;
                _eyesTransform.localRotation = sample.HeadLocalPose.rotation;
            }

            if (IsRecordingReplay)
            {
                _recordedFrames.Add(sample);
            }
        }

        public bool CanOperateHeadset()
        {
            _headsetCheckCountOnFrame++;
            return _hasLockedFrame && _lockedBundle.CanOperateHeadset;
        }

        public HandSample ReadHand(bool isLeft, float gripPitchDegrees, float gripRollDegrees)
        {
            if (!_hasLockedFrame)
            {
                return HandSample.Disconnected;
            }

            if (isLeft)
            {
                _leftReadCountOnFrame++;
                _leftSampleSeqOnFrame = _lockedBundle.SampleSeqId;
            }
            else
            {
                _rightReadCountOnFrame++;
                _rightSampleSeqOnFrame = _lockedBundle.SampleSeqId;
            }

            OnHandSampleRead?.Invoke(isLeft, _lockedBundle.SampleSeqId);
            return isLeft ? _lockedBundle.LeftHand : _lockedBundle.RightHand;
        }

        public void Vibrate(bool isLeft, float amplitude, float duration)
        {
            _vibrateCallsTotal++;
        }
    }
}

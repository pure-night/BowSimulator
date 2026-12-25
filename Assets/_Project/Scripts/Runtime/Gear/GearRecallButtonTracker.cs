using System;
using BowSimulator.RangeArt;
using UnityEngine;

namespace BowSimulator.Gear
{
    /// <summary>
    /// 거치대의 물리 부르기 버튼(활·화살통) 접촉·누름 깊이와 1초 안내 문구를 관리합니다 (§2.7, A8).
    /// </summary>
    internal sealed class GearRecallButtonTracker
    {
        private const float ButtonLateralRadiusMeters = 0.065f;
        private const float HandTouchRadiusMeters = 0.04f;
        private const float MaxPenetrationDepthMeters = 0.08f;
        private const float PressTriggerThreshold = 0.75f;
        private const float PressReleaseThreshold = 0.25f;
        private const float NoticeDurationSeconds = 1.0f;
        private const float NoticeAnchorUpOffsetMeters = 0.10f;

        private readonly RackVisual _rack;
        private readonly bool[] _isPressed = new bool[2];
        private readonly float[] _pressAmount = new float[2];

        public string NoticeText { get; private set; } = string.Empty;
        public Vector3 NoticeAnchorPosition { get; private set; }
        public float NoticeRemainingSeconds { get; private set; }

        public GearRecallButtonTracker(RackVisual rack)
        {
            _rack = rack;
            ResetButtonVisuals();
        }

        public float GetPressAmount(RecallButton button)
        {
            return _pressAmount[(int)button];
        }

        public void Update(
            Vector3 leftPalm,
            bool isLeftEligible,
            Vector3 rightPalm,
            bool isRightEligible,
            float dt,
            Func<bool, string> recallCallback,
            Action<RecallButton, string> onTriggered)
        {
            if (NoticeRemainingSeconds > 0f)
            {
                NoticeRemainingSeconds = Mathf.Max(0f, NoticeRemainingSeconds - Mathf.Max(0f, dt));
                if (NoticeRemainingSeconds <= 0f)
                {
                    NoticeText = string.Empty;
                }
            }

            if (_rack == null)
            {
                return;
            }

            UpdateButton(
                RecallButton.Bow,
                isBow: true,
                leftPalm,
                isLeftEligible,
                rightPalm,
                isRightEligible,
                recallCallback,
                onTriggered);

            UpdateButton(
                RecallButton.Quiver,
                isBow: false,
                leftPalm,
                isLeftEligible,
                rightPalm,
                isRightEligible,
                recallCallback,
                onTriggered);
        }

        public void ResetButtonVisuals()
        {
            _isPressed[0] = false;
            _isPressed[1] = false;
            _pressAmount[0] = 0f;
            _pressAmount[1] = 0f;

            if (_rack != null)
            {
                _rack.SetButtonPress(RecallButton.Bow, 0f);
                _rack.SetButtonPress(RecallButton.Quiver, 0f);
            }
        }

        private void UpdateButton(
            RecallButton button,
            bool isBow,
            Vector3 leftPalm,
            bool isLeftEligible,
            Vector3 rightPalm,
            bool isRightEligible,
            Func<bool, string> recallCallback,
            Action<RecallButton, string> onTriggered)
        {
            Transform pressPoint = _rack.GetButtonPressPoint(button);
            if (pressPoint == null)
            {
                return;
            }

            float travel = Mathf.Max(0.005f, _rack.ButtonTravelMeters);
            float amount = 0f;

            if (isLeftEligible)
            {
                amount = Mathf.Max(amount, ComputePressAmount(pressPoint, leftPalm, travel));
            }

            if (isRightEligible)
            {
                amount = Mathf.Max(amount, ComputePressAmount(pressPoint, rightPalm, travel));
            }

            int index = (int)button;
            _pressAmount[index] = amount;
            _rack.SetButtonPress(button, amount);

            if (!_isPressed[index] && amount >= PressTriggerThreshold)
            {
                _isPressed[index] = true;
                string notice = recallCallback != null ? recallCallback(isBow) : string.Empty;
                if (!string.IsNullOrEmpty(notice))
                {
                    NoticeText = notice;
                    NoticeRemainingSeconds = NoticeDurationSeconds;
                    NoticeAnchorPosition = pressPoint.position + Vector3.up * NoticeAnchorUpOffsetMeters;
                }

                onTriggered?.Invoke(button, notice ?? string.Empty);
            }
            else if (_isPressed[index] && amount <= PressReleaseThreshold)
            {
                _isPressed[index] = false;
            }
        }

        private static float ComputePressAmount(Transform pressPoint, Vector3 palmWorld, float travelMeters)
        {
            Vector3 local = pressPoint.InverseTransformPoint(palmWorld);
            float lateralSq = local.x * local.x + local.y * local.y;
            if (lateralSq > ButtonLateralRadiusMeters * ButtonLateralRadiusMeters)
            {
                return 0f;
            }

            // +Z가 누르는 방향. 손 반지름(4cm)이 버튼 윗면(z=0)을 지나 들어갈 때 누름 깊이를 계산한다.
            float depth = local.z + HandTouchRadiusMeters;
            if (depth <= 0f || local.z > MaxPenetrationDepthMeters)
            {
                return 0f;
            }

            return Mathf.Clamp01(depth / travelMeters);
        }
    }
}

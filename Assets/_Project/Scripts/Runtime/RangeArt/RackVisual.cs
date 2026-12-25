using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>장비 거치대입니다. 원점은 바닥 중앙, 버튼은 시작 위치(-Z) 쪽을 봅니다.</summary>
    [DisallowMultipleComponent]
    public sealed class RackVisual : MonoBehaviour
    {
        [SerializeField] private Transform _bowSocket;
        [SerializeField] private Transform _quiverSocket;
        [SerializeField] private Transform[] _buttonCaps;
        [SerializeField] private Transform[] _buttonPressPoints;
        [SerializeField, Min(0f)] private float _buttonTravelMeters = 0.012f;

        /// <summary>장궁 원점(그립)이 놓일 자세입니다.</summary>
        public Transform BowSocket => _bowSocket;

        /// <summary>화살통 원점(통 중심)이 놓일 자세입니다.</summary>
        public Transform QuiverSocket => _quiverSocket;

        public float ButtonTravelMeters => _buttonTravelMeters;

        public void Configure(
            Transform bowSocket, Transform quiverSocket, Transform[] buttonCaps, Transform[] buttonPressPoints)
        {
            _bowSocket = bowSocket;
            _quiverSocket = quiverSocket;
            _buttonCaps = buttonCaps;
            _buttonPressPoints = buttonPressPoints;
        }

        /// <summary>누르지 않은 버튼 윗면의 중심입니다. +Z가 누르는 방향입니다.</summary>
        public Transform GetButtonPressPoint(RecallButton button)
        {
            return _buttonPressPoints[(int)button];
        }

        /// <summary>버튼이 들어간 정도(0~1)를 그립니다.</summary>
        public void SetButtonPress(RecallButton button, float amount)
        {
            _buttonCaps[(int)button].localPosition =
                new Vector3(0f, 0f, Mathf.Clamp01(amount) * _buttonTravelMeters);
        }
    }
}

using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>사격장 프리팹의 연결 지점입니다. 월드 원점에 회전 없이 놓습니다.</summary>
    [DisallowMultipleComponent]
    public sealed class RangeVisual : MonoBehaviour
    {
        [SerializeField] private Transform _startPoint;
        [SerializeField] private Transform _performancePoint;
        [SerializeField] private Transform _scoreboardScreenAnchor;
        [SerializeField] private Transform[] _targetFaces;
        [SerializeField] private RackVisual _rack;

        public Transform StartPoint => _startPoint;

        /// <summary>성능 시험(E2)의 시점 위치입니다.</summary>
        public Transform PerformancePoint => _performancePoint;

        /// <summary>
        /// 점수판 화면의 중심입니다. +Z가 판 안쪽이라 월드 공간 UI를 회전 없이 자식으로 두면 바로 읽힙니다.
        /// 화면 크기는 RangeLayout.ScoreboardWidth × ScoreboardHeight입니다.
        /// </summary>
        public Transform ScoreboardScreenAnchor => _scoreboardScreenAnchor;

        public RackVisual Rack => _rack;

        public int TargetCount => _targetFaces.Length;

        public void Configure(
            Transform startPoint, Transform performancePoint, Transform scoreboardScreenAnchor,
            Transform[] targetFaces, RackVisual rack)
        {
            _startPoint = startPoint;
            _performancePoint = performancePoint;
            _scoreboardScreenAnchor = scoreboardScreenAnchor;
            _targetFaces = targetFaces;
            _rack = rack;
        }

        /// <summary>과녁 중심입니다. +Z가 사선 쪽(과녁 앞면의 바깥 방향)입니다.</summary>
        public Transform GetTargetFace(int targetIndex)
        {
            return _targetFaces[targetIndex];
        }
    }
}

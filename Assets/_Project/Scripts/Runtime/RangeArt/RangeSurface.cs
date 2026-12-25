using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>충돌체의 재질 표지입니다. 충돌 판정 코드가 자기 재질 데이터로 바꿔 읽습니다.</summary>
    [DisallowMultipleComponent]
    public sealed class RangeSurface : MonoBehaviour
    {
        [SerializeField] private RangeSurfaceKind _kind = RangeSurfaceKind.StoneMetal;
        [SerializeField] private int _targetIndex = -1;
        [SerializeField] private float _thicknessMeters;

        /// <summary>표면 재질입니다.</summary>
        public RangeSurfaceKind Kind => _kind;

        /// <summary>표적이면 RangeLayout.Targets의 순번, 아니면 -1입니다.</summary>
        public int TargetIndex => _targetIndex;

        /// <summary>얇은 판의 두께(m)입니다. 다른 물체는 0입니다.</summary>
        public float ThicknessMeters => _thicknessMeters;

        /// <summary>생성기가 프리팹을 만들 때 한 번 채웁니다.</summary>
        public void Configure(RangeSurfaceKind kind, int targetIndex, float thicknessMeters)
        {
            _kind = kind;
            _targetIndex = targetIndex;
            _thicknessMeters = thicknessMeters;
        }
    }
}

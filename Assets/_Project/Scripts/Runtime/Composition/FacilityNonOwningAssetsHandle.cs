using BowSimulator.RangeArt;
using BowSimulator.Scoring;

namespace BowSimulator.Composition
{
    /// <summary>
    /// 단위 1에서 자식 시설 A가 기존 실물을 읽기 전용으로 참조할 때 쓰는 비소유 핸들.
    /// Destroy/Return/Dispose가 없으며 컨테이너 자동 폐기 대상이 아니다.
    /// </summary>
    public sealed class FacilityNonOwningAssetsHandle
    {
        public RangeVisual Range { get; }
        public ScoreSession Score { get; }

        public FacilityNonOwningAssetsHandle(RangeVisual range, ScoreSession score)
        {
            Range = range;
            Score = score;
        }
    }
}

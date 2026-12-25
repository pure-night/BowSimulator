namespace BowSimulator.Flight
{
    /// <summary>
    /// 확정 명세 §4.4의 다섯 가지 충돌 재질 분류.
    /// 재질이 지정되지 않은 물체의 기본값은 <see cref="StoneMetal"/>이다.
    /// </summary>
    public enum ArrowSurfaceKind
    {
        /// <summary>표적 (앞·옆·뒷면).</summary>
        Target = 0,

        /// <summary>두꺼운 나무 상자, 받침대, 거치대, 점수판 틀.</summary>
        ThickWoodBox = 1,

        /// <summary>시험용 얇은 나무판 (기본 두께 1cm).</summary>
        ThinWoodBoard = 2,

        /// <summary>흙·잔디 (지면, 흙 언덕).</summary>
        SoilGrass = 3,

        /// <summary>돌·금속 (바위 및 재질 미지정 기본값).</summary>
        StoneMetal = 4
    }
}

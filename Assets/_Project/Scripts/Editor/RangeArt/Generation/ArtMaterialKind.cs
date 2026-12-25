namespace BowSimulator.RangeArt.Generation
{
    /// <summary>생성하는 공유 재질의 전부입니다. 이름이 그대로 에셋 이름이 됩니다.</summary>
    public enum ArtMaterialKind
    {
        /// <summary>장비, 표적 몸체, 소품, 구조물의 공용 재질</summary>
        Shared = 0,

        /// <summary>사라지는 화살에만 쓰는 반투명 공용 재질</summary>
        SharedFade = 1,

        /// <summary>숲과 먼 배경. 노멀맵이 없습니다.</summary>
        Distant = 2,

        Grass = 3,
        Soil = 4,
        TargetFace = 5,

        /// <summary>몸통과 반투명 컨트롤러. 겹쳐도 한 번만 그립니다.</summary>
        HologramBody = 6,
        HologramController = 7,

        /// <summary>세상 물체에 가려지는 표시</summary>
        MarkerWorld = 8,

        /// <summary>벽 속에서도 보여야 하는 표시</summary>
        MarkerOverlay = 9,

        Spark = 10
    }
}

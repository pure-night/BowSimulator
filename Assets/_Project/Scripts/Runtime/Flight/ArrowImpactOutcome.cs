namespace BowSimulator.Flight
{
    /// <summary>
    /// 화살이 표면에 충돌했을 때의 네 가지 결과 (§3.5, §4.4).
    /// </summary>
    public enum ArrowImpactOutcome
    {
        /// <summary>에너지가 부족하거나 튕김 한계에 도달해 표면 바깥으로 떨어짐.</summary>
        Drop = 0,

        /// <summary>표면에 박혀 비행을 종료함.</summary>
        Embed = 1,

        /// <summary>에너지를 잃고 반사 방향으로 비행을 이어감.</summary>
        Ricochet = 2,

        /// <summary>얇은 판을 뚫고 줄어든 에너지로 같은 방향으로 비행을 이어감.</summary>
        Penetrate = 3
    }
}

namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 현장 화살 관리자가 추적하는 개별 화살의 수명 주기 상태 (§4.6, B7).
    /// </summary>
    public enum FieldArrowState
    {
        /// <summary>손에 쥐고 있는 화살 (60발 미포함, 제거 보호).</summary>
        Held = 0,

        /// <summary>활 시위에 걸린 화살 (60발 미포함, 제거 보호).</summary>
        Nocked = 1,

        /// <summary>발사되어 비행 중인 화살 (60발 미포함).</summary>
        Flying = 2,

        /// <summary>표면에 박혀 현장에 놓인 화살 (60발 포함, 뽑기 가능).</summary>
        Embedded = 3,

        /// <summary>박힌 화살을 손으로 잡고 뽑는 중 (60발 미포함, 제거 보호, 중복 쥐기 차단).</summary>
        EmbeddedGrabbed = 4,

        /// <summary>바닥에 떨어져 현장에 놓인 화살 (60발 포함, 즉시 회수 가능).</summary>
        Dropped = 5,

        /// <summary>60발 초과로 0.3초 동안 흐려지며 사라지는 중 (60발 미포함, 쥐기 불가).</summary>
        FadingOut = 6,

        /// <summary>현장에서 제거 완료된 상태.</summary>
        Removed = 7
    }
}

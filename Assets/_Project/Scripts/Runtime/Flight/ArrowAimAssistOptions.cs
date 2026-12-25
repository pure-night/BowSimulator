namespace BowSimulator.Flight
{
    /// <summary>
    /// 조준 보조 3종(조준점, 궤적, 예상 착탄점) 표시 토글 조합 (§3.8, §4.3, B4).
    /// 비행 시뮬레이션(<see cref="ArrowFlightSimulation"/>)에는 전달되지 않으며,
    /// 조준 보조가 실제 화살 비행을 변경하지 않음을 구조적으로 보장한다.
    /// </summary>
    public readonly struct ArrowAimAssistOptions
    {
        public static readonly ArrowAimAssistOptions AllDisabled = new ArrowAimAssistOptions(false, false, false);

        public bool IsReticleEnabled { get; }
        public bool IsTrajectoryEnabled { get; }
        public bool IsImpactMarkerEnabled { get; }

        public bool IsAnyEnabled => IsReticleEnabled || IsTrajectoryEnabled || IsImpactMarkerEnabled;

        public ArrowAimAssistOptions(
            bool isReticleEnabled,
            bool isTrajectoryEnabled,
            bool isImpactMarkerEnabled)
        {
            IsReticleEnabled = isReticleEnabled;
            IsTrajectoryEnabled = isTrajectoryEnabled;
            IsImpactMarkerEnabled = isImpactMarkerEnabled;
        }
    }
}

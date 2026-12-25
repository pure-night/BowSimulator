namespace BowSimulator.Flight.Recovery
{
    /// <summary>
    /// 60발 제한 초과로 0.3초간 흐려질 때 시각 오브젝트가 직접 알파 값을 전달받기 위한 선택적 인터페이스.
    /// 구현하지 않더라도 <see cref="FieldArrowManager.OnArrowFadeUpdated"/> 이벤트로 동일하게 처리할 수 있다.
    /// </summary>
    public interface IArrowFadeTarget
    {
        void SetFadeAlpha(float normalizedAlpha);
    }
}

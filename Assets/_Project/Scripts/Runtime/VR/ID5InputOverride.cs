#if UNITY_INCLUDE_TESTS
namespace BowSimulator.VR
{
    public interface ID5InputOverride
    {
        bool CanOperateHeadset();
        HandSample ReadHand(bool isLeft, float gripPitchDegrees, float gripRollDegrees);
        void Vibrate(bool isLeft, float amplitude, float duration);
    }
}
#endif

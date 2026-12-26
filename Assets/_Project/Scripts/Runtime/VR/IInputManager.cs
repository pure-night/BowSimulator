using System;

namespace BowSimulator.VR
{
    public interface IInputManager : IDisposable
    {
        bool CanOperateHeadset();
        HandSample ReadHand(bool isLeft);
        void Vibrate(bool isLeft, float amplitude, float duration);
        void StopHaptics();
    }
}

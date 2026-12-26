using System;
using BowSimulator.RangeArt;
using BowSimulator.VR;
using BowSimulator.Weapons;

namespace BowSimulator.UI
{
    public interface IUIManager : IDisposable
    {
        event Action<RecallButton> OnRecallRequested;
        bool HasConsumedMenuInput(in HandSample left, in HandSample right);
        void Present(in WeaponFrameOutput frame, float deltaTime);
    }
}

using System;
using UnityEngine;
using BowSimulator.RangeArt;
using BowSimulator.VR;
using BowSimulator.Weapons;

namespace BowSimulator.UI
{
    public interface IUIManager : IDisposable
    {
        event Action<RecallButton> OnRecallRequested;
        bool ConsumeMenuInput(in HandSample left, in HandSample right, Pose eyes, Pose leftAim,
            Pose rightAim, bool canPlay, out bool canRight);
        void Present(in WeaponFrameOutput frame, float deltaTime);
    }
}

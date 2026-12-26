using BowSimulator.Equipment;
using BowSimulator.Gear;
using BowSimulator.Projectiles;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.VR;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Core
{
    [DisallowMultipleComponent]
    public abstract class RangeGame : MonoBehaviour, System.IDisposable
    {
        private protected readonly GameFlow _game = new GameFlow();
        public WeaponFrameOutput LastFrame => _game.LastFrame;
        public ScoreSession Score => _game.Score;
        public RangeArrows Arrows => _game.Arrows;
        public RangeGear Gear => _game.Gear;
        public bool IsSettingsOpen => _game.IsSettingsOpen;
        public Transform MenuAnchor => _game.MenuAnchor;
        public BodySlots Slots => _game.Slots;

        public void BindPreferences(RangePreferences preferences) => _game.BindPreferences(preferences);
        public void UseManualSimulation() => _game.UseManualSimulation();

        public WeaponFrameOutput Tick(in HandSample left, in HandSample right, Pose leftAim,
            Pose rightAim, bool canPlay, double now, float dt) =>
            _game.Tick(in left, in right, leftAim, rightAim, canPlay, now, dt);

        public abstract void Dispose();
    }
}

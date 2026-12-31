using System;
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
    public abstract class RangeGame : MonoBehaviour, IDisposable
    {
        // 연동 계약: 살아있는 실제 GameFlow 1개만 연결한다(기동 전·실패·종료 후 null).
        private protected GameFlow _game;
        private RangePreferences _pendingPreferences;
        private bool _hasPendingPreferences;
        private bool _isManualRequested;
        private bool _hasStartupBegun;
        private bool _isEntryDisposed;

        public WeaponFrameOutput LastFrame => _game != null ? _game.LastFrame : default;
        public ScoreSession Score => _game != null && _game.IsReady ? _game.Score : null;
        public RangeArrows Arrows => _game?.Arrows;
        public RangeGear Gear => _game?.Gear;
        public bool IsSettingsOpen => _game != null && _game.IsSettingsOpen;
        public Transform MenuAnchor => _game?.MenuAnchor;
        public BodySlots Slots => _game?.Slots;

        private protected bool IsManualRequested => _isManualRequested;
        private protected bool HasPendingPreferences => _hasPendingPreferences;

        private void RequirePreStartState()
        {
            if (_isEntryDisposed) throw new ObjectDisposedException(nameof(RangeGame));
            if (_hasStartupBegun || _game != null) throw new InvalidOperationException("Bind before Start");
        }

        public void BindPreferences(RangePreferences preferences)
        {
            RequirePreStartState();
            _pendingPreferences = preferences;
            _hasPendingPreferences = true;
        }

        public void UseManualSimulation()
        {
            RequirePreStartState();
            _isManualRequested = true;
        }

        private protected RangePreferences FreezePreStartOptions(out bool isManual)
        {
            _hasStartupBegun = true;
            isManual = _isManualRequested;
            return _pendingPreferences;
        }

        private protected void PublishLiveGame(GameFlow flow)
        {
            if (_isEntryDisposed) throw new ObjectDisposedException(nameof(RangeGame));
            _game = flow ?? throw new ArgumentNullException(nameof(flow));
        }

        private protected void ClearLiveGameOnShutdown()
        {
            _isEntryDisposed = true;
            _game = null;
            _pendingPreferences = null;
            _hasPendingPreferences = false;
        }

        public WeaponFrameOutput Tick(in HandSample left, in HandSample right, Pose leftAim,
            Pose rightAim, bool canPlay, double now, float dt)
        {
            if (_game == null) throw new InvalidOperationException("Game is not running");
            return _game.Tick(in left, in right, leftAim, rightAim, canPlay, now, dt);
        }

        public abstract void Dispose();
    }
}

using System;
using BowSimulator.Equipment;
using BowSimulator.Flight;
using BowSimulator.Gear;
using BowSimulator.Locomotion;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.UI;
using BowSimulator.VR;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Core
{
    // 실행마다 한 번 조립한다. Unity 콜백은 씬의 GameManager만 받는다.
    internal sealed class GameFlow : IGameManager
    {
        private const int SceneryMask = 1 << 0;
        private readonly ArrowSurfaceRegistry _surfaces = new ArrowSurfaceRegistry();
        private RangePreferences _preferences;
        private SaveManager _save;
        private WeaponManager _weapon;
        private EquipmentManager _equipment;
        private ProjectileManager _projectiles;
        private UIManager _ui;
        private InputManager _input;
        private RangeTravel _travel;
        private RemoteGrab _leftPickup;
        private RemoteGrab _rightPickup;
        private Pose _leftAim;
        private Pose _rightAim;
        private bool _isReserved;
        private HandBridge _leftBridge;
        private HandBridge _rightBridge;
        private Transform _tracking;
        private Transform _eyes;
        private bool _isManual;
        private bool _isPaused;
        private bool _isReady;
        private bool _isDisposed;

        internal bool IsManual => _isManual;
        public ScoreSession Score { get; } = new ScoreSession();
        public WeaponFrameOutput LastFrame => _weapon?.LastFrame ?? default;
        public RangeArrows Arrows => _projectiles?.Arrows;
        public RangeGear Gear => _equipment?.Gear;
        public BodySlots Slots => _equipment?.Slots;
        public bool IsSettingsOpen => _ui != null && _ui.IsOpen;
        public Transform MenuAnchor => _ui?.MenuAnchor;

        private void RequireBeforeStart()
        {
            if (_isDisposed) throw new ObjectDisposedException(nameof(GameFlow));
            if (_save != null) throw new InvalidOperationException("Bind before Start");
        }

        public void BindPreferences(RangePreferences preferences)
        {
            RequireBeforeStart();
            _preferences = preferences;
        }

        public void UseManualSimulation()
        {
            RequireBeforeStart();
            _isManual = true;
        }

        public void Initialize(SpawnManager scene)
        {
            if (_isDisposed) return;
            RequireBeforeStart();
            RangeSurfaceBinder pending = null;
            try
            {
                _save = new SaveManager(_preferences);
                _preferences = _save.Preferences;
                var caster = new UnityPhysicsSegmentCaster(scene.Root.gameObject.scene, _surfaces);
                pending = new RangeSurfaceBinder(_surfaces);
                pending.BindRange(scene.Range);
                pending.ValidateBindings(scene.Range);
                scene.SpawnWorld();
                _tracking = scene.Tracking;
                _eyes = scene.Eyes;
                _travel = new RangeTravel(scene.Origin, scene.Config.Movement, RangeLayout.WalkMin,
                    RangeLayout.WalkMax, SceneryMask);
                _weapon = new WeaponManager(scene.Weapon, scene.Config.Longbow, scene.Config.Interaction,
                    new PhysicsWeaponObstacleQuery(SceneryMask), _travel);
                _equipment = new EquipmentManager(scene.Range, scene.Bow, scene.Quiver, scene.Body,
                    _eyes, scene.Config.Equipment, _weapon.Session, scene.Config.Guide, _surfaces);
                _projectiles = new ProjectileManager(scene.Range, scene.Arrow, scene.Impact, scene.Config.Flight,
                    scene.Config.Recovery, scene.Config.Guide, Score, _preferences, caster, pending,
                    _eyes, _isManual, scene.Projectiles, scene.Config.InitialArrowCount);
                pending = null; // 이후에는 투사체가 바인더의 수명을 관리한다.
                _leftBridge = new HandBridge(scene.LeftGlove, scene.LeftGhost, scene.LeftRing, scene.LeftWarning);
                _rightBridge = new HandBridge(scene.RightGlove, scene.RightGhost, scene.RightRing, scene.RightWarning);
                _ui = new UIManager(scene.Root, _eyes, scene.Range, scene.Bow, _travel, Gear,
                    _leftBridge, _rightBridge, scene.Denied, scene.Padlock, scene.Config.Panel,
                    scene.Config.Movement.BodyRadius, Score, _preferences);
                _leftPickup = new RemoteGrab(scene.Root, scene.Config.Guide, caster, Gear, Arrows,
                    scene.Bow.transform, scene.Quiver.transform, HandSide.Left);
                _rightPickup = new RemoteGrab(scene.Root, scene.Config.Guide, caster, Gear, Arrows,
                    scene.Bow.transform, scene.Quiver.transform, HandSide.Right);
                _travel.OnPrepare += Prepare;
                _ui.OnRecallRequested += HandleRecall;
                _preferences.OnChanged += HandleOption;
                for (int i = 0; i < RangePreferences.Count; i++) HandleOption((RangeOption)i);
                Physics.SyncTransforms();

                _isReady = true;
            }
            catch
            {
                pending?.Dispose();
                Dispose();
                throw;
            }
        }

        private void HandleRecall(RecallButton button) => _ui.Notify(_equipment.Recall(button));

        private void HandleOption(RangeOption option)
        {
            int value = _preferences[option];
            _weapon.ApplyOption(option, value);
            if (option == RangeOption.BodyOpacity) _equipment.SetBodyOpacity(value * 0.01f);
            if (option == RangeOption.ControllerOpacity) _ui.SetControllerOpacity(value * 0.01f);
            // 이동·조준 보조·진동은 해당 프레임의 소비자가 같은 설정 객체에서 읽는다.
        }

        public void SetOutput(SpawnManager scene, bool isActive)
        {
            if (!_isReady || _isManual) return;
            if (isActive && _input == null)
                _input = new InputManager(scene.Origin, _eyes, scene.Range.StartPoint, scene.Config.Equipment);
            _input?.SetActive(isActive);
        }

        public void Tick(float deltaTime)
        {
            if (!_isReady || _isManual || _input == null || !_input.IsActive) return;
            bool canPlay = !_isPaused && _input.CanOperateHeadset();
            if (canPlay && _input.AlignOnce()) _weapon.Session.ResetHandOrigins();
            var left = _input.ReadHand(true);
            var right = _input.ReadHand(false);
            double now = Time.unscaledTimeAsDouble;
            var output = Tick(in left, in right, _input.LeftAim, _input.RightAim, canPlay, now, deltaTime);
            if (_isReady && !_isPaused) _input.ApplyHaptics(in output, now, deltaTime, _preferences.HapticGain, Gear.BackMountFeedback);
        }

        private Pose World(Pose pose) =>
            new Pose(_tracking.TransformPoint(pose.position), _tracking.rotation * pose.rotation);

        public WeaponFrameOutput Tick(in HandSample left, in HandSample right, Pose leftAim,
            Pose rightAim, bool canPlay, double now, float dt)
        {
            if (!_isReady) throw new InvalidOperationException("Game is not running");
            var eyes = new Pose(_eyes.position, _eyes.rotation);
            canPlay &= !_isPaused;
            bool isReserved = _ui.ConsumeMenuInput(in left, in right, eyes, World(leftAim),
                World(rightAim), canPlay, out bool canRight);
            var frame = WeaponFrameInput.CreateDefault(dt, now,
                _leftBridge.ToWorld(in left, _tracking, isReserved),
                _rightBridge.ToWorld(in right, _tracking, isReserved),
                WeaponFrameInput.ComputeHeadCenter(eyes.position, eyes.rotation), eyes.rotation);
            _leftAim = leftAim;
            _rightAim = rightAim;
            _isReserved = isReserved;
            frame.IsSettingsMenuOpen = _ui.IsOpen;
            frame.IsSystemOverlayActive = !canPlay;
            _travel.Sample(left.Stick, right.Stick, right.IsStickPressed,
                _preferences[RangeOption.MoveMode], _preferences[RangeOption.TurnMode] == 1);
            var output = _weapon.StepFrame(in frame);
            if (output.LeftHand.State != HandState.Empty) _leftPickup.Clear();
            if (output.RightHand.State != HandState.Empty) _rightPickup.Clear();
            _equipment.Apply(in output, dt);
            _projectiles.Apply(in output);
            _travel.Finish(in output, World(rightAim), canRight);
            _ui.Present(in output, dt);
            _save.SaveIfDue();
            return output;
        }

        private void Prepare(ref WeaponFrameInput frame, bool isPaused)
        {
            _equipment.Follow(in frame, _travel.Turn);
            PrepareHand(HandSide.Left, ref frame.LeftHand, _leftBridge);
            PrepareHand(HandSide.Right, ref frame.RightHand, _rightBridge);
            var session = _weapon.Session;
            bool allowed = !_isReserved && !isPaused && session.CanRemoveWornQuiver &&
                !frame.RightHand.IsTeleportStartRequested;
            _leftPickup.Prepare(ref frame.LeftHand, World(_leftAim).forward, frame.CurrentTime,
                allowed && session.GetHandState(HandSide.Left) == HandState.Empty);
            _rightPickup.Prepare(ref frame.RightHand, World(_rightAim).forward, frame.CurrentTime,
                allowed && session.GetHandState(HandSide.Right) == HandState.Empty);
        }

        private void PrepareHand(HandSide side, ref HandFrameInput hand, HandBridge bridge)
        {
            _equipment.Prepare(side, ref hand, bridge.Candidates);
            _projectiles.Prepare(side, ref hand, bridge.Candidates, _weapon.Session.IsHandPaused(side));
        }

        public void SetPaused(bool isPaused)
        {
            if (_isDisposed) return;
            _isPaused = isPaused;
            if (!isPaused) return;
            _leftPickup?.Clear();
            _rightPickup?.Clear();
            _input?.StopHaptics();
            Save();
        }

        public void Save() => _save?.Save();

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _isReady = false;
            _input?.Dispose();
            _save?.Dispose();
            if (_preferences != null) _preferences.OnChanged -= HandleOption;
            if (_travel != null) _travel.OnPrepare -= Prepare;
            if (_ui != null) _ui.OnRecallRequested -= HandleRecall;
            _leftPickup?.Dispose();
            _rightPickup?.Dispose();
            _ui?.Dispose();
            _projectiles?.Dispose();
            _equipment?.Dispose();
            _weapon?.Dispose();
            _surfaces.Clear();
        }
    }
}

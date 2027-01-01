using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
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
        private readonly ScoreSession _score = new ScoreSession();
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
        private bool _isShutdownBlocked;
        private bool _isDisposed;
        private bool _hasStoppedScoreForShutdown;
        private int _disposeCount;

        internal bool IsManual => _isManual;
        internal bool IsReady => _isReady;
        internal int DisposeCount => _disposeCount;
        internal ScoreSession LiveScore => _score;
        public ScoreSession Score => _isReady ? _score : null;
        public WeaponFrameOutput LastFrame => _weapon?.LastFrame ?? default;
        public RangeArrows Arrows => _projectiles?.Arrows;
        public RangeGear Gear => _equipment?.Gear;
        public BodySlots Slots => _equipment?.Slots;
        public bool IsSettingsOpen => CanExecuteGameplayStep() && _ui != null && _ui.IsOpen;
        public Transform MenuAnchor => _ui?.MenuAnchor;

        private bool CanExecuteGameplayStep() => _isReady && !_isDisposed && !_isShutdownBlocked;

        private void RequireBeforeStart()
        {
            if (_isDisposed || _isShutdownBlocked) throw new ObjectDisposedException(nameof(GameFlow));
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
            if (_isDisposed || _isShutdownBlocked) return;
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
                    scene.Config.Recovery, scene.Config.Guide, _score, _preferences, caster, pending,
                    _eyes, _isManual, scene.Projectiles, scene.Config.InitialArrowCount);
                pending = null; // 이후에는 투사체가 바인더의 수명을 관리한다.
                _leftBridge = new HandBridge(scene.LeftGlove, scene.LeftGhost, scene.LeftRing, scene.LeftWarning);
                _rightBridge = new HandBridge(scene.RightGlove, scene.RightGhost, scene.RightRing, scene.RightWarning);
                _ui = new UIManager(scene.Root, _eyes, scene.Range, scene.Bow, _travel, Gear,
                    _leftBridge, _rightBridge, scene.Denied, scene.Padlock, scene.Config.Panel,
                    scene.Config.Movement.BodyRadius, _score, _preferences);
                _leftPickup = new RemoteGrab(scene.Root, scene.Config.Guide, caster, Gear, Arrows,
                    scene.Bow.transform, scene.Quiver.transform, HandSide.Left);
                _rightPickup = new RemoteGrab(scene.Root, scene.Config.Guide, caster, Gear, Arrows,
                    scene.Bow.transform, scene.Quiver.transform, HandSide.Right);
                _travel.OnPrepare += Prepare;
                _ui.OnRecallRequested += HandleRecall;
                _preferences.OnChanged += HandleOption;
                for (int i = 0; i < RangePreferences.Count; i++) HandleOption((RangeOption)i);
                Physics.SyncTransforms();

                if (_isDisposed || _isShutdownBlocked) return;
                _isReady = true;
            }
            catch
            {
                pending?.Dispose();
                Dispose();
                throw;
            }
        }

        private void HandleRecall(RecallButton button)
        {
            if (!CanExecuteGameplayStep() || _equipment == null || _ui == null) return;
            string notice = _equipment.Recall(button);
            if (!CanExecuteGameplayStep()) return;
            _ui.Notify(notice);
        }

        private void HandleOption(RangeOption option)
        {
            if (_isDisposed || _isShutdownBlocked || _preferences == null) return;
            int value = _preferences[option];
            _weapon?.ApplyOption(option, value);
            if (_isDisposed || _isShutdownBlocked) return;
            if (option == RangeOption.BodyOpacity) _equipment?.SetBodyOpacity(value * 0.01f);
            if (_isDisposed || _isShutdownBlocked) return;
            if (option == RangeOption.ControllerOpacity) _ui?.SetControllerOpacity(value * 0.01f);
            // 이동·조준 보조·진동은 해당 프레임의 소비자가 같은 설정 객체에서 읽는다.
        }

        public void SetOutput(SpawnManager scene, bool isActive)
        {
            if (!CanExecuteGameplayStep() || _isManual) return;
            if (isActive && _input == null)
                _input = new InputManager(scene.Origin, _eyes, scene.Range.StartPoint, scene.Config.Equipment);
            _input?.SetActive(isActive);
        }

        public void Tick(float deltaTime)
        {
            if (!CanExecuteGameplayStep() || _isManual || _input == null || !_input.IsActive) return;
            bool canPlay = !_isPaused && _input.CanOperateHeadset();
            if (canPlay && _input.AlignOnce()) _weapon.Session.ResetHandOrigins();
            if (!CanExecuteGameplayStep() || !_input.IsActive) return;
            var left = _input.ReadHand(true);
            var right = _input.ReadHand(false);
            double now = Time.unscaledTimeAsDouble;
            var output = Tick(in left, in right, _input.LeftAim, _input.RightAim, canPlay, now, deltaTime);
            if (CanExecuteGameplayStep() && !_isPaused && _input != null && _input.IsActive)
                _input.ApplyHaptics(in output, now, deltaTime, _preferences.HapticGain, Gear.BackMountFeedback);
        }

        private Pose World(Pose pose) =>
            new Pose(_tracking.TransformPoint(pose.position), _tracking.rotation * pose.rotation);

        public WeaponFrameOutput Tick(in HandSample left, in HandSample right, Pose leftAim,
            Pose rightAim, bool canPlay, double now, float dt)
        {
            if (!CanExecuteGameplayStep()) throw new InvalidOperationException("Game is not running");
            var eyes = new Pose(_eyes.position, _eyes.rotation);
            canPlay &= !_isPaused;
            bool isReserved = _ui.ConsumeMenuInput(in left, in right, eyes, World(leftAim),
                World(rightAim), canPlay, out bool canRight);
            if (!CanExecuteGameplayStep()) return default;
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
            if (!CanExecuteGameplayStep()) return output;
            if (output.LeftHand.State != HandState.Empty) _leftPickup.Clear();
            if (output.RightHand.State != HandState.Empty) _rightPickup.Clear();
            _equipment.Apply(in output, dt);
            if (!CanExecuteGameplayStep()) return output;
            _projectiles.Apply(in output);
            if (!CanExecuteGameplayStep()) return output;
            _travel.Finish(in output, World(rightAim), canRight);
            if (!CanExecuteGameplayStep()) return output;
            _ui.Present(in output, dt);
            if (!CanExecuteGameplayStep()) return output;
            _save.SaveIfDue();
            return output;
        }

        private void Prepare(ref WeaponFrameInput frame, bool isPaused)
        {
            if (!CanExecuteGameplayStep()) return;
            _equipment.Follow(in frame, _travel.Turn);
            if (!CanExecuteGameplayStep()) return;
            PrepareHand(HandSide.Left, ref frame.LeftHand, _leftBridge);
            if (!CanExecuteGameplayStep()) return;
            PrepareHand(HandSide.Right, ref frame.RightHand, _rightBridge);
            if (!CanExecuteGameplayStep()) return;
            var session = _weapon.Session;
            bool isAllowed = !_isReserved && !isPaused && session.CanRemoveWornQuiver &&
                !frame.RightHand.IsTeleportStartRequested;
            _leftPickup.Prepare(ref frame.LeftHand, World(_leftAim).forward, frame.CurrentTime,
                isAllowed && session.GetHandState(HandSide.Left) == HandState.Empty);
            if (!CanExecuteGameplayStep()) return;
            _rightPickup.Prepare(ref frame.RightHand, World(_rightAim).forward, frame.CurrentTime,
                isAllowed && session.GetHandState(HandSide.Right) == HandState.Empty);
        }

        private void PrepareHand(HandSide side, ref HandFrameInput hand, HandBridge bridge)
        {
            if (!CanExecuteGameplayStep()) return;
            _equipment.Prepare(side, ref hand, bridge.Candidates);
            if (!CanExecuteGameplayStep()) return;
            _projectiles.Prepare(side, ref hand, bridge.Candidates, _weapon.Session.IsHandPaused(side));
        }

        public void SetPaused(bool isPaused)
        {
            if (_isDisposed || _isShutdownBlocked) return;
            _isPaused = isPaused;
            if (!isPaused) return;
            _leftPickup?.Clear();
            _rightPickup?.Clear();
            _input?.StopHaptics();
            Save();
        }

        public void Save() => _save?.Save();

        /// <summary>
        /// T0 시작(CancelAllSources 전) 시 공개 조회 해제와 함께 점수·표면 등록부·무기·UI·투사체(비행/현장/풀/표면)·픽업·입력의
        /// 진행 중 통지 및 후속 쓰기·실행을 즉시 1회 차단한다(실물 반환·파괴는 기존 Dispose 단일 소유 유지, Clear 금지).
        /// </summary>
        internal void StopScoreForShutdown()
        {
            _isReady = false;
            _isShutdownBlocked = true;
            if (_hasStoppedScoreForShutdown) return;
            _hasStoppedScoreForShutdown = true;

            Exception firstError = null;
            List<Exception> extraErrors = null;

            // 외부 재진입 가능한 부수효과(SetActive·입력 중지)보다 점수·등록·무기·UI·비행 논리 차단을 먼저 수행한다.
            try { _score.StopForShutdown(); }
            catch (Exception error) { RecordShutdownError(error, ref firstError, ref extraErrors); }

            try { _surfaces.StopForShutdown(); }
            catch (Exception error) { RecordShutdownError(error, ref firstError, ref extraErrors); }

            try { _weapon?.StopForShutdown(); }
            catch (Exception error) { RecordShutdownError(error, ref firstError, ref extraErrors); }

            try { _ui?.StopForShutdown(); }
            catch (Exception error) { RecordShutdownError(error, ref firstError, ref extraErrors); }

            try { _projectiles?.StopForShutdown(); }
            catch (Exception error) { RecordShutdownError(error, ref firstError, ref extraErrors); }

            try { _leftPickup?.Clear(); }
            catch (Exception error) { RecordShutdownError(error, ref firstError, ref extraErrors); }

            try { _rightPickup?.Clear(); }
            catch (Exception error) { RecordShutdownError(error, ref firstError, ref extraErrors); }

            try { _input?.StopForShutdown(); }
            catch (Exception error) { RecordShutdownError(error, ref firstError, ref extraErrors); }

            if (extraErrors != null)
                throw new AggregateException("GameFlow shutdown stop failed on multiple steps.", extraErrors);
            if (firstError != null)
                ExceptionDispatchInfo.Capture(firstError).Throw();
        }

        public void Dispose() => Dispose(onStepError: null);

        internal void Dispose(Action<string, Exception> onStepError)
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _isShutdownBlocked = true;
            _isReady = false;
            _disposeCount++;

            // T0 필수 연동: 외부 콜백 전 맵 소유 ScoreSession의 진행 중 통지 및 후속 쓰기를 정확히 1회 차단한다(Clear 금지).
            DisposeStep("ScoreShutdownStop", StopScoreForShutdown, onStepError);

            // §7.3: 어느 정리가 실패해도 독립 항목을 끝까지 처리한다. Score 기록은 지우지 않는다.
            DisposeStep("Input", () => _input?.Dispose(), onStepError);
            DisposeStep("Save", () => _save?.Dispose(), onStepError);
            DisposeStep("PreferencesDetach", () =>
            {
                if (_preferences != null) _preferences.OnChanged -= HandleOption;
            }, onStepError);
            DisposeStep("TravelDetach", () =>
            {
                if (_travel != null) _travel.OnPrepare -= Prepare;
            }, onStepError);
            DisposeStep("UIDetach", () =>
            {
                if (_ui != null) _ui.OnRecallRequested -= HandleRecall;
            }, onStepError);
            DisposeStep("LeftPickup", () => _leftPickup?.Dispose(), onStepError);
            DisposeStep("RightPickup", () => _rightPickup?.Dispose(), onStepError);
            DisposeStep("UI", () => _ui?.Dispose(), onStepError);
            DisposeStep("Projectiles", () => _projectiles?.Dispose(), onStepError);
            DisposeStep("Equipment", () => _equipment?.Dispose(), onStepError);
            DisposeStep("Weapon", () => _weapon?.Dispose(), onStepError);
            DisposeStep("Surfaces", () => _surfaces.Clear(), onStepError);
        }

        private static void RecordShutdownError(Exception error, ref Exception firstError, ref List<Exception> extraErrors)
        {
            if (firstError == null)
            {
                firstError = error;
                return;
            }

            if (extraErrors == null)
            {
                extraErrors = new List<Exception>(4) { firstError };
            }

            extraErrors.Add(error);
        }

        private static void DisposeStep(string step, Action action, Action<string, Exception> onStepError)
        {
            try
            {
                action();
            }
            catch (Exception error)
            {
                onStepError?.Invoke(step, error);
            }
        }
    }
}

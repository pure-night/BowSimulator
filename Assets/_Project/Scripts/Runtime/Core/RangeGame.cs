using BowSimulator.Equipment;
using BowSimulator.Feedback;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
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
using UnityEngine.UI;

namespace BowSimulator.Core
{
    [DisallowMultipleComponent]
    public sealed class RangeGame : MonoBehaviour
    {
        [SerializeField] private Transform _origin;
        [SerializeField] private Transform _tracking;
        [SerializeField] private Transform _eyes;
        [SerializeField] private RangeVisual _range;
        [SerializeField] private WeaponControllerBehaviour _weapon;
        [SerializeField] private LongbowVisual _bow;
        [SerializeField] private QuiverVisual _quiver;
        [SerializeField] private ArrowVisual _arrow;
        [SerializeField] private ImpactEffectVisual _impact;
        [SerializeField] private HologramBodyVisual _body;
        [SerializeField] private GloveVisual _leftGlove;
        [SerializeField] private GloveVisual _rightGlove;
        [SerializeField] private GhostControllerVisual _leftGhost;
        [SerializeField] private GhostControllerVisual _rightGhost;
        [SerializeField] private MarkerVisual _leftRing;
        [SerializeField] private MarkerVisual _rightRing;
        [SerializeField] private MarkerVisual _leftWarning;
        [SerializeField] private MarkerVisual _rightWarning;
        [SerializeField] private MarkerVisual _denied;
        [SerializeField] private MarkerVisual _padlock;
        [SerializeField] private Material _overlay;
        [SerializeField] private Material _line;
        [SerializeField] private MovementProfile _movement;
        [SerializeField] private EquipmentProfile _equipment;
        [SerializeField] private ArrowFlightConfig _flight;
        [SerializeField] private ArrowRecoveryConfig _recovery;
        [SerializeField] private WeaponProfile _longbow;
        [SerializeField] private BowInteractionConfig _interaction;
        private readonly RangeHaptics _haptics = new RangeHaptics();
        private readonly ScoreSession _score = new ScoreSession();
        private HandActions _left;
        private HandActions _right;
        private HandBridge _leftBridge;
        private HandBridge _rightBridge;
        private RangePreferences _preferences;
        private RangeTravel _travel;
        private BodySlots _slots;
        private SettingsPanel _menu;
        private RangeScoreboard _board;
        private TeleportGuide _guide;
        private Text _notice;
        private RangeGear _gear;
        private RangeArrows _arrows;
        private Font _font;
        private bool _isPaused;
        private bool _hasStartPose;
        private const int SceneryMask = 1 << 0;
        private const float DeniedSeconds = 0.6f;

        public WeaponFrameOutput LastFrame => _weapon.LastOutput;
        public ScoreSession Score => _score;
        public RangeArrows Arrows => _arrows;
        public RangeGear Gear => _gear;
        public bool IsSettingsOpen => _menu != null && _menu.IsOpen;
        public Transform MenuAnchor => _menu.Anchor;
        public BodySlots Slots => _slots;
        public void BindPreferences(RangePreferences preferences)
        {
            if (_menu != null) throw new System.InvalidOperationException("Bind before Start");
            _preferences = preferences;
        }

        private readonly ArrowSurfaceRegistry _surfaces = new ArrowSurfaceRegistry();

        private void Start()
        {
            ArtViewer.Set(_eyes);
            _preferences ??= new RangePreferences();
            _weapon.Initialize(_longbow, _interaction, obstacleQuery: new PhysicsWeaponObstacleQuery(SceneryMask));
            _travel = new RangeTravel(_origin, _movement, RangeLayout.WalkMin, RangeLayout.WalkMax, SceneryMask);
            _travel.OnPrepare += Prepare;
            _weapon.Session.Motion = _travel;
            _slots = new BodySlots(_equipment);
            _gear = new RangeGear(_range, _bow, _quiver, _slots, _equipment, _weapon.Session, _line, _surfaces);
            _arrows = new RangeArrows(_range, _arrow, _impact, _flight, _recovery, _line,
                _score, _preferences, new UnityPhysicsSegmentCaster(gameObject.scene, _surfaces), rootParent: transform);
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 42);
            _board = new RangeScoreboard(_range.ScoreboardScreenAnchor, _font, _score);
            _menu = new SettingsPanel(transform, _font, _overlay, _preferences);
            _menu.OnRecall += Recall;
            _guide = new TeleportGuide(transform, _eyes, _overlay, _movement.BodyRadius);
            var notice = new WorldPanel("Rack status", transform, _font, 300, 65, _overlay);
            _notice = notice.Label("", 0, 0, 290, 28, WorldPanel.Paper);
            notice.Root.gameObject.SetActive(false);
            _leftBridge = new HandBridge(_leftGlove, _leftGhost, _leftRing, _leftWarning);
            _rightBridge = new HandBridge(_rightGlove, _rightGhost, _rightRing, _rightWarning);
            _left = new HandActions(true);
            _right = new HandActions(false);
            _preferences.OnChanged += ApplyOption;
            for (int i = 0; i < RangePreferences.Count; i++) ApplyOption((RangeOption)i);
        }

        private void Recall(bool isBow) => _menu.Notify(_gear.Recall(isBow));

        private void ApplyOption(RangeOption option)
        {
            int value = _preferences[option];
            switch (option)
            {
                case RangeOption.LeftGrip:
                    _weapon.SetHandGripMode(HandSide.Left, (GripMode)value);
                    break;
                case RangeOption.RightGrip:
                    _weapon.SetHandGripMode(HandSide.Right, (GripMode)value);
                    break;
                case RangeOption.DrawCentimeters:
                    _weapon.TrySetPersonalMaxDrawCm(value);
                    break;
                case RangeOption.BodyOpacity:
                    _body.SetOpacity(value * 0.01f);
                    break;
                case RangeOption.ControllerOpacity:
                    _leftGhost.SetOpacity(value * 0.01f);
                    _rightGhost.SetOpacity(value * 0.01f);
                    break;
            }
        }

        private void Update()
        {
            bool canPlay = !_isPaused && RangeInput.CanOperateHeadset();
            if (!_hasStartPose && canPlay)
            {
                _hasStartPose = true;
                Vector3 forward = Vector3.ProjectOnPlane(_eyes.forward, Vector3.up);
                if (forward.sqrMagnitude > 0.0001f)
                    _origin.RotateAround(_eyes.position, Vector3.up,
                        Vector3.SignedAngle(forward, _range.StartPoint.forward, Vector3.up));
                _origin.position += Vector3.ProjectOnPlane(_range.StartPoint.position - _eyes.position, Vector3.up);
            }
            var left = _left.Read();
            var right = _right.Read();
            float dt = Time.unscaledDeltaTime;
            var output = Tick(in left, in right, _left.LocalAim, _right.LocalAim, canPlay,
                Time.unscaledTimeAsDouble, dt);
            var pulse = _haptics.Evaluate(in output, Time.unscaledTimeAsDouble, dt, _preferences.HapticGain);
            RangeInput.Vibrate(true, pulse.x, dt);
            RangeInput.Vibrate(false, pulse.y, dt);
        }

        private Pose World(Pose pose) =>
            new Pose(_tracking.TransformPoint(pose.position), _tracking.rotation * pose.rotation);

        public WeaponFrameOutput Tick(in HandSample left, in HandSample right, Pose leftAim,
            Pose rightAim, bool canPlay, double now, float dt)
        {
            var eyes = new Pose(_eyes.position, _eyes.rotation);
            bool wasOpen = _menu.IsOpen;
            bool canLeft = canPlay && left.HasButtons && left.HasRotation && left.HasEstimate;
            bool canRight = canPlay && right.HasButtons && right.HasRotation && right.HasEstimate;
            _menu.Tick(eyes, canPlay && left.IsMenuPressed, World(leftAim), World(rightAim),
                canLeft, canRight, left.IsSelectPressed, right.IsSelectPressed);
            bool isReserved = !canPlay || wasOpen || _menu.IsOpen;
            var frame = WeaponFrameInput.CreateDefault(dt, now,
                _leftBridge.ToWorld(in left, _tracking, isReserved),
                _rightBridge.ToWorld(in right, _tracking, isReserved),
                WeaponFrameInput.ComputeHeadCenter(eyes.position, eyes.rotation), eyes.rotation);
            frame.IsSettingsMenuOpen = _menu.IsOpen;
            frame.IsSystemOverlayActive = !canPlay;
            _travel.Sample(left.Stick, right.Stick, right.IsStickPressed,
                _preferences[RangeOption.MoveMode], _preferences[RangeOption.TurnMode] == 1);
            var output = _weapon.StepFrame(in frame);
            _gear.Apply(in output, dt);
            _arrows.Apply(in output);
            _travel.Finish(in output, World(rightAim), canRight);
            _guide.Draw(_travel);
            Draw(in output, dt);
            _preferences.SaveIfDue();
            return output;
        }

        private void Prepare(ref WeaponFrameInput frame, bool isPaused)
        {
            _slots.Follow(frame.HeadCenterPosition, _eyes.position.y, _eyes.forward, frame.DeltaTime, _travel.Turn);
            _body.SetPose(frame.HeadCenterPosition, _slots.Rotation.eulerAngles.y, 0, _eyes.position.y);
            PrepareHand(HandSide.Left, ref frame.LeftHand, _leftBridge);
            PrepareHand(HandSide.Right, ref frame.RightHand, _rightBridge);
        }

        private void PrepareHand(HandSide side, ref HandFrameInput hand, HandBridge bridge)
        {
            _gear.Prepare(side, ref hand, bridge.Candidates);
            _arrows.Prepare(side, ref hand, bridge.Candidates, _weapon.Session.IsHandPaused(side));
        }

        private bool AtControl(Vector3 palm)
        {
            const float reach = 0.1f;
            var rack = _range.Rack;
            return _board.Contains(palm) ||
                (palm - rack.GetButtonPressPoint(RecallButton.Bow).position).sqrMagnitude <= reach * reach ||
                (palm - rack.GetButtonPressPoint(RecallButton.Quiver).position).sqrMagnitude <= reach * reach;
        }

        private void Draw(in WeaponFrameOutput frame, float dt)
        {
            var left = frame.LeftHand;
            var right = frame.RightHand;
            _leftBridge.Draw(in left, _menu.IsOpen || AtControl(left.VirtualPosition));
            _rightBridge.Draw(in right, _menu.IsOpen || AtControl(right.VirtualPosition));
            _board.Touch(!left.IsLocked && left.State == HandState.Empty && _board.Contains(left.VirtualPosition),
                !right.IsLocked && right.State == HandState.Empty && _board.Contains(right.VirtualPosition), dt);
            _padlock.transform.position = _bow.LockMarkerAnchor.position;
            _padlock.SetVisible(frame.Weapon.IsSafetyLocked);
            _denied.transform.position = right.VirtualPosition + Vector3.up * 0.13f;
            if (frame.Events.HasTeleportRejected) _denied.ShowFor(DeniedSeconds);
            var notice = _notice.transform.parent;
            bool hasNotice = _gear.RackNoticeRemainingSeconds > 0 && _gear.RackNoticeText.Length > 0;
            if (hasNotice != notice.gameObject.activeSelf) notice.gameObject.SetActive(hasNotice);
            if (hasNotice)
            {
                notice.SetPositionAndRotation(_gear.RackNoticeAnchorPosition, _eyes.rotation);
                _notice.text = _gear.RackNoticeText;
            }
        }

        private void OnApplicationPause(bool isPaused)
        {
            _isPaused = isPaused;
            if (isPaused) _preferences?.Save();
        }

        private void OnApplicationQuit() => _preferences?.Save();

        private void OnDestroy()
        {
            if (_preferences != null)
            {
                _preferences.OnChanged -= ApplyOption;
                _preferences.Save();
            }
            if (_travel != null) _travel.OnPrepare -= Prepare;
            if (_menu != null) _menu.OnRecall -= Recall;
            _menu?.Detach();
            _board?.Detach();
            _guide?.Release();
            _arrows?.Dispose();
            _gear?.Dispose();
            _surfaces.Clear();
            _left?.Dispose();
            _right?.Dispose();
            if (_font) Destroy(_font);
        }
    }
}

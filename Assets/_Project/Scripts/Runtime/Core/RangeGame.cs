using BowSimulator.Equipment;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.Gear;
using BowSimulator.Locomotion;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.VR;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Core
{
    [DisallowMultipleComponent]
    public sealed class RangeGame : MonoBehaviour, System.IDisposable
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

        // 기존 씬의 직렬화 이름을 유지한다. 조립할 때만 이 참조를 읽는다.
        internal Transform Origin => _origin;
        internal Transform Tracking => _tracking;
        internal Transform Eyes => _eyes;
        internal RangeVisual Range => _range;
        internal WeaponControllerBehaviour Weapon => _weapon;
        internal LongbowVisual Bow => _bow;
        internal QuiverVisual Quiver => _quiver;
        internal ArrowVisual Arrow => _arrow;
        internal ImpactEffectVisual Impact => _impact;
        internal HologramBodyVisual Body => _body;
        internal GloveVisual LeftGlove => _leftGlove;
        internal GloveVisual RightGlove => _rightGlove;
        internal GhostControllerVisual LeftGhost => _leftGhost;
        internal GhostControllerVisual RightGhost => _rightGhost;
        internal MarkerVisual LeftRing => _leftRing;
        internal MarkerVisual RightRing => _rightRing;
        internal MarkerVisual LeftWarning => _leftWarning;
        internal MarkerVisual RightWarning => _rightWarning;
        internal MarkerVisual Denied => _denied;
        internal MarkerVisual Padlock => _padlock;
        internal Material Overlay => _overlay;
        internal Material Line => _line;
        internal MovementProfile Movement => _movement;
        internal EquipmentProfile EquipmentProfile => _equipment;
        internal ArrowFlightConfig Flight => _flight;
        internal ArrowRecoveryConfig Recovery => _recovery;
        internal WeaponProfile Longbow => _longbow;
        internal BowInteractionConfig Interaction => _interaction;

        private readonly GameManager _game = new GameManager();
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

        private void Start() => _game.Initialize(this);
        private void Update() => _game.Tick(Time.unscaledDeltaTime);
        private void OnApplicationPause(bool isPaused) => _game.SetPaused(isPaused);
        private void OnApplicationQuit() => _game.Save();
        private void OnDestroy() => Dispose();
        public void Dispose() => _game.Dispose();
    }
}

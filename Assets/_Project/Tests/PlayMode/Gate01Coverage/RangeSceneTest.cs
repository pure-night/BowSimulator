using System;
using System.Collections;
using BowSimulator.Core;
using BowSimulator.Equipment;
using BowSimulator.Gear;
using BowSimulator.Locomotion;
using BowSimulator.RangeArt;
using BowSimulator.Settings;
using BowSimulator.Weapons;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>실제 ForestRange 씬을 저장하지 않는 설정으로 열고 두 손 입력을 한 프레임씩 넣습니다.</summary>
    public abstract class RangeSceneTest
    {
        protected const float FrameSeconds = 1f / 80f;
        protected const float PickupDistance = 2f;
        protected static readonly Vector3 PickupOrigin = new Vector3(-4f, 1.3f, -1f);
        protected static readonly Vector3 PickupTarget = PickupOrigin + Vector3.forward * PickupDistance;
        protected static readonly Vector3 IdlePalm = new Vector3(-4.6f, 1.3f, -1f);

        private UserSettingsSnapshot _userSettings;
        private Scene _scene;
        private XROrigin _rig;
        private double _now;

        protected RangeGame Game { get; private set; }
        protected RangeVisual Range { get; private set; }
        protected RangePreferences Options { get; private set; }
        protected Transform RigRoot => _rig.transform;
        protected Vector3 EyePosition => _rig.Camera.transform.position;
        protected WeaponExecutionSession Session => Game.GetComponent<WeaponControllerBehaviour>().Session;
        protected RangeTravel Travel => (RangeTravel)Session.Motion;

        /// <summary>null이면 저장하지 않는 설정입니다. 저장 시험은 고유한 접두사를 돌려줍니다.</summary>
        protected virtual string PreferencePrefix => null;

        [UnitySetUp]
        public IEnumerator Open()
        {
            _userSettings = new UserSettingsSnapshot();
            yield return OpenRange();
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            yield return CloseRange();
            _userSettings.AssertUnchanged();
        }

        protected IEnumerator OpenRange()
        {
            Assert.That(SceneUtility.GetScenePathByBuildIndex(0), Is.EqualTo("Assets/_Project/Scenes/ForestRange.unity"));
            SceneManager.sceneLoaded += Configure;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= Configure;
            yield return null;
            Game = FindInScene<RangeGame>();
            Game.enabled = false;
            Range = FindInScene<RangeVisual>();
            _rig = FindInScene<XROrigin>();
            _now = Time.unscaledTimeAsDouble;
            Physics.SyncTransforms();
        }

        protected IEnumerator CloseRange()
        {
            SceneManager.sceneLoaded -= Configure;
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
        }

        private void Configure(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "ForestRange") return;
            _scene = scene;
            Options = new RangePreferences(PreferencePrefix);
            var game = FindInScene<RangeGame>();
            game.BindPreferences(Options);
            game.UseManualSimulation();
        }

        protected T FindInScene<T>() where T : Component
        {
            foreach (var root in _scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found) return found;
            }
            throw new InvalidOperationException(typeof(T).Name);
        }

        protected GameObject AddWall(Vector3 position, Vector3 size)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(wall, _scene);
            wall.transform.position = position;
            wall.transform.localScale = size;
            Physics.SyncTransforms();
            return wall;
        }

        protected WeaponFrameOutput Step(HandPlan left, HandPlan right, bool canPlay = true)
        {
            var space = _rig.CameraFloorOffsetObject.transform;
            var leftSample = left.ToSample(space);
            var rightSample = right.ToSample(space);
            _now += FrameSeconds;
            return Game.Tick(in leftSample, in rightSample, left.ToAim(space), right.ToAim(space), canPlay, _now, FrameSeconds);
        }

        protected WeaponFrameOutput Step(Vector3 left, Vector3 right, float leftGrip, float rightGrip) =>
            Step(HandPlan.At(left, Vector3.forward, leftGrip), HandPlan.At(right, Vector3.forward, rightGrip));

        /// <summary>한 손만 움직이고 다른 손은 빈손으로 옆에 둡니다.</summary>
        protected WeaponFrameOutput StepSide(HandSide side, HandPlan hand)
        {
            var idle = HandPlan.At(IdlePalm, Vector3.forward);
            return side == HandSide.Left ? Step(hand, idle) : Step(idle, hand);
        }

        protected WeaponFrameOutput Aim(HandSide side, bool isTriggerHeld, float grip = 0f) =>
            StepSide(side, HandPlan.At(PickupOrigin, Vector3.forward, grip, isTriggerHeld));

        protected static HandSide Opposite(HandSide side) => side == HandSide.Left ? HandSide.Right : HandSide.Left;

        protected static HandState StateOf(in WeaponFrameOutput frame, HandSide side) =>
            side == HandSide.Left ? frame.LeftHand.State : frame.RightHand.State;

        protected static bool IsRemoteGrab(in WeaponFrameOutput frame, HandSide side) =>
            side == HandSide.Left ? frame.Events.IsLeftRemoteGrab : frame.Events.IsRightRemoteGrab;

        protected static bool HasPulse(in WeaponFrameOutput frame, HandSide side) =>
            side == HandSide.Left ? frame.Events.HasLeftTargetPulse : frame.Events.HasRightTargetPulse;

        protected LineRenderer PickupRay(HandSide side) =>
            Game.transform.Find("RuntimeRoot/PickupRay" + side).GetComponent<LineRenderer>();

        protected LineRenderer PickupRing(HandSide side) =>
            PickupRay(side).transform.Find("PickupHighlight" + side).GetComponent<LineRenderer>();

        /// <summary>가운데가 center에 오고 X축으로 누운 화살을 떨어진 상태로 둡니다.</summary>
        protected int DropArrow(Vector3 center) =>
            Game.Arrows.SpawnDroppedArrowForTest(center - Vector3.right * 0.45f, Quaternion.Euler(0f, 90f, 0f));

        protected Transform ArrowRoot(int id)
        {
            Assert.IsTrue(Game.Arrows.TryGetArrowInstance(id, out var root, out _, out _));
            return root;
        }

        protected GearLocation LocationOf(PickupKind kind) =>
            kind == PickupKind.Bow ? Game.Gear.BowLocation : Game.Gear.QuiverLocation;

        /// <summary>거치대에서 오른손으로 꺼내 target에 놓습니다. 같은 프레임 안이라 아직 떨어지지 않습니다.</summary>
        protected Transform DropGear(PickupKind kind, Vector3 target)
        {
            bool isBow = kind == PickupKind.Bow;
            Vector3 socket = isBow ? Range.Rack.BowSocket.position : Range.Rack.QuiverSocket.position;
            Step(IdlePalm, socket, 0f, 0f);
            Step(IdlePalm, socket, 0f, 1f);
            // 플레이어 쪽으로 꺼낸 뒤 거치대 옆으로 돌아간다.
            Step(IdlePalm, socket - Vector3.forward * 0.6f, 0f, 1f);
            Step(IdlePalm, new Vector3(-4f, 1.3f, -3.7f), 0f, 1f);
            for (int i = 0; i < 12; i++) Step(IdlePalm, target, 0f, 1f);
            Step(IdlePalm, target, 0f, 0f);
            Assert.AreEqual(GearLocation.Ground, LocationOf(kind));
            Physics.SyncTransforms();
            Transform item = isBow ? FindInScene<LongbowVisual>().transform : FindInScene<QuiverVisual>().transform;
            Assert.Less(Vector3.Distance(item.position, target), 0.01f);
            return item;
        }

        /// <summary>왼손에 활, 오른쪽 허리에 화살통, 오른손에 화살을 든 상태로 만듭니다.</summary>
        protected Vector3 Equip(out Vector3 nock)
        {
            Vector3 bow = Range.Rack.BowSocket.position;
            Vector3 quiver = Range.Rack.QuiverSocket.position;
            for (int i = 0; i < 20; i++) Step(bow, quiver, 0f, 0f);
            Step(bow, quiver, 1f, 1f);
            Vector3 hip = Game.Slots.Center(BodySlots.Right);
            for (int i = 0; i < 10; i++) Step(bow, hip, 1f, 1f);
            for (int i = 0; i < 12; i++) Step(bow, hip, 1f, 0f);
            Assert.AreEqual(GearLocation.Mounted, Game.Gear.QuiverLocation);
            Assert.AreEqual(HandState.HoldingArrow, Step(bow, hip, 1f, 1f).RightHand.State);
            bow = new Vector3(-4f, 1.3f, 0.2f);
            nock = bow + Session.Profile.GetLocalRestingNockPosition();
            for (int i = 0; i < 12; i++) Step(bow, nock + Vector3.right * 0.3f, 1f, 1f);
            return bow;
        }

        /// <summary>화살을 걸고 끝까지 당긴 상태로 만들고 두 손의 위치를 돌려줍니다.</summary>
        protected void DrawBow(out Vector3 bow, out Vector3 pull)
        {
            bow = Equip(out Vector3 nock);
            Assert.IsTrue(Step(bow, nock, 1f, 1f).Events.HasArrowNocked);
            pull = nock + new Vector3(0f, -0.008f, -0.55f);
            for (int i = 0; i < 20; i++) Step(bow, pull, 1f, 1f);
        }
    }
}

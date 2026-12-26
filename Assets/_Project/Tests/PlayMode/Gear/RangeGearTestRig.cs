using System;
using System.Collections.Generic;
using BowSimulator.Equipment;
using BowSimulator.Gear;
using BowSimulator.RangeArt;
using BowSimulator.Weapons;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BowSimulator.Tests.PlayMode.Gear
{
    /// <summary>
    /// RangeVisual·RackVisual·LongbowVisual·QuiverVisual·BodySlots·WeaponExecutionSession·RangeGear를
    /// 실제 씬 인스턴스 조합으로 구성해 통합 1프레임 루프(Follow → Prepare → Step → Apply)를 구동하는 PlayMode 테스트 리그.
    /// </summary>
    internal sealed class RangeGearTestRig : IDisposable
    {
        public const float FixedDeltaTime = 1f / 80f;

        private readonly List<Object> _ownedObjects = new List<Object>();
        private readonly List<GrabCandidate> _leftCandidates = new List<GrabCandidate>();
        private readonly List<GrabCandidate> _rightCandidates = new List<GrabCandidate>();
        private double _simTime;

        public RangeVisual Range { get; }
        public RackVisual Rack { get; }
        public LongbowVisual Bow { get; }
        public QuiverVisual Quiver { get; }
        public Renderer QuiverHarnessRenderer { get; }
        public MarkerVisual BuckleDetachRing { get; }
        public MarkerVisual BodyDetachRing { get; }
        public BodySlots Slots { get; }
        public EquipmentProfile EquipmentProfile { get; }
        public WeaponProfile WeaponProfile { get; }
        public BowInteractionConfig InteractionConfig { get; }
        public WeaponExecutionSession Session { get; }
        public RangeGear Gear { get; }
        public Material LineMaterial { get; }

        public Vector3 HeadCenter { get; set; } = new Vector3(-2f, 1.65f, -4.2f);
        public float EyeHeight { get; set; } = 1.65f;
        public Vector3 HeadForward { get; set; } = Vector3.forward;

        public RangeGearTestRig(
            GripMode leftMode = GripMode.Hold,
            GripMode rightMode = GripMode.Hold,
            bool addGroundFloor = true)
        {
            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            LineMaterial = shader != null ? new Material(shader) : null;
            if (LineMaterial != null)
            {
                _ownedObjects.Add(LineMaterial);
            }

            if (addGroundFloor)
            {
                GameObject floor = new GameObject("TestRangeFloor");
                floor.transform.position = new Vector3(0f, -0.5f, 20f);
                BoxCollider floorCol = floor.AddComponent<BoxCollider>();
                floorCol.size = new Vector3(80f, 1f, 100f);
                _ownedObjects.Add(floor);
            }

            Range = CreateRangeVisual(out RackVisual rack);
            Rack = rack;
            Bow = CreateLongbowVisual();
            Quiver = CreateQuiverVisual(
                out Renderer harnessRenderer,
                out MarkerVisual buckleRing,
                out MarkerVisual bodyRing);
            QuiverHarnessRenderer = harnessRenderer;
            BuckleDetachRing = buckleRing;
            BodyDetachRing = bodyRing;

            EquipmentProfile = ScriptableObject.CreateInstance<EquipmentProfile>();
            WeaponProfile = WeaponProfile.CreateDefaultLongbow();
            InteractionConfig = BowInteractionConfig.CreateDefault();
            _ownedObjects.Add(EquipmentProfile);
            _ownedObjects.Add(WeaponProfile);
            _ownedObjects.Add(InteractionConfig);

            Slots = new BodySlots(EquipmentProfile);
            Slots.Follow(HeadCenter, EyeHeight, HeadForward, FixedDeltaTime, 0f);

            Session = new WeaponExecutionSession(
                WeaponProfile,
                InteractionConfig,
                leftGripMode: leftMode,
                rightGripMode: rightMode);

            Gear = new RangeGear(Range, Bow, Quiver, Slots, EquipmentProfile, Session, LineMaterial, new BowSimulator.Flight.ArrowSurfaceRegistry());
            Physics.SyncTransforms();
        }

        public WeaponFrameOutput Step(
            ref HandFrameInput left,
            ref HandFrameInput right,
            float dt = FixedDeltaTime,
            bool isMenuOpen = false,
            bool isSystemOverlay = false,
            GrabCandidate? extraLeftCandidate = null,
            GrabCandidate? extraRightCandidate = null)
        {
            _simTime += dt;
            Slots.Follow(HeadCenter, EyeHeight, HeadForward, dt, 0f);

            _leftCandidates.Clear();
            _rightCandidates.Clear();
            if (extraLeftCandidate.HasValue)
            {
                _leftCandidates.Add(extraLeftCandidate.Value);
            }

            if (extraRightCandidate.HasValue)
            {
                _rightCandidates.Add(extraRightCandidate.Value);
            }

            left.GrabCandidates = _leftCandidates;
            right.GrabCandidates = _rightCandidates;

            Gear.Prepare(HandSide.Left, ref left, _leftCandidates);
            Gear.Prepare(HandSide.Right, ref right, _rightCandidates);

            WeaponFrameInput frameInput = new WeaponFrameInput
            {
                DeltaTime = dt,
                CurrentTime = _simTime,
                HeadCenterPosition = HeadCenter,
                HeadRotation = Quaternion.LookRotation(HeadForward, Vector3.up),
                IsHeadsetWorn = true,
                IsHeadsetTrackingValid = true,
                IsSystemOverlayActive = isSystemOverlay,
                IsSettingsMenuOpen = isMenuOpen,
                LeftHand = left,
                RightHand = right
            };

            WeaponFrameOutput output = Session.Step(in frameInput);
            Gear.Apply(in output, dt);
            return output;
        }

        public IReadOnlyList<GrabCandidate> LastLeftCandidates => _leftCandidates;
        public IReadOnlyList<GrabCandidate> LastRightCandidates => _rightCandidates;

        public void GrabBowFromRack(HandSide hand, ref HandFrameInput left, ref HandFrameInput right)
        {
            Vector3 bowPos = Bow.Grip.position;
            if (hand == HandSide.Left)
            {
                left.Position = bowPos;
                left.GripValue = 0f;
                Step(ref left, ref right);
                left.GripValue = 0.85f;
                Step(ref left, ref right);
            }
            else
            {
                right.Position = bowPos;
                right.GripValue = 0f;
                Step(ref left, ref right);
                right.GripValue = 0.85f;
                Step(ref left, ref right);
            }
        }

        public void GrabQuiverFromRack(HandSide hand, ref HandFrameInput left, ref HandFrameInput right)
        {
            Vector3 quiverPos = Quiver.transform.position;
            if (hand == HandSide.Left)
            {
                left.Position = quiverPos;
                left.GripValue = 0f;
                Step(ref left, ref right);
                left.GripValue = 0.85f;
                Step(ref left, ref right);
            }
            else
            {
                right.Position = quiverPos;
                right.GripValue = 0f;
                Step(ref left, ref right);
                right.GripValue = 0.85f;
                Step(ref left, ref right);
            }
        }

        public void Dispose()
        {
            Gear?.Dispose();

            for (int i = _ownedObjects.Count - 1; i >= 0; i--)
            {
                if (_ownedObjects[i] != null)
                {
                    Object.Destroy(_ownedObjects[i]);
                }
            }

            _ownedObjects.Clear();
        }

        private RangeVisual CreateRangeVisual(out RackVisual rack)
        {
            GameObject rangeRoot = new GameObject("TestRangeVisual");
            _ownedObjects.Add(rangeRoot);

            Transform startPoint = CreateChild(rangeRoot.transform, "StartPoint", RangeLayout.StartPosition);
            Transform perfPoint = CreateChild(rangeRoot.transform, "PerformancePoint", RangeLayout.PerformancePosition);
            Transform scoreboard = CreateChild(rangeRoot.transform, "Scoreboard", RangeLayout.ScoreboardCenter);

            GameObject rackRoot = new GameObject("Rack");
            rackRoot.transform.SetParent(rangeRoot.transform, false);
            rackRoot.transform.position = RangeLayout.RackPosition;

            Transform bowSocket = CreateChild(rackRoot.transform, "BowSocket", new Vector3(-0.30f, 1.0f, 0f));
            Transform quiverSocket = CreateChild(rackRoot.transform, "QuiverSocket", new Vector3(0.30f, 0.9f, 0f));

            // 버튼은 시작 위치(-Z)를 바라보며, PressPoint의 +Z가 거치대 안쪽(누르는 방향)이다.
            Transform bowBtnRoot = CreateChild(rackRoot.transform, "BowButtonRoot", new Vector3(-0.30f, 0.85f, -0.25f));
            Transform bowBtnCap = CreateChild(bowBtnRoot, "Cap", Vector3.zero);
            Transform bowBtnPress = CreateChild(bowBtnRoot, "PressPoint", Vector3.zero);

            Transform quiverBtnRoot = CreateChild(rackRoot.transform, "QuiverButtonRoot", new Vector3(0.30f, 0.85f, -0.25f));
            Transform quiverBtnCap = CreateChild(quiverBtnRoot, "Cap", Vector3.zero);
            Transform quiverBtnPress = CreateChild(quiverBtnRoot, "PressPoint", Vector3.zero);

            rack = rackRoot.AddComponent<RackVisual>();
            rack.Configure(
                bowSocket,
                quiverSocket,
                new[] { bowBtnCap, quiverBtnCap },
                new[] { bowBtnPress, quiverBtnPress });

            RangeVisual rangeVisual = rangeRoot.AddComponent<RangeVisual>();
            rangeVisual.Configure(startPoint, perfPoint, scoreboard, Array.Empty<Transform>(), rack);
            return rangeVisual;
        }

        private LongbowVisual CreateLongbowVisual()
        {
            GameObject bowRoot = new GameObject("TestLongbowVisual");
            bowRoot.SetActive(false);
            _ownedObjects.Add(bowRoot);

            Transform grip = CreateChild(bowRoot.transform, "Grip", Vector3.zero);
            Transform nockPoint = CreateChild(bowRoot.transform, "NockPoint", LongbowShape.GetNockPoint(0f));
            Transform restLeft = CreateChild(bowRoot.transform, "RestLeft", LongbowShape.GetRestPoint(ArrowSide.Left));
            Transform restRight = CreateChild(bowRoot.transform, "RestRight", LongbowShape.GetRestPoint(ArrowSide.Right));
            Transform lockAnchor = CreateChild(bowRoot.transform, "LockMarkerAnchor", new Vector3(0.08f, 0f, 0f));

            Transform[] upperBones = new Transform[LongbowShape.LimbBoneCount];
            Transform[] lowerBones = new Transform[LongbowShape.LimbBoneCount];
            Transform upperParent = bowRoot.transform;
            Transform lowerParent = bowRoot.transform;
            for (int i = 0; i < LongbowShape.LimbBoneCount; i++)
            {
                upperBones[i] = CreateChild(upperParent, $"UpperBone_{i}", new Vector3(0f, 0.12f, 0f));
                lowerBones[i] = CreateChild(lowerParent, $"LowerBone_{i}", new Vector3(0f, -0.12f, 0f));
                upperParent = upperBones[i];
                lowerParent = lowerBones[i];
            }

            Transform upperTip = CreateChild(upperParent, "UpperTip", new Vector3(0f, 0.1f, 0f));
            Transform lowerTip = CreateChild(lowerParent, "LowerTip", new Vector3(0f, -0.1f, 0f));
            Transform upperString = CreateChild(bowRoot.transform, "UpperString", Vector3.zero);
            Transform lowerString = CreateChild(bowRoot.transform, "LowerString", Vector3.zero);

            FlashVisual upperFlash = CreateFlashVisual(upperTip, "UpperFlash");
            FlashVisual lowerFlash = CreateFlashVisual(lowerTip, "LowerFlash");

            LongbowVisual bowVisual = bowRoot.AddComponent<LongbowVisual>();
            bowVisual.Configure(
                grip,
                nockPoint,
                restLeft,
                restRight,
                lockAnchor,
                upperBones,
                lowerBones,
                upperTip,
                lowerTip,
                upperString,
                lowerString,
                upperFlash,
                lowerFlash);

            bowRoot.SetActive(true);
            return bowVisual;
        }

        private QuiverVisual CreateQuiverVisual(
            out Renderer harnessRenderer,
            out MarkerVisual buckleRing,
            out MarkerVisual bodyRing)
        {
            GameObject quiverRoot = new GameObject("TestQuiverVisual");
            quiverRoot.SetActive(false);
            _ownedObjects.Add(quiverRoot);

            Transform mouth = CreateChild(quiverRoot.transform, "Mouth", new Vector3(0f, QuiverVisual.LengthMeters * 0.5f, 0f));
            Transform bodyGrip = CreateChild(quiverRoot.transform, "BodyGrip", new Vector3(0f, -0.03f, 0f));
            Transform buckle = CreateChild(quiverRoot.transform, "Buckle", new Vector3(0f, 0.03f, 0.34f));

            GameObject harnessObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            harnessObj.name = "Harness";
            Object.Destroy(harnessObj.GetComponent<Collider>());
            harnessObj.transform.SetParent(quiverRoot.transform, false);
            harnessRenderer = harnessObj.GetComponent<Renderer>();

            buckleRing = CreateMarkerVisual(buckle, "BuckleDetachRing");
            bodyRing = CreateMarkerVisual(bodyGrip, "BodyDetachRing");

            GameObject collisionRoot = new GameObject("CollisionRoot");
            collisionRoot.transform.SetParent(quiverRoot.transform, false);
            BoxCollider bodyCol = collisionRoot.AddComponent<BoxCollider>();
            bodyCol.size = new Vector3(QuiverVisual.DiameterMeters, QuiverVisual.LengthMeters, QuiverVisual.DiameterMeters);
            collisionRoot.SetActive(false);

            QuiverVisual quiverVisual = quiverRoot.AddComponent<QuiverVisual>();
            quiverVisual.Configure(mouth, bodyGrip, buckle, harnessRenderer, bodyRing, buckleRing, collisionRoot);
            quiverRoot.SetActive(true);
            return quiverVisual;
        }

        private FlashVisual CreateFlashVisual(Transform parent, string name)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.name = name;
            obj.SetActive(false);
            Object.Destroy(obj.GetComponent<Collider>());
            obj.transform.SetParent(parent, false);
            Renderer r = obj.GetComponent<Renderer>();
            FlashVisual flash = obj.AddComponent<FlashVisual>();
            flash.Configure(r, Color.white, 0.15f);
            obj.SetActive(true);
            return flash;
        }

        private MarkerVisual CreateMarkerVisual(Transform parent, string name)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.name = name;
            obj.SetActive(false);
            Object.Destroy(obj.GetComponent<Collider>());
            obj.transform.SetParent(parent, false);
            Renderer r = obj.GetComponent<Renderer>();
            MarkerVisual marker = obj.AddComponent<MarkerVisual>();
            marker.Configure(r, null, null, Color.cyan, Color.red, facesViewer: false);
            obj.SetActive(true);
            return marker;
        }

        private static Transform CreateChild(Transform parent, string name, Vector3 localPosition)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.transform.localPosition = localPosition;
            child.transform.localRotation = Quaternion.identity;
            return child.transform;
        }
    }
}

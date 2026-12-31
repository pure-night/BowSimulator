using System.Collections;
using BowSimulator.Core;
using BowSimulator.Equipment;
using BowSimulator.Flight.Recovery;
using BowSimulator.Gear;
using BowSimulator.RangeArt;
using BowSimulator.Settings;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Gate01Core
{
    public sealed class Gate01CoreTrackingFreezeTests
    {
        private const float Dt = 1f / 80f; // 0.0125s -> 8 frames = 0.100s

        public enum UnloadedFreezeSubject
        {
            Empty,
            WaitingForNewPress,
            UnloadedBow,
            Quiver,
            NormalArrow
        }

        private Scene _scene;
        private RangeGame _game;
        private RangeVisual _range;
        private XROrigin _rig;
        private RangePreferences _options;
        private GameObject _wall;
        private double _now;

        private void Configure(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "ForestRange") return;
            _scene = scene;
            _options = new RangePreferences(null);
            RangeGame game = FindInScene<RangeGame>();
            game.BindPreferences(_options);
            game.UseManualSimulation();
        }

        private T FindInScene<T>() where T : Component
        {
            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }

            Assert.Fail($"Missing {typeof(T).Name}");
            return null;
        }

        [UnitySetUp]
        public IEnumerator Open()
        {
            SceneManager.sceneLoaded += Configure;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= Configure;
            yield return null;
            _game = FindInScene<RangeGame>();
            _game.enabled = false;
            _range = FindInScene<RangeVisual>();
            _rig = FindInScene<XROrigin>();
            _now = Time.unscaledTimeAsDouble;

            // Dedicated scenery wall (layer 0) at Z = -1.0 for clean wall-block verification.
            _wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(_wall, _scene);
            _wall.name = "Gate01CoreFreezeWall";
            _wall.layer = 0;
            _wall.transform.position = new Vector3(-5f, 1.3f, -1.0f);
            _wall.transform.localScale = new Vector3(1.5f, 2.0f, 0.1f);
            Physics.SyncTransforms();
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            if (_wall != null)
            {
                _wall.SetActive(false);
                Object.Destroy(_wall);
                _wall = null;
            }

            SceneManager.sceneLoaded -= Configure;
            if (_scene.IsValid() && _scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        private HandSample MakeSample(
            Vector3 worldPos,
            Quaternion worldRot,
            float grip,
            bool isConnected = true,
            bool hasValidPos = true,
            bool hasEstimatedPos = false,
            bool hasValidRot = true,
            bool hasValidButtons = true,
            bool isMenuPressed = false)
        {
            Transform space = _rig.CameraFloorOffsetObject.transform;
            Pose local = new Pose(space.InverseTransformPoint(worldPos), Quaternion.Inverse(space.rotation) * worldRot);
            return new HandSample(
                isConnected,
                hasValidButtons,
                hasValidRot,
                hasValidPos,
                hasValidPos || hasEstimatedPos,
                local,
                grip,
                default,
                false,
                isMenuPressed,
                false);
        }

        private static HandVisualState GetHand(in WeaponFrameOutput frame, HandSide side)
        {
            return side == HandSide.Left ? frame.LeftHand : frame.RightHand;
        }

        private WeaponFrameOutput TickByRole(HandSide primarySide, in HandSample primary, in HandSample other)
        {
            return primarySide == HandSide.Left
                ? TickSamples(in primary, in other)
                : TickSamples(in other, in primary);
        }

        private WeaponFrameOutput TickSamples(in HandSample left, in HandSample right)
        {
            _now += Dt;
            return _game.Tick(in left, in right, left.LocalPose, right.LocalPose, true, _now, Dt);
        }

        [TestCase(UnloadedFreezeSubject.Empty)]
        [TestCase(UnloadedFreezeSubject.WaitingForNewPress)]
        [TestCase(UnloadedFreezeSubject.UnloadedBow)]
        [TestCase(UnloadedFreezeSubject.Quiver)]
        [TestCase(UnloadedFreezeSubject.NormalArrow)]
        public void FullLoss_UnloadedStates_FreezeLastDisplayedPoseAndRotationUntil0Point1sThenResumeAndBlockWall(
            UnloadedFreezeSubject subject)
        {
            Vector3 posA = new Vector3(-5f, 1.3f, -0.35f);
            Quaternion rotA = Quaternion.Euler(12f, 25f, -15f);
            Vector3 posB = new Vector3(-5f, 1.3f, -1.75f); // Other side of wall at Z = -1.0
            Quaternion rotB = Quaternion.Euler(-18f, -40f, 22f);
            Vector3 otherIdle = new Vector3(-5.9f, 1.3f, -0.35f);

            Transform itemTransform = null;
            float activeGrip = 0f;
            int arrowId = 0;

            switch (subject)
            {
                case UnloadedFreezeSubject.Empty:
                    activeGrip = 0f;
                    break;

                case UnloadedFreezeSubject.WaitingForNewPress:
                {
                    // Enter WaitingForNewPress by opening menu while holding grip, then closing menu while still holding grip.
                    activeGrip = 1f;
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(posA, rotA, 0f));
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f, isMenuPressed: true), MakeSample(posA, rotA, 1f));
                    // Release menu button, then press again to close menu while right grip stays 1.0 -> WaitingForNewPress.
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f, isMenuPressed: false), MakeSample(posA, rotA, 1f));
                    WeaponFrameOutput closed = TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f, isMenuPressed: true), MakeSample(posA, rotA, 1f));
                    Assert.AreEqual(HandState.WaitingForNewPress, closed.RightHand.State);
                    break;
                }

                case UnloadedFreezeSubject.UnloadedBow:
                {
                    activeGrip = 1f;
                    Vector3 bowRack = _range.Rack.BowSocket.position;
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(bowRack, Quaternion.identity, 0f));
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(bowRack, Quaternion.identity, 1f));
                    // Route around rack and wall (+X side of wall) before reaching posA.
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(bowRack - Vector3.forward * 0.6f, Quaternion.identity, 1f));
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(new Vector3(-3.2f, 1.3f, -3.6f), Quaternion.identity, 1f));
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(new Vector3(-3.2f, 1.3f, -0.35f), Quaternion.identity, 1f));
                    itemTransform = FindInScene<LongbowVisual>().transform;
                    break;
                }

                case UnloadedFreezeSubject.Quiver:
                {
                    activeGrip = 1f;
                    Vector3 quiverRack = _range.Rack.QuiverSocket.position;
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(quiverRack, Quaternion.identity, 0f));
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(quiverRack, Quaternion.identity, 1f));
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(quiverRack - Vector3.forward * 0.6f, Quaternion.identity, 1f));
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(new Vector3(-3.2f, 1.3f, -3.6f), Quaternion.identity, 1f));
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(new Vector3(-3.2f, 1.3f, -0.35f), Quaternion.identity, 1f));
                    itemTransform = FindInScene<QuiverVisual>().transform;
                    break;
                }

                case UnloadedFreezeSubject.NormalArrow:
                {
                    activeGrip = 1f;
                    arrowId = _game.Arrows.SpawnDroppedArrowForTest(posA, rotA);
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(posA, rotA, 0f));
                    TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(posA, rotA, 1f));
                    Assert.AreEqual(arrowId, _game.Arrows.GetHeldArrowId(HandSide.Right));
                    Assert.IsTrue(_game.Arrows.TryGetArrowInstance(arrowId, out itemTransform, out _, out _));
                    break;
                }
            }

            // Settle at (posA, rotA) for 15 frames (>0.1s pickup blend) so hand and item match posA/rotA cleanly.
            WeaponFrameOutput settled = default;
            for (int i = 0; i < 15; i++)
            {
                settled = TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(posA, rotA, activeGrip));
            }

            Vector3 expectedHandPos = settled.RightHand.VirtualPosition;
            Quaternion expectedHandRot = settled.RightHand.VirtualRotation;
            Vector3 expectedItemPos = itemTransform != null ? itemTransform.position : Vector3.zero;
            Quaternion expectedItemRot = itemTransform != null ? itemTransform.rotation : Quaternion.identity;

            Assert.That(Vector3.Distance(expectedHandPos, posA), Is.LessThan(0.01f), $"Settle failed for {subject}");
            Assert.That(Quaternion.Angle(expectedHandRot, rotA), Is.LessThan(0.5f), $"Settle rot failed for {subject}");

            // Step 1: Hard FullLoss (disconnected).
            WeaponFrameOutput lostFrame = TickSamples(
                MakeSample(otherIdle, Quaternion.identity, 0f),
                MakeSample(posA, rotA, activeGrip, isConnected: false, hasValidPos: false));
            Assert.AreEqual(TrackingState.FullLoss, lostFrame.RightHand.TrackingState);
            Assert.That(Vector3.Distance(lostFrame.RightHand.VirtualPosition, expectedHandPos), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(lostFrame.RightHand.VirtualRotation, expectedHandRot), Is.LessThan(0.1f));

            // Step 2: Reconnect at DIFFERENT pose (posB, rotB) on the OTHER side of the wall.
            // Frames 1..7 (0.0125s .. 0.0875s, < 0.1s): MUST remain frozen at last displayed pose & rotation!
            for (int f = 1; f <= 7; f++)
            {
                WeaponFrameOutput returning = TickSamples(
                    MakeSample(otherIdle, Quaternion.identity, 0f),
                    MakeSample(posB, rotB, activeGrip, isConnected: true, hasValidPos: true));

                float handPosErr = Vector3.Distance(returning.RightHand.VirtualPosition, expectedHandPos);
                float handRotErr = Quaternion.Angle(returning.RightHand.VirtualRotation, expectedHandRot);
                float itemPosErr = itemTransform != null ? Vector3.Distance(itemTransform.position, expectedItemPos) : 0f;
                float itemRotErr = itemTransform != null ? Quaternion.Angle(itemTransform.rotation, expectedItemRot) : 0f;

                if (f == 1 || f == 7)
                {
                    TestContext.WriteLine(
                        $"[D2-Freeze] subject={subject} frame={f}/8: state={returning.RightHand.TrackingState}, " +
                        $"handPosErr={handPosErr:F4}m, handRotErr={handRotErr:F2}deg, " +
                        $"itemPosErr={itemPosErr:F4}m, itemRotErr={itemRotErr:F2}deg");
                }

                Assert.AreEqual(TrackingState.FullLoss, returning.RightHand.TrackingState, $"{subject} frame {f}");
                Assert.IsTrue(returning.RightHand.IsLocked, $"{subject} frame {f}");
                Assert.That(handPosErr, Is.LessThan(0.001f), $"{subject} hand position jumped on frame {f}");
                Assert.That(handRotErr, Is.LessThan(0.1f), $"{subject} hand rotation jumped on frame {f}");

                if (subject == UnloadedFreezeSubject.UnloadedBow)
                {
                    Assert.That(Vector3.Distance(returning.Weapon.GripPosition, expectedHandPos), Is.LessThan(0.001f), $"Bow Weapon.GripPosition jumped on frame {f}");
                    Assert.That(Quaternion.Angle(returning.Weapon.BowRotation, expectedHandRot), Is.LessThan(0.1f), $"Bow Weapon.BowRotation jumped on frame {f}");
                }

                if (itemTransform != null)
                {
                    Assert.That(itemPosErr, Is.LessThan(0.001f), $"{subject} physical item position jumped on frame {f}");
                    Assert.That(itemRotErr, Is.LessThan(0.1f), $"{subject} physical item rotation jumped on frame {f}");
                }
            }

            // Step 3: Frame 8 (exact 0.100s continuous visibility) -> resumes cleanly at (posB, rotB)!
            WeaponFrameOutput resumed = TickSamples(
                MakeSample(otherIdle, Quaternion.identity, 0f),
                MakeSample(posB, rotB, activeGrip, isConnected: true, hasValidPos: true));

            float resumedHandPosErr = Vector3.Distance(resumed.RightHand.VirtualPosition, posB);
            float resumedHandRotErr = Quaternion.Angle(resumed.RightHand.VirtualRotation, rotB);
            TestContext.WriteLine(
                $"[D2-Resume] subject={subject} frame=8/8: state={resumed.RightHand.TrackingState}, " +
                $"posErrToB={resumedHandPosErr:F4}m, rotErrToB={resumedHandRotErr:F2}deg");

            Assert.AreEqual(TrackingState.Normal, resumed.RightHand.TrackingState, $"{subject} must resume Normal at 0.1s");
            Assert.IsFalse(resumed.RightHand.IsLocked, $"{subject} must unlock at 0.1s");
            Assert.That(resumedHandPosErr, Is.LessThan(0.01f), $"{subject} must resume at posB without wall sweep from posA");
            Assert.That(resumedHandRotErr, Is.LessThan(0.5f), $"{subject} must resume at rotB");

            if (itemTransform != null)
            {
                Assert.That(Vector3.Distance(itemTransform.position, posB), Is.LessThan(0.05f), $"{subject} item must move to posB");
                Assert.That(Quaternion.Angle(itemTransform.rotation, rotB), Is.LessThan(1.0f), $"{subject} item must rotate to rotB");
            }

            // Step 4: Continuous movement from posB (Z=-1.75) toward posA (Z=-0.35) MUST be blocked by wall at Z=-1.0!
            WeaponFrameOutput blocked = TickSamples(
                MakeSample(otherIdle, Quaternion.identity, 0f),
                MakeSample(posA, rotB, activeGrip, isConnected: true, hasValidPos: true));

            TestContext.WriteLine(
                $"[D2-WallBlock] subject={subject}: blockedZ={blocked.RightHand.VirtualPosition.z:F4} (wall at -1.0)");
            Assert.Less(blocked.RightHand.VirtualPosition.z, -1.0f, $"{subject} continuous move after resume must be blocked by wall.");
        }

        [TestCase(HandSide.Left)]
        [TestCase(HandSide.Right)]
        public void FullLoss_UnloadedBowHandOnly_OppositeNormalArrowAtReturningPoseB_BlocksNockAndKeepsPoseAUntil0Point1s(
            HandSide bowHand)
        {
            HandSide arrowHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
            WeaponControllerBehaviour weapon = _game.GetComponent<WeaponControllerBehaviour>();
            LongbowVisual bowVisual = FindInScene<LongbowVisual>();
            Transform bowTransform = bowVisual.transform;

            Vector3 posA = new Vector3(-5.0f, 1.35f, -0.35f);
            Quaternion rotA = Quaternion.Euler(12f, 25f, -15f);
            Vector3 posB = new Vector3(-3.8f, 1.45f, -0.25f);
            Quaternion rotB = Quaternion.Euler(-18f, -40f, 22f);
            Vector3 arrowIdleA = new Vector3(-3.5f, 1.35f, -0.35f);

            Assert.Greater(Vector3.Distance(posA, posB), 1.0f);
            Assert.Greater(Quaternion.Angle(rotA, rotB), 45f);

            // 1) Grab unloaded bow with bowHand from rack and route cleanly to posA.
            Vector3 bowRack = _range.Rack.BowSocket.position;
            TickByRole(bowHand, MakeSample(bowRack, Quaternion.identity, 0f), MakeSample(arrowIdleA, Quaternion.identity, 0f));
            TickByRole(bowHand, MakeSample(bowRack, Quaternion.identity, 1f), MakeSample(arrowIdleA, Quaternion.identity, 0f));
            TickByRole(bowHand, MakeSample(bowRack - Vector3.forward * 0.6f, Quaternion.identity, 1f), MakeSample(arrowIdleA, Quaternion.identity, 0f));
            TickByRole(bowHand, MakeSample(new Vector3(-3.2f, 1.35f, -3.6f), Quaternion.identity, 1f), MakeSample(arrowIdleA, Quaternion.identity, 0f));
            TickByRole(bowHand, MakeSample(new Vector3(-3.2f, 1.35f, -0.35f), Quaternion.identity, 1f), MakeSample(arrowIdleA, Quaternion.identity, 0f));

            // 2) Opposite hand grabs a normal dropped arrow well away from posA's resting nock.
            int arrowId = _game.Arrows.SpawnDroppedArrowForTest(arrowIdleA, Quaternion.identity);
            TickByRole(bowHand, MakeSample(posA, rotA, 1f), MakeSample(arrowIdleA, Quaternion.identity, 0f));
            TickByRole(bowHand, MakeSample(posA, rotA, 1f), MakeSample(arrowIdleA, Quaternion.identity, 1f));
            Assert.AreEqual(arrowId, _game.Arrows.GetHeldArrowId(arrowHand));

            // Settle bow at (posA, rotA) and arrow at arrowIdleA for 15 frames (>0.1s blend).
            WeaponFrameOutput settled = default;
            for (int i = 0; i < 15; i++)
            {
                settled = TickByRole(bowHand, MakeSample(posA, rotA, 1f), MakeSample(arrowIdleA, Quaternion.identity, 1f));
            }

            HandVisualState settledBowVis = GetHand(in settled, bowHand);
            Vector3 expectedHandPosA = settledBowVis.VirtualPosition;
            Quaternion expectedHandRotA = settledBowVis.VirtualRotation;
            Vector3 expectedSnapGripA = settled.Weapon.GripPosition;
            Quaternion expectedSnapRotA = settled.Weapon.BowRotation;
            Vector3 expectedBowRootPosA = bowTransform.position;
            Quaternion expectedBowRootRotA = bowTransform.rotation;

            Assert.AreEqual(HandState.HoldingBow, settledBowVis.State);
            Assert.AreEqual(HandState.HoldingArrow, GetHand(in settled, arrowHand).State);
            Assert.IsFalse(settled.Weapon.HasArrowNocked);
            Assert.That(Vector3.Distance(expectedHandPosA, posA), Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(expectedHandRotA, rotA), Is.LessThan(0.5f));

            // 3) Only bowHand enters FullLoss (disconnected); arrowHand stays Normal.
            WeaponFrameOutput lost = TickByRole(
                bowHand,
                MakeSample(posA, rotA, 1f, isConnected: false, hasValidPos: false),
                MakeSample(arrowIdleA, Quaternion.identity, 1f));
            Assert.AreEqual(TrackingState.FullLoss, GetHand(in lost, bowHand).TrackingState);
            Assert.IsTrue(GetHand(in lost, bowHand).IsLocked);
            Assert.AreEqual(TrackingState.Normal, GetHand(in lost, arrowHand).TrackingState);
            Assert.IsFalse(GetHand(in lost, arrowHand).IsLocked);
            Assert.IsFalse(lost.Weapon.IsSafetyLocked);

            // 4) Reconnect bowHand at B (grip maintained) AND on the very first 0.0125s frame align normal arrowHand to B's resting nock!
            Vector3 bRestingNockPos = posB + (rotB * weapon.Session.Profile.GetLocalRestingNockPosition());
            Quaternion bArrowRot = rotB;

            int nockEventsBeforeConfirm = 0;
            for (int f = 1; f <= 7; f++)
            {
                WeaponFrameOutput returning = TickByRole(
                    bowHand,
                    MakeSample(posB, rotB, 1f, isConnected: true, hasValidPos: true),
                    MakeSample(bRestingNockPos, bArrowRot, 1f, isConnected: true, hasValidPos: true));

                HandVisualState bowVis = GetHand(in returning, bowHand);
                HandVisualState arrowVis = GetHand(in returning, arrowHand);

                if (returning.Events.HasArrowNocked)
                {
                    nockEventsBeforeConfirm++;
                }

                float handPosErr = Vector3.Distance(bowVis.VirtualPosition, expectedHandPosA);
                float handRotErr = Quaternion.Angle(bowVis.VirtualRotation, expectedHandRotA);
                float snapPosErr = Vector3.Distance(returning.Weapon.GripPosition, expectedSnapGripA);
                float snapRotErr = Quaternion.Angle(returning.Weapon.BowRotation, expectedSnapRotA);
                float physPosErr = Vector3.Distance(bowTransform.position, expectedBowRootPosA);
                float physRotErr = Quaternion.Angle(bowTransform.rotation, expectedBowRootRotA);
                float arrowDistToBNock = Vector3.Distance(arrowVis.VirtualPosition, bRestingNockPos);

                if (f <= 2 || f == 7)
                {
                    TestContext.WriteLine(
                        $"[P1-3 BowFullLoss] bowHand={bowHand} frame={f}/8: bowTrack={bowVis.TrackingState}, bowLocked={bowVis.IsLocked}, " +
                        $"nockedEvt={returning.Events.HasArrowNocked}, hasNocked={returning.Weapon.HasArrowNocked}, weaponLocked={returning.Weapon.IsSafetyLocked}, " +
                        $"handErr=({handPosErr:F4}m,{handRotErr:F2}deg), snapErr=({snapPosErr:F4}m,{snapRotErr:F2}deg), " +
                        $"physErr=({physPosErr:F4}m,{physRotErr:F2}deg), arrowDistToBNock={arrowDistToBNock:F4}m");
                }

                Assert.AreEqual(TrackingState.FullLoss, bowVis.TrackingState, $"bowHand={bowHand} frame {f}");
                Assert.IsTrue(bowVis.IsLocked, $"bowHand={bowHand} frame {f}");
                Assert.AreEqual(TrackingState.Normal, arrowVis.TrackingState, $"bowHand={bowHand} frame {f}");
                Assert.IsFalse(arrowVis.IsLocked, $"bowHand={bowHand} frame {f}");
                Assert.That(arrowDistToBNock, Is.LessThan(0.001f), $"Normal arrow hand must sit at B resting nock (frame {f})");
                Assert.IsFalse(returning.Events.HasArrowNocked, $"Must NOT nock before 0.1s confirm (bowHand={bowHand}, frame {f})");
                Assert.IsFalse(returning.Weapon.HasArrowNocked, $"Weapon must remain unloaded before 0.1s confirm (bowHand={bowHand}, frame {f})");
                Assert.IsFalse(returning.Weapon.IsSafetyLocked, $"Unloaded bow must not enter weapon lock (bowHand={bowHand}, frame {f})");
                Assert.AreEqual(0, _game.Arrows.NockedArrowId, $"NockedArrowId must stay 0 (bowHand={bowHand}, frame {f})");
                Assert.AreEqual(arrowId, _game.Arrows.GetHeldArrowId(arrowHand), $"Arrow must stay held (bowHand={bowHand}, frame {f})");
                Assert.That(handPosErr, Is.LessThan(0.001f), $"Bow hand virtual position jumped from A (bowHand={bowHand}, frame {f})");
                Assert.That(handRotErr, Is.LessThan(0.1f), $"Bow hand virtual rotation jumped from A (bowHand={bowHand}, frame {f})");
                Assert.That(snapPosErr, Is.LessThan(0.001f), $"Weapon snapshot GripPosition jumped from A (bowHand={bowHand}, frame {f})");
                Assert.That(snapRotErr, Is.LessThan(0.1f), $"Weapon snapshot BowRotation jumped from A (bowHand={bowHand}, frame {f})");
                Assert.That(physPosErr, Is.LessThan(0.001f), $"Physical bow position jumped from A (bowHand={bowHand}, frame {f})");
                Assert.That(physRotErr, Is.LessThan(0.1f), $"Physical bow rotation jumped from A (bowHand={bowHand}, frame {f})");
            }

            Assert.AreEqual(0, nockEventsBeforeConfirm, "Total nock count before 0.1s confirm must be 0.");

            // 5) Frame 8 (0.100s confirmed): both hand locks clear -> bow resumes at B and normal nock triggers (= 1)!
            WeaponFrameOutput confirmed = TickByRole(
                bowHand,
                MakeSample(posB, rotB, 1f, isConnected: true, hasValidPos: true),
                MakeSample(bRestingNockPos, bArrowRot, 1f, isConnected: true, hasValidPos: true));

            HandVisualState confirmedBowVis = GetHand(in confirmed, bowHand);
            HandVisualState confirmedArrowVis = GetHand(in confirmed, arrowHand);

            TestContext.WriteLine(
                $"[P1-3 Confirm] bowHand={bowHand} frame=8/8: bowTrack={confirmedBowVis.TrackingState}, bowLocked={confirmedBowVis.IsLocked}, " +
                $"nockedEvt={confirmed.Events.HasArrowNocked}, hasNocked={confirmed.Weapon.HasArrowNocked}, " +
                $"nockedId={_game.Arrows.NockedArrowId}, snapDistToB={Vector3.Distance(confirmed.Weapon.GripPosition, posB):F4}m");

            Assert.AreEqual(TrackingState.Normal, confirmedBowVis.TrackingState);
            Assert.IsFalse(confirmedBowVis.IsLocked);
            Assert.IsFalse(confirmedArrowVis.IsLocked);
            Assert.IsTrue(confirmed.Events.HasArrowNocked, $"Normal nock must trigger once after 0.1s confirm (bowHand={bowHand})");
            Assert.IsTrue(confirmed.Weapon.HasArrowNocked);
            Assert.AreEqual(arrowId, _game.Arrows.NockedArrowId);
            Assert.AreEqual(HandState.ArrowNocked, confirmedArrowVis.State);
            Assert.That(Vector3.Distance(confirmed.Weapon.GripPosition, posB), Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(confirmed.Weapon.BowRotation, rotB), Is.LessThan(0.5f));
        }

        [TestCase(HandSide.Left)]
        [TestCase(HandSide.Right)]
        public void FullLoss_ArrowHandOnly_NormalBowAtB_BlocksNockAndKeepsArrowAtAUntil0Point1s(HandSide bowHand)
        {
            HandSide arrowHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
            WeaponControllerBehaviour weapon = _game.GetComponent<WeaponControllerBehaviour>();

            Vector3 bowPos = new Vector3(-3.8f, 1.45f, -0.25f);
            Quaternion bowRot = Quaternion.Euler(-15f, -30f, 18f);
            Vector3 arrowPosA = new Vector3(-5.0f, 1.35f, -0.35f);
            Quaternion arrowRotA = Quaternion.Euler(16f, 32f, -12f);

            // 1) Grab bow with bowHand and settle at (bowPos, bowRot).
            Vector3 bowRack = _range.Rack.BowSocket.position;
            TickByRole(bowHand, MakeSample(bowRack, Quaternion.identity, 0f), MakeSample(arrowPosA, arrowRotA, 0f));
            TickByRole(bowHand, MakeSample(bowRack, Quaternion.identity, 1f), MakeSample(arrowPosA, arrowRotA, 0f));
            TickByRole(bowHand, MakeSample(bowRack - Vector3.forward * 0.6f, Quaternion.identity, 1f), MakeSample(arrowPosA, arrowRotA, 0f));
            TickByRole(bowHand, MakeSample(new Vector3(-3.2f, 1.35f, -3.6f), Quaternion.identity, 1f), MakeSample(arrowPosA, arrowRotA, 0f));

            // 2) Grab normal arrow with arrowHand at (arrowPosA, arrowRotA).
            int arrowId = _game.Arrows.SpawnDroppedArrowForTest(arrowPosA, arrowRotA);
            Assert.IsTrue(_game.Arrows.TryGetArrowInstance(arrowId, out Transform arrowTransform, out _, out _));
            TickByRole(bowHand, MakeSample(bowPos, bowRot, 1f), MakeSample(arrowPosA, arrowRotA, 0f));
            TickByRole(bowHand, MakeSample(bowPos, bowRot, 1f), MakeSample(arrowPosA, arrowRotA, 1f));
            Assert.AreEqual(arrowId, _game.Arrows.GetHeldArrowId(arrowHand));

            WeaponFrameOutput settled = default;
            for (int i = 0; i < 15; i++)
            {
                settled = TickByRole(bowHand, MakeSample(bowPos, bowRot, 1f), MakeSample(arrowPosA, arrowRotA, 1f));
            }

            Vector3 expectedArrowHandPosA = GetHand(in settled, arrowHand).VirtualPosition;
            Quaternion expectedArrowHandRotA = GetHand(in settled, arrowHand).VirtualRotation;
            Vector3 expectedArrowPosA = arrowTransform.position;
            Quaternion expectedArrowRotA = arrowTransform.rotation;

            // 3) Only arrowHand enters FullLoss.
            WeaponFrameOutput lost = TickByRole(
                bowHand,
                MakeSample(bowPos, bowRot, 1f),
                MakeSample(arrowPosA, arrowRotA, 1f, isConnected: false, hasValidPos: false));
            Assert.AreEqual(TrackingState.FullLoss, GetHand(in lost, arrowHand).TrackingState);
            Assert.IsFalse(GetHand(in lost, bowHand).IsLocked);

            // 4) Arrow hand reconnects directly at bow's resting nock; frames 1..7 must NOT nock and must keep arrow frozen at A!
            Vector3 bowRestingNock = bowPos + (bowRot * weapon.Session.Profile.GetLocalRestingNockPosition());
            for (int f = 1; f <= 7; f++)
            {
                WeaponFrameOutput returning = TickByRole(
                    bowHand,
                    MakeSample(bowPos, bowRot, 1f),
                    MakeSample(bowRestingNock, bowRot, 1f, isConnected: true, hasValidPos: true));

                HandVisualState arrowVis = GetHand(in returning, arrowHand);
                Assert.AreEqual(TrackingState.FullLoss, arrowVis.TrackingState, $"arrowHand={arrowHand} frame {f}");
                Assert.IsTrue(arrowVis.IsLocked, $"arrowHand={arrowHand} frame {f}");
                Assert.IsFalse(returning.Events.HasArrowNocked, $"Must NOT nock while arrow hand is locked (frame {f})");
                Assert.IsFalse(returning.Weapon.HasArrowNocked);
                Assert.That(Vector3.Distance(arrowVis.VirtualPosition, expectedArrowHandPosA), Is.LessThan(0.001f));
                Assert.That(Quaternion.Angle(arrowVis.VirtualRotation, expectedArrowHandRotA), Is.LessThan(0.1f));
                Assert.That(Vector3.Distance(arrowTransform.position, expectedArrowPosA), Is.LessThan(0.001f));
                Assert.That(Quaternion.Angle(arrowTransform.rotation, expectedArrowRotA), Is.LessThan(0.1f));
            }

            // 5) Frame 8 (0.100s confirmed): arrow hand unlocks and nocks cleanly (= 1).
            WeaponFrameOutput confirmed = TickByRole(
                bowHand,
                MakeSample(bowPos, bowRot, 1f),
                MakeSample(bowRestingNock, bowRot, 1f, isConnected: true, hasValidPos: true));
            Assert.AreEqual(TrackingState.Normal, GetHand(in confirmed, arrowHand).TrackingState);
            Assert.IsFalse(GetHand(in confirmed, arrowHand).IsLocked);
            Assert.IsTrue(confirmed.Events.HasArrowNocked);
            Assert.IsTrue(confirmed.Weapon.HasArrowNocked);
            Assert.AreEqual(arrowId, _game.Arrows.NockedArrowId);
        }

        [TestCase(HandSide.Left)]
        [TestCase(HandSide.Right)]
        public void BriefOcclusion_UnloadedBowHand_RemainsUnlockedAndAllowsNormalNock(HandSide bowHand)
        {
            HandSide arrowHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
            WeaponControllerBehaviour weapon = _game.GetComponent<WeaponControllerBehaviour>();

            Vector3 bowPos = new Vector3(-3.8f, 1.45f, -0.25f);
            Quaternion bowRot = Quaternion.Euler(8f, -15f, 5f);
            Vector3 arrowIdle = new Vector3(-3.1f, 1.45f, -0.25f);

            Vector3 bowRack = _range.Rack.BowSocket.position;
            TickByRole(bowHand, MakeSample(bowRack, Quaternion.identity, 0f), MakeSample(arrowIdle, Quaternion.identity, 0f));
            TickByRole(bowHand, MakeSample(bowRack, Quaternion.identity, 1f), MakeSample(arrowIdle, Quaternion.identity, 0f));
            TickByRole(bowHand, MakeSample(bowRack - Vector3.forward * 0.6f, Quaternion.identity, 1f), MakeSample(arrowIdle, Quaternion.identity, 0f));
            TickByRole(bowHand, MakeSample(new Vector3(-3.2f, 1.45f, -3.6f), Quaternion.identity, 1f), MakeSample(arrowIdle, Quaternion.identity, 0f));

            int arrowId = _game.Arrows.SpawnDroppedArrowForTest(arrowIdle, Quaternion.identity);
            TickByRole(bowHand, MakeSample(bowPos, bowRot, 1f), MakeSample(arrowIdle, Quaternion.identity, 0f));
            TickByRole(bowHand, MakeSample(bowPos, bowRot, 1f), MakeSample(arrowIdle, Quaternion.identity, 1f));
            for (int i = 0; i < 15; i++)
            {
                TickByRole(bowHand, MakeSample(bowPos, bowRot, 1f), MakeSample(arrowIdle, Quaternion.identity, 1f));
            }

            // Simple occlusion (BriefOcclusion): connected + validRot + validButtons + estimatedPos, NO FullLoss lock!
            Vector3 occludedBowPos = bowPos + new Vector3(0.005f, 0f, 0f);
            Vector3 occludedRestingNock = occludedBowPos + (bowRot * weapon.Session.Profile.GetLocalRestingNockPosition());
            WeaponFrameOutput occluded = TickByRole(
                bowHand,
                MakeSample(occludedBowPos, bowRot, 1f, isConnected: true, hasValidPos: false, hasEstimatedPos: true),
                MakeSample(occludedRestingNock, bowRot, 1f, isConnected: true, hasValidPos: true));

            HandVisualState bowVis = GetHand(in occluded, bowHand);
            Assert.AreEqual(TrackingState.BriefOcclusion, bowVis.TrackingState);
            Assert.IsFalse(bowVis.IsLocked, "BriefOcclusion on unloaded bow must NOT lock the bow hand.");
            Assert.IsTrue(occluded.Events.HasArrowNocked, "Normal nock must remain allowed during simple occlusion.");
            Assert.IsTrue(occluded.Weapon.HasArrowNocked);
            Assert.AreEqual(arrowId, _game.Arrows.NockedArrowId);
        }

        [TestCase(UnloadedFreezeSubject.UnloadedBow)]
        [TestCase(UnloadedFreezeSubject.Quiver)]
        [TestCase(UnloadedFreezeSubject.NormalArrow)]
        public void FullLoss_HoldReleaseDuringLock_DropsItemAtFrozenPoseABeforeFirstPhysicsStepWithoutMounting(
            UnloadedFreezeSubject subject)
        {
            Vector3 otherIdle = new Vector3(-5.9f, 1.3f, -0.35f);
            // Sync BodySlots to the rig's active StartPosition before sampling Left/Right hip slot centers.
            TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(_range.Rack.BowSocket.position - Vector3.forward * 0.6f, Quaternion.identity, 0f));

            Vector3 posA = _game.Slots.Center(BodySlots.Left);
            Quaternion rotA = Quaternion.Euler(14f, 28f, -16f);
            Vector3 posB = _game.Slots.Center(BodySlots.Right);
            Quaternion rotB = Quaternion.Euler(-22f, -35f, 18f);

            Assert.Greater(Vector3.Distance(posA, posB), 0.30f, "A and B positions must be clearly separated.");
            Assert.Greater(Quaternion.Angle(rotA, rotB), 40f, "A and B rotations must be clearly separated.");

            Transform itemTransform = null;
            Rigidbody itemBody = null;
            int arrowId = 0;

            if (subject == UnloadedFreezeSubject.UnloadedBow)
            {
                Vector3 bowRack = _range.Rack.BowSocket.position;
                TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(bowRack, Quaternion.identity, 0f));
                TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(bowRack, Quaternion.identity, 1f));
                TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(bowRack - Vector3.forward * 0.6f, Quaternion.identity, 1f));
                LongbowVisual bowVisual = FindInScene<LongbowVisual>();
                itemTransform = bowVisual.transform;
                itemBody = bowVisual.GetComponent<Rigidbody>();
            }
            else if (subject == UnloadedFreezeSubject.Quiver)
            {
                Vector3 quiverRack = _range.Rack.QuiverSocket.position;
                TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(quiverRack, Quaternion.identity, 0f));
                TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(quiverRack, Quaternion.identity, 1f));
                TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(quiverRack - Vector3.forward * 0.6f, Quaternion.identity, 1f));
                QuiverVisual quiverVisual = FindInScene<QuiverVisual>();
                itemTransform = quiverVisual.transform;
                itemBody = quiverVisual.GetComponent<Rigidbody>();
            }
            else
            {
                arrowId = _game.Arrows.SpawnDroppedArrowForTest(posA, rotA);
                TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(posA, rotA, 0f));
                TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(posA, rotA, 1f));
                Assert.AreEqual(arrowId, _game.Arrows.GetHeldArrowId(HandSide.Right));
                Assert.IsTrue(_game.Arrows.TryGetArrowInstance(arrowId, out itemTransform, out _, out _));
                itemBody = itemTransform.GetComponent<Rigidbody>();
            }

            // Settle hand and physical item at empty left-hip slot pose (posA, rotA).
            WeaponFrameOutput settled = default;
            for (int i = 0; i < 15; i++)
            {
                settled = TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(posA, rotA, 1f));
            }

            Vector3 expectedItemPosA = itemTransform.position;
            Quaternion expectedItemRotA = itemTransform.rotation;
            Assert.That(Vector3.Distance(settled.RightHand.VirtualPosition, posA), Is.LessThan(0.01f), $"Settle pos failed for {subject}");
            Assert.That(Quaternion.Angle(settled.RightHand.VirtualRotation, rotA), Is.LessThan(0.5f), $"Settle rot failed for {subject}");
            Assert.That(Quaternion.Angle(expectedItemRotA, rotA), Is.LessThan(0.5f), $"Item settle rot failed for {subject}");

            // Disconnect at A and release Hold grip during FullLoss.
            TickSamples(
                MakeSample(otherIdle, Quaternion.identity, 0f),
                MakeSample(posA, rotA, 0f, isConnected: false, hasValidPos: false));

            // 7 return frames (< 0.1s) at clearly separated empty right-hip slot pose (posB, rotB):
            // still locked -> must NOT drop or mount yet, and physical item must stay frozen at A!
            for (int f = 1; f <= 7; f++)
            {
                WeaponFrameOutput mid = TickSamples(
                    MakeSample(otherIdle, Quaternion.identity, 0f),
                    MakeSample(posB, rotB, 0f, isConnected: true, hasValidPos: true));
                Assert.AreEqual(TrackingState.FullLoss, mid.RightHand.TrackingState);
                Assert.IsFalse(mid.Events.HasDroppedBow || mid.Events.HasDroppedQuiver || mid.Events.HasDroppedArrow);
                Assert.AreEqual(-1, mid.Events.MountedBowSlotId);
                Assert.AreEqual(-1, mid.Events.MountedQuiverSlotId);
                Assert.That(Vector3.Distance(itemTransform.position, expectedItemPosA), Is.LessThan(0.001f), $"{subject} moved during lock frame {f}");
                Assert.That(Quaternion.Angle(itemTransform.rotation, expectedItemRotA), Is.LessThan(0.1f), $"{subject} rotated during lock frame {f}");
            }

            // 8th frame (0.100s confirmed) at (posB, rotB): Hold button released ->
            // BEFORE first physics step, physical item MUST drop at A's exact position & rotation, speed 0, unmounted (02 L954)!
            WeaponFrameOutput end = TickSamples(
                MakeSample(otherIdle, Quaternion.identity, 0f),
                MakeSample(posB, rotB, 0f, isConnected: true, hasValidPos: true));

            float dropPosErrToA = Vector3.Distance(itemTransform.position, expectedItemPosA);
            float dropRotErrToA = Quaternion.Angle(itemTransform.rotation, expectedItemRotA);
            float dropPosDistToB = Vector3.Distance(itemTransform.position, posB);
            float dropRotDistToB = Quaternion.Angle(itemTransform.rotation, rotB);

            TestContext.WriteLine(
                $"[P2-1 HoldDrop] subject={subject}: handAtB={Vector3.Distance(end.RightHand.VirtualPosition, posB):F4}m, " +
                $"itemErrToA=({dropPosErrToA:F4}m,{dropRotErrToA:F2}deg), itemDistToB=({dropPosDistToB:F4}m,{dropRotDistToB:F2}deg), " +
                $"kinematic={(itemBody != null ? itemBody.isKinematic.ToString() : "null")}, " +
                $"gravity={(itemBody != null ? itemBody.useGravity.ToString() : "null")}");

            Assert.AreEqual(TrackingState.Normal, end.RightHand.TrackingState);
            Assert.AreEqual(HandState.Empty, end.RightHand.State);
            Assert.AreEqual(-1, end.Events.MountedBowSlotId, $"{subject} must NOT mount on lock-end Hold drop.");
            Assert.AreEqual(-1, end.Events.MountedQuiverSlotId, $"{subject} must NOT mount on lock-end Hold drop.");
            Assert.IsFalse(end.Events.HasStoredArrowInQuiver, $"{subject} must NOT store in quiver on lock-end Hold drop.");

            Assert.That(dropPosErrToA, Is.LessThan(0.001f), $"{subject} physical drop position must stay at A before first physics step.");
            Assert.That(dropRotErrToA, Is.LessThan(0.1f), $"{subject} physical drop rotation must stay at A before first physics step.");
            Assert.Greater(dropPosDistToB, 0.25f, $"{subject} physical drop position must NOT jump to B.");
            Assert.Greater(dropRotDistToB, 30f, $"{subject} physical drop rotation must NOT jump to B.");

            Assert.IsNotNull(itemBody, $"{subject} must have a Rigidbody for natural fall.");
            Assert.IsFalse(itemBody.isKinematic, $"{subject} Rigidbody must be dynamic on drop.");
            Assert.IsTrue(itemBody.useGravity, $"{subject} Rigidbody must use gravity on drop.");
            Assert.That(itemBody.linearVelocity.magnitude, Is.LessThan(1e-4f), $"{subject} initial drop velocity must be 0.");

            if (subject == UnloadedFreezeSubject.UnloadedBow)
            {
                Assert.IsTrue(end.Events.HasDroppedBow);
                Assert.AreEqual(Vector3.zero, end.Events.BowDropVelocity);
                Assert.AreEqual(GearLocation.Ground, _game.Gear.BowLocation);
            }
            else if (subject == UnloadedFreezeSubject.Quiver)
            {
                Assert.IsTrue(end.Events.HasDroppedQuiver);
                Assert.AreEqual(Vector3.zero, end.Events.QuiverDropVelocity);
                Assert.AreEqual(GearLocation.Ground, _game.Gear.QuiverLocation);
            }
            else
            {
                Assert.IsTrue(end.Events.HasDroppedArrow);
                Assert.AreEqual(Vector3.zero, end.Events.ArrowDropVelocity);
                Assert.AreEqual(0, _game.Arrows.GetHeldArrowId(HandSide.Right));
                Assert.IsTrue(_game.Arrows.FieldManager.TryGetArrowSnapshot(arrowId, out FieldArrowSnapshot droppedSnap));
                Assert.AreEqual(FieldArrowState.Dropped, droppedSnap.State);
            }
        }

        [Test]
        public void FullLoss_Exceptions_EmptyString_EmbeddedArrow_AndLoadedS9()
        {
            WeaponControllerBehaviour weapon = _game.GetComponent<WeaponControllerBehaviour>();
            Vector3 bowPos = new Vector3(-5f, 1.3f, -0.35f);
            Vector3 restNock = bowPos + weapon.Session.Profile.GetLocalRestingNockPosition();

            // 1) Embedded arrow exception (§6.5 L922): FullLoss cancels pull, restores depth/ID, sets WaitingForNewPress.
            Vector3 embOrigin = new Vector3(-4.2f, 1.3f, -0.35f);
            int embId = _game.Arrows.SpawnEmbeddedArrowForTest(embOrigin, Quaternion.identity, 0.12f);
            Assert.IsTrue(_game.Arrows.TryGetArrowInstance(embId, out Transform embRoot, out _, out _));
            Vector3 grabPoint = embOrigin + Vector3.forward * 0.45f;
            TickSamples(MakeSample(bowPos, Quaternion.identity, 0f), MakeSample(grabPoint, Quaternion.identity, 0f));
            TickSamples(MakeSample(bowPos, Quaternion.identity, 0f), MakeSample(grabPoint, Quaternion.identity, 1f));
            Assert.AreEqual(embId, _game.Arrows.GetPullingArrowId(HandSide.Right));

            // Pull partially (5cm back).
            TickSamples(MakeSample(bowPos, Quaternion.identity, 0f), MakeSample(grabPoint - Vector3.forward * 0.05f, Quaternion.identity, 1f));
            Assert.Greater(Vector3.Distance(embRoot.position, embOrigin), 0.04f);

            // Trigger FullLoss on pulling hand -> immediate cancel + original depth restored + WaitingForNewPress.
            WeaponFrameOutput embLost = TickSamples(
                MakeSample(bowPos, Quaternion.identity, 0f),
                MakeSample(grabPoint - Vector3.forward * 0.05f, Quaternion.identity, 1f, isConnected: false, hasValidPos: false));
            Assert.AreEqual(HandState.WaitingForNewPress, embLost.RightHand.State);
            Assert.AreEqual(0, _game.Arrows.GetPullingArrowId(HandSide.Right));
            Assert.That(Vector3.Distance(embRoot.position, embOrigin), Is.LessThan(0.001f));
            Assert.IsTrue(_game.Arrows.FieldManager.TryGetArrowSnapshot(embId, out FieldArrowSnapshot embSnap));
            Assert.AreEqual(FieldArrowState.Embedded, embSnap.State);

            // Recover right hand cleanly before next sub-check.
            for (int i = 0; i < 10; i++)
            {
                TickSamples(MakeSample(bowPos, Quaternion.identity, 0f), MakeSample(restNock + Vector3.right * 0.3f, Quaternion.identity, 0f));
            }

            // 2) Empty string exception (§6.5 L921): FullLoss releases string in 0.4s and does NOT weapon-lock bow.
            Vector3 rackBow = _range.Rack.BowSocket.position;
            TickSamples(MakeSample(rackBow, Quaternion.identity, 0f), MakeSample(restNock + Vector3.right * 0.3f, Quaternion.identity, 0f));
            TickSamples(MakeSample(rackBow, Quaternion.identity, 1f), MakeSample(restNock + Vector3.right * 0.3f, Quaternion.identity, 0f));
            TickSamples(MakeSample(rackBow - Vector3.forward * 0.6f, Quaternion.identity, 1f), MakeSample(restNock + Vector3.right * 0.3f, Quaternion.identity, 0f));
            TickSamples(MakeSample(new Vector3(-3.2f, 1.3f, -3.6f), Quaternion.identity, 1f), MakeSample(restNock + Vector3.right * 0.3f, Quaternion.identity, 0f));
            TickSamples(MakeSample(new Vector3(-3.2f, 1.3f, -0.35f), Quaternion.identity, 1f), MakeSample(restNock + Vector3.right * 0.3f, Quaternion.identity, 0f));
            for (int i = 0; i < 12; i++)
            {
                TickSamples(MakeSample(bowPos, Quaternion.identity, 1f), MakeSample(restNock, Quaternion.identity, 0f));
            }

            WeaponFrameOutput grabbedString = TickSamples(MakeSample(bowPos, Quaternion.identity, 1f), MakeSample(restNock, Quaternion.identity, 1f));
            Assert.AreEqual(HandState.HoldingString, grabbedString.RightHand.State);

            WeaponFrameOutput stringLost = TickSamples(
                MakeSample(bowPos, Quaternion.identity, 1f),
                MakeSample(restNock, Quaternion.identity, 1f, isConnected: false, hasValidPos: false));
            Assert.IsTrue(stringLost.Events.HasStringReleasedEmpty);
            Assert.That(stringLost.Events.StringReturnDurationSeconds, Is.EqualTo(0.4f).Within(1e-4f));
            Assert.IsFalse(stringLost.Weapon.IsSafetyLocked);
            Assert.AreEqual(HandState.WaitingForNewPress, stringLost.RightHand.State);

            // Recover right hand completely (0.1s confirm + 0.1s recovery blend = 16 frames at 80Hz).
            for (int i = 0; i < 20; i++)
            {
                TickSamples(MakeSample(bowPos, Quaternion.identity, 1f), MakeSample(restNock + Vector3.right * 0.3f, Quaternion.identity, 0f));
            }

            // 3) Loaded bow S9 exception: FullLoss locks weapon; after 0.1s return >10cm away, stays locked until within 10cm for 0.2s!
            int arrowId = _game.Arrows.SpawnDroppedArrowForTest(restNock + Vector3.right * 0.2f, Quaternion.identity);
            TickSamples(MakeSample(bowPos, Quaternion.identity, 1f), MakeSample(restNock + Vector3.right * 0.2f, Quaternion.identity, 0f));
            TickSamples(MakeSample(bowPos, Quaternion.identity, 1f), MakeSample(restNock + Vector3.right * 0.2f, Quaternion.identity, 1f));
            Assert.AreEqual(arrowId, _game.Arrows.GetHeldArrowId(HandSide.Right));

            WeaponFrameOutput nocked = TickSamples(MakeSample(bowPos, Quaternion.identity, 1f), MakeSample(restNock, Quaternion.identity, 1f));
            Assert.IsTrue(nocked.Weapon.HasArrowNocked);
            Vector3 drawnPos = bowPos + weapon.Session.Profile.GetLocalDrawnNockPosition(0.35f);
            for (int i = 0; i < 20; i++)
            {
                TickSamples(MakeSample(bowPos, Quaternion.identity, 1f), MakeSample(drawnPos, Quaternion.identity, 1f));
            }

            // Disconnect right hand -> weapon safety locked!
            WeaponFrameOutput s9Locked = TickSamples(
                MakeSample(bowPos, Quaternion.identity, 1f),
                MakeSample(drawnPos, Quaternion.identity, 1f, isConnected: false, hasValidPos: false));
            Assert.IsTrue(s9Locked.Weapon.IsSafetyLocked);
            Vector3 frozenNock = s9Locked.Weapon.NockPosition;

            // Reconnect 25cm away for 0.15s (>0.1s tracking confirm) -> TrackingState Normal, BUT Weapon STILL locked (S9)!
            Vector3 farAway = drawnPos + Vector3.right * 0.25f;
            WeaponFrameOutput afterConfirmFar = default;
            for (int i = 0; i < 12; i++)
            {
                afterConfirmFar = TickSamples(MakeSample(bowPos, Quaternion.identity, 1f), MakeSample(farAway, Quaternion.identity, 1f));
            }

            Assert.AreEqual(TrackingState.Normal, afterConfirmFar.RightHand.TrackingState);
            Assert.IsTrue(afterConfirmFar.Weapon.IsSafetyLocked, "S9 must keep loaded bow locked outside 10cm.");
            Assert.That(Vector3.Distance(afterConfirmFar.Weapon.NockPosition, frozenNock), Is.LessThan(0.001f));

            // Return within 5cm of frozen nock for 0.20s (16 frames) -> unlocks!
            Vector3 within5cm = frozenNock + Vector3.right * 0.05f;
            WeaponFrameOutput unlocked = default;
            for (int i = 0; i < 16; i++)
            {
                unlocked = TickSamples(MakeSample(bowPos, Quaternion.identity, 1f), MakeSample(within5cm, Quaternion.identity, 1f));
            }

            Assert.IsFalse(unlocked.Weapon.IsSafetyLocked, "S9 must unlock after 0.2s within 10cm.");
        }

        [Test]
        public void NormalToContinuousEstimatedToNormal_DoesNotResetOriginAndBlocksWall()
        {
            Vector3 posA = new Vector3(-5f, 1.3f, -0.35f);
            Vector3 posB = new Vector3(-5f, 1.3f, -1.75f); // Across wall at Z = -1.0
            Vector3 otherIdle = new Vector3(-5.9f, 1.3f, -0.35f);

            // Establish confirmed origin on the +Z side of wall.
            WeaponFrameOutput initial = TickSamples(MakeSample(otherIdle, Quaternion.identity, 0f), MakeSample(posA, Quaternion.identity, 0f));
            Assert.AreEqual(TrackingState.Normal, initial.RightHand.TrackingState);
            Assert.That(Vector3.Distance(initial.RightHand.VirtualPosition, posA), Is.LessThan(0.001f));

            // Switch to continuous estimated position (hasValidPos=false, hasEstimatedPos=true) and move across wall.
            // Collision origin must NOT reset -> hand must be blocked on the +Z side of the wall (z > -1.0)!
            for (int i = 1; i <= 12; i++)
            {
                float t = i / 12f;
                Vector3 estPos = Vector3.Lerp(posA, posB, t);
                WeaponFrameOutput estFrame = TickSamples(
                    MakeSample(otherIdle, Quaternion.identity, 0f),
                    MakeSample(estPos, Quaternion.identity, 0f, isConnected: true, hasValidPos: false, hasEstimatedPos: true));

                Assert.AreEqual(TrackingState.BriefOcclusion, estFrame.RightHand.TrackingState);
                Assert.Greater(estFrame.RightHand.VirtualPosition.z, -1.0f,
                    $"Continuous estimated move crossed wall at step {i}: z={estFrame.RightHand.VirtualPosition.z:F4}");
            }

            // Return to Normal (hasValidPos=true) on the other side of wall -> still blocked because origin was never reset!
            WeaponFrameOutput backToNormal = default;
            for (int i = 0; i < 12; i++)
            {
                backToNormal = TickSamples(
                    MakeSample(otherIdle, Quaternion.identity, 0f),
                    MakeSample(posB, Quaternion.identity, 0f, isConnected: true, hasValidPos: true, hasEstimatedPos: false));
                Assert.Greater(backToNormal.RightHand.VirtualPosition.z, -1.0f,
                    $"Normal return after continuous estimation crossed wall at step {i}: z={backToNormal.RightHand.VirtualPosition.z:F4}");
            }

            Assert.AreEqual(TrackingState.Normal, backToNormal.RightHand.TrackingState);
            TestContext.WriteLine($"[D2-EstContinuous] finalZ={backToNormal.RightHand.VirtualPosition.z:F4} (wall at -1.0)");
        }
    }
}

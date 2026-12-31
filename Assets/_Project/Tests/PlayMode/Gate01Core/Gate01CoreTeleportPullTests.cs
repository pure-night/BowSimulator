using System.Collections;
using BowSimulator.Core;
using BowSimulator.Flight.Recovery;
using BowSimulator.Gear;
using BowSimulator.Locomotion;
using BowSimulator.RangeArt;
using BowSimulator.Settings;
using BowSimulator.Tests.PlayMode.Core;
using BowSimulator.Tests.PlayMode.Projectiles;
using BowSimulator.Tests.PlayMode.Weapons;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Gate01Core
{
    public sealed class Gate01CoreTeleportPullTests
    {
        private const float Dt = 1f / 80f;

        public enum PullTeleportRow
        {
            Row1_NearComplete_NockGeo,
            Row2_NearComplete_NoNockGeo,
            Row3_CompleteThisFrame_Nockable,
            Row4_CompleteThisFrame_NotNockable
        }

        private Scene _scene;
        private RangeGame _game;
        private RangeVisual _range;
        private XROrigin _rig;
        private RangePreferences _options;
        private RangeTravel _travel;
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
            WeaponControllerBehaviour weapon = _game.GetComponent<WeaponControllerBehaviour>();
            _travel = (RangeTravel)weapon.Session.Motion;
            _now = Time.unscaledTimeAsDouble;
            Physics.SyncTransforms();
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            SceneManager.sceneLoaded -= Configure;
            if (_scene.IsValid() && _scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        private WeaponFrameOutput Step(
            Vector3 leftPos,
            Vector3 rightPos,
            float leftGrip,
            float rightGrip,
            Vector2 rightStick = default,
            bool isRightStickClicked = false)
        {
            Transform space = _rig.CameraFloorOffsetObject.transform;
            Pose leftPose = new Pose(space.InverseTransformPoint(leftPos), Quaternion.Inverse(space.rotation));
            Pose rightPose = new Pose(space.InverseTransformPoint(rightPos), Quaternion.Inverse(space.rotation));
            HandSample left = new HandSample(true, true, true, true, true, leftPose, leftGrip, default, false, false, false);
            HandSample right = new HandSample(true, true, true, true, true, rightPose, rightGrip, rightStick, isRightStickClicked, false, false);
            _now += Dt;
            return _game.Tick(in left, in right, leftPose, rightPose, true, _now, Dt);
        }

        private void GrabBowInHand(HandSide bowHand, Vector3 bowTargetPos, Vector3 otherIdlePos)
        {
            Vector3 rackBow = _range.Rack.BowSocket.position;
            Vector3 l0 = bowHand == HandSide.Left ? rackBow : otherIdlePos;
            Vector3 r0 = bowHand == HandSide.Right ? rackBow : otherIdlePos;
            Step(l0, r0, 0f, 0f);
            Step(l0, r0, bowHand == HandSide.Left ? 1f : 0f, bowHand == HandSide.Right ? 1f : 0f);

            Vector3 pulledOut = rackBow - Vector3.forward * 0.6f;
            Vector3 l1 = bowHand == HandSide.Left ? pulledOut : otherIdlePos;
            Vector3 r1 = bowHand == HandSide.Right ? pulledOut : otherIdlePos;
            Step(l1, r1, bowHand == HandSide.Left ? 1f : 0f, bowHand == HandSide.Right ? 1f : 0f);

            Vector3 l2 = bowHand == HandSide.Left ? bowTargetPos : otherIdlePos;
            Vector3 r2 = bowHand == HandSide.Right ? bowTargetPos : otherIdlePos;
            for (int i = 0; i < 12; i++)
            {
                Step(l2, r2, bowHand == HandSide.Left ? 1f : 0f, bowHand == HandSide.Right ? 1f : 0f);
            }
        }

        [Test]
        public void TeleportStart_AllFourRows_BothHands_AcceptAndCancelBeforeAccept()
        {
            HandSide[] hands = { HandSide.Left, HandSide.Right };
            PullTeleportRow[] rows =
            {
                PullTeleportRow.Row1_NearComplete_NockGeo,
                PullTeleportRow.Row2_NearComplete_NoNockGeo,
                PullTeleportRow.Row3_CompleteThisFrame_Nockable,
                PullTeleportRow.Row4_CompleteThisFrame_NotNockable
            };
            bool[] shouldCancelBeforeAcceptCases = { false, true };

            WeaponControllerBehaviour weapon = _game.GetComponent<WeaponControllerBehaviour>();
            Vector3 localRestNock = weapon.Session.Profile.GetLocalRestingNockPosition();

            int caseIndex = 0;
            foreach (HandSide pullHand in hands)
            {
                HandSide bowHand = pullHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                foreach (PullTeleportRow row in rows)
                {
                    foreach (bool shouldCancelBeforeAccept in shouldCancelBeforeAcceptCases)
                    {
                        // Distinct X offset per case (all well left of rack at X=-2, 22cm spacing > 2x 8cm grab radius).
                        float baseX = -7.0f + (caseIndex++ * 0.22f);
                        Vector3 bowPos = new Vector3(baseX, 1.3f, -1.0f);
                        Vector3 restNock = bowPos + localRestNock;
                        Vector3 farIdle = new Vector3(baseX, 1.3f, -1.65f);

                        // Ensure bow is held by bowHand for Rows 1 and 3 (or placed far for Rows 2 and 4).
                        bool shouldHoldBow = row == PullTeleportRow.Row1_NearComplete_NockGeo
                            || row == PullTeleportRow.Row3_CompleteThisFrame_Nockable;

                        // Release any prior state and ensure right stick is neutral.
                        Step(farIdle, farIdle + Vector3.right * 0.25f, 0f, 0f);
                        Step(farIdle, farIdle + Vector3.right * 0.25f, 0f, 0f);

                        if (shouldHoldBow)
                        {
                            if (_game.Gear.BowLocation != GearLocation.OnRack)
                            {
                                _game.Gear.Recall(isBow: true);
                                for (int r = 0; r < 30; r++) Step(farIdle, farIdle + Vector3.right * 0.25f, 0f, 0f);
                            }

                            GrabBowInHand(bowHand, bowPos, farIdle);
                        }

                        // Embed depth = 0.06m -> required pull = 0.06m along -Z (arrow faces +Z).
                        // Start grab 6.5cm ahead of restNock (>6cm from string, >11.5cm from bow grip -> sees ONLY EmbeddedArrow).
                        // Row 1/2 pulls 4.5cm (<6cm, near-complete; Row 1 lands 2cm from restNock so nock geometry is met).
                        // Row 3/4 pulls 6.5cm (>=6cm, completes this frame; Row 3 lands at exact restNock so nock triggers).
                        bool isNearComplete = row == PullTeleportRow.Row1_NearComplete_NockGeo
                            || row == PullTeleportRow.Row2_NearComplete_NoNockGeo;
                        Vector3 targetRest = shouldHoldBow
                            ? restNock
                            : new Vector3(baseX, 1.3f, -0.5f);
                        Vector3 startGrabPos = targetRest + Vector3.forward * 0.065f;
                        Vector3 endHandPos = isNearComplete
                            ? startGrabPos - Vector3.forward * 0.045f
                            : targetRest;
                        // Arrow root sits 0.45m behind the shaft midpoint where hand grabs.
                        Vector3 embRootPos = startGrabPos - Vector3.forward * 0.45f;

                        int embeddedId = _game.Arrows.SpawnEmbeddedArrowForTest(embRootPos, Quaternion.identity, 0.06f);
                        Assert.IsTrue(_game.Arrows.TryGetArrowInstance(embeddedId, out Transform arrowRoot, out _, out _));
                        int fieldBefore = _game.Arrows.FieldManager.CountedFieldArrowCount;
                        int activeBefore = _game.Arrows.ActiveArrowCount;

                        float bowGrip = shouldHoldBow ? 1f : 0f;
                        Vector3 bowHoldPos = shouldHoldBow ? bowPos : farIdle;

                        // Move pullHand to arrow shaft and begin pulling.
                        StepForPull(pullHand, startGrabPos, 0f, bowHoldPos, bowGrip);
                        WeaponFrameOutput startedPull = StepForPull(pullHand, startGrabPos, 1f, bowHoldPos, bowGrip);
                        Assert.AreEqual(embeddedId, _game.Arrows.GetPullingArrowId(pullHand), $"Failed to start pull ({pullHand}, {row})");
                        Assert.AreEqual(HandState.HoldingEmbeddedArrow, GetHand(startedPull, pullHand).State);

                        // Advance partially (2cm) so arrow has moved from embRootPos.
                        StepForPull(pullHand, startGrabPos - Vector3.forward * 0.02f, 1f, bowHoldPos, bowGrip);
                        Assert.Greater(Vector3.Distance(arrowRoot.position, embRootPos), 0.015f);

                        // Critical frame: move pullHand to endHandPos AND tilt right stick forward (with optional stick click = cancel before accept).
                        WeaponFrameOutput result = StepForPull(
                            pullHand,
                            endHandPos,
                            1f,
                            bowHoldPos,
                            bowGrip,
                            rightStick: Vector2.up,
                            isRightStickClicked: shouldCancelBeforeAccept);

                        HandVisualState pullVis = GetHand(result, pullHand);
                        bool hasArc = _travel.HasArc;
                        int pullingAfter = _game.Arrows.GetPullingArrowId(pullHand);
                        int heldAfter = _game.Arrows.GetHeldArrowId(pullHand);
                        int nockedAfter = _game.Arrows.NockedArrowId;
                        float rootOffset = Vector3.Distance(arrowRoot.position, embRootPos);
                        bool hasSnap = _game.Arrows.FieldManager.TryGetArrowSnapshot(embeddedId, out FieldArrowSnapshot snap);

                        string tag = $"hand={pullHand}, row={row}, cancelBefore={shouldCancelBeforeAccept}";
                        TestContext.WriteLine(
                            $"[D3-Matrix] {tag}: HasArc={hasArc}, Rejected={result.Events.HasTeleportRejected}, " +
                            $"Nocked={result.Events.HasArrowNocked}, pullState={pullVis.State}, " +
                            $"pullId={pullingAfter}, heldId={heldAfter}, nockedId={nockedAfter}, " +
                            $"snapState={(hasSnap ? snap.State.ToString() : "None")}, rootOffset={rootOffset:F4}m, " +
                            $"field={fieldBefore}->{_game.Arrows.FieldManager.CountedFieldArrowCount}, active={activeBefore}->{_game.Arrows.ActiveArrowCount}");

                        if (row == PullTeleportRow.Row1_NearComplete_NockGeo || row == PullTeleportRow.Row2_NearComplete_NoNockGeo)
                        {
                            if (!shouldCancelBeforeAccept)
                            {
                                // Teleport accepted -> pull cancelled, original depth & ID restored, WaitingForNewPress!
                                Assert.IsTrue(hasArc, $"Teleport must start ({tag})");
                                Assert.IsFalse(result.Events.HasTeleportRejected, $"Teleport must not be rejected ({tag})");
                                Assert.AreEqual(HandState.WaitingForNewPress, pullVis.State, $"Pulling hand must wait for new press ({tag})");
                                Assert.AreEqual(0, pullingAfter, $"Pull ID must clear ({tag})");
                                Assert.AreEqual(0, heldAfter, $"Held ID must be 0 ({tag})");
                                Assert.IsTrue(hasSnap);
                                Assert.AreEqual(FieldArrowState.Embedded, snap.State, $"Arrow must restore to Embedded ({tag})");
                                Assert.That(rootOffset, Is.LessThan(0.001f), $"Arrow must restore to original depth ({tag})");
                            }
                            else
                            {
                                // Cancelled before accept -> pull continues!
                                Assert.IsFalse(hasArc, $"Teleport must not start ({tag})");
                                Assert.AreEqual(HandState.HoldingEmbeddedArrow, pullVis.State, $"Pull must continue ({tag})");
                                Assert.AreEqual(embeddedId, pullingAfter, $"Pull ID must remain ({tag})");
                            }
                        }
                        else if (row == PullTeleportRow.Row3_CompleteThisFrame_Nockable)
                        {
                            // Row 3: Nock wins over teleport start! Original 1 arrow nocked, zero duplicates, teleport rejected (if requested).
                            Assert.IsFalse(hasArc, $"Teleport must not start when nock wins ({tag})");
                            Assert.AreEqual(!shouldCancelBeforeAccept, result.Events.HasTeleportRejected, $"Teleport reject mismatch ({tag})");
                            Assert.IsTrue(result.Events.HasArrowNocked, $"Arrow must nock ({tag})");
                            Assert.AreEqual(embeddedId, nockedAfter, $"Original arrow ID must nock ({tag})");
                            Assert.AreEqual(0, pullingAfter, $"Pull ID must clear ({tag})");
                            Assert.AreEqual(0, heldAfter, $"Held ID must clear ({tag})");
                            Assert.AreEqual(activeBefore, _game.Arrows.ActiveArrowCount, $"Zero duplicate arrows ({tag})");
                            Assert.AreEqual(fieldBefore - 1, _game.Arrows.FieldManager.CountedFieldArrowCount, $"Field count must drop by 1 ({tag})");
                            Assert.IsTrue(hasSnap);
                            Assert.AreEqual(FieldArrowState.Nocked, snap.State);
                        }
                        else // Row 4: CompleteThisFrame_NotNockable
                        {
                            if (!shouldCancelBeforeAccept)
                            {
                                // Teleport accepted while pulling at frame start -> original depth & ID restored, WaitingForNewPress!
                                Assert.IsTrue(hasArc, $"Teleport must start ({tag})");
                                Assert.IsFalse(result.Events.HasTeleportRejected, $"Teleport must not be rejected ({tag})");
                                Assert.AreEqual(HandState.WaitingForNewPress, pullVis.State, $"Hand must wait for new press ({tag})");
                                Assert.AreEqual(0, pullingAfter, $"Pull ID must clear ({tag})");
                                Assert.AreEqual(0, heldAfter, $"Arrow must NOT be handed to hand ({tag})");
                                Assert.IsTrue(hasSnap);
                                Assert.AreEqual(FieldArrowState.Embedded, snap.State, $"Arrow must restore to Embedded ({tag})");
                                Assert.That(rootOffset, Is.LessThan(0.001f), $"Arrow must restore to original depth ({tag})");
                            }
                            else
                            {
                                // Cancelled before accept -> original 1 arrow handed to hand!
                                Assert.IsFalse(hasArc, $"Teleport must not start ({tag})");
                                Assert.AreEqual(HandState.HoldingArrow, pullVis.State, $"Arrow must complete into hand ({tag})");
                                Assert.AreEqual(embeddedId, heldAfter, $"Original ID must be held ({tag})");
                                Assert.AreEqual(0, pullingAfter);
                                Assert.IsTrue(hasSnap);
                                Assert.AreEqual(FieldArrowState.Held, snap.State);
                            }
                        }

                        // Cleanup: release grip in place first (so pulling hand cancels H13 without completing pull),
                        // cancel teleport aim if active, then move hands to idle and return bow to rack.
                        StepForPull(pullHand, endHandPos, 0f, bowHoldPos, 0f, rightStick: Vector2.up, isRightStickClicked: true);
                        Step(farIdle, farIdle + Vector3.right * 0.25f, 0f, 0f);
                        Step(farIdle, farIdle + Vector3.right * 0.25f, 0f, 0f);
                        if (_game.Gear.BowLocation == GearLocation.Ground)
                        {
                            _game.Gear.Recall(isBow: true);
                            for (int r = 0; r < 30; r++) Step(farIdle, farIdle + Vector3.right * 0.25f, 0f, 0f);
                        }
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator TeleportStart_RejectedByLoadedLatchedWeapon_BothHands_Rows1_2_4_PreservePullOrCompletion()
        {
            HandSide[] pullHands = { HandSide.Left, HandSide.Right };
            bool[] shouldCompleteThisFrameCases = { false, true }; // false = Row 1/2 (near complete), true = Row 4 (complete this frame)

            foreach (HandSide pullHand in pullHands)
            {
                HandSide weaponHand = pullHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                foreach (bool shouldCompleteThisFrame in shouldCompleteThisFrameCases)
                {
                    RangeArrowsTestRig rig = new RangeArrowsTestRig(includeProps: false);
                    try
                    {
                        // Re-initialize weapon controller with F2 latched loading so weaponHand alone holds a loaded projectile!
                        PlayModeF2LatchedLoadingProcedure f2Loading = new PlayModeF2LatchedLoadingProcedure();
                        PlayModeF2TriggerFireSignal f2Signal = new PlayModeF2TriggerFireSignal();
                        rig.WeaponController.Initialize(rig.WeaponProfile, rig.InteractionConfig, f2Loading, f2Signal);

                        Vector3 bowPos = new Vector3(-0.4f, 1.3f, 0f);
                        Vector3 restNock = bowPos + rig.WeaponProfile.GetLocalRestingNockPosition();
                        Vector3 fullDrawPos = bowPos + rig.WeaponProfile.GetLocalDrawnNockPosition(0.55f);

                        // 1) Grab bow in weaponHand, pull string to 100% with pullHand to latch, release string, load projectile externally.
                        HandFrameInput wIn = HandFrameInput.CreateConnected(bowPos, Quaternion.identity, 0f);
                        HandFrameInput pIn = HandFrameInput.CreateConnected(restNock, Quaternion.identity, 0f);
                        StepRigByRole(rig, weaponHand, wIn, pIn);

                        wIn.GripValue = 0.85f;
                        StepRigByRole(rig, weaponHand, wIn, pIn,
                            weaponExtra: new[] { new GrabCandidate(GrabCandidateKind.GroundBow, 1, bowPos, true) });
                        pIn.GripValue = 0.85f;
                        StepRigByRole(rig, weaponHand, wIn, pIn,
                            pullExtra: new[] { new GrabCandidate(GrabCandidateKind.OppositeBowString, 2, restNock, true) });

                        pIn.Position = fullDrawPos;
                        for (int i = 0; i < 15; i++)
                        {
                            StepRigByRole(rig, weaponHand, wIn, pIn);
                        }

                        pIn.GripValue = 0f;
                        StepRigByRole(rig, weaponHand, wIn, pIn);
                        Assert.IsTrue(f2Loading.IsTensionLatched);

                        // Load projectile via external load while pullHand is free!
                        WeaponFrameInput loadFrame = new WeaponFrameInput
                        {
                            DeltaTime = Dt,
                            CurrentTime = 1.0,
                            HeadCenterPosition = new Vector3(0f, 1.6f, 0f),
                            HeadRotation = Quaternion.identity,
                            IsHeadsetWorn = true,
                            IsHeadsetTrackingValid = true,
                            ExternalLoadProjectileRequested = true,
                            LeftHand = weaponHand == HandSide.Left ? wIn : pIn,
                            RightHand = weaponHand == HandSide.Right ? wIn : pIn
                        };
                        WeaponFrameOutput loadedOut = rig.WeaponController.StepFrame(in loadFrame);
                        rig.Arrows.Apply(in loadedOut);
                        Assert.IsTrue(loadedOut.Weapon.HasArrowNocked, "F2 weapon must be loaded.");
                        Assert.AreEqual(HandState.Empty, GetHand(loadedOut, pullHand).State);

                        // 2) Spawn embedded arrow and begin pulling with pullHand.
                        Vector3 embOrigin = new Vector3(0.5f, 1.3f, 0.2f);
                        int embId = rig.Arrows.SpawnEmbeddedArrowForTest(embOrigin, Quaternion.identity, 0.12f);
                        Vector3 grabPt = embOrigin + Vector3.forward * 0.45f;
                        pIn.Position = grabPt;
                        pIn.GripValue = 0f;
                        StepRigByRole(rig, weaponHand, wIn, pIn);
                        pIn.GripValue = 0.85f;
                        StepRigByRole(rig, weaponHand, wIn, pIn);
                        Assert.AreEqual(embId, rig.Arrows.GetPullingArrowId(pullHand));

                        // 3) Request teleport start while pulling (teleport MUST be rejected because F2 weapon is loaded!).
                        pIn.Position = grabPt - Vector3.forward * (shouldCompleteThisFrame ? 0.11f : 0.05f);
                        // Request teleport on BOTH hands (matching RangeTravel.PrepareHands) so both Left and Right are tested.
                        wIn.IsTeleportStartRequested = true;
                        pIn.IsTeleportStartRequested = true;

                        WeaponFrameOutput rejectedOut = StepRigByRole(rig, weaponHand, wIn, pIn);
                        HandVisualState pullVis = GetHand(rejectedOut, pullHand);

                        string tag = $"F2Reject pullHand={pullHand}, complete={shouldCompleteThisFrame}";
                        TestContext.WriteLine(
                            $"[D3-Rejected] {tag}: TeleportRejected={rejectedOut.Events.HasTeleportRejected}, " +
                            $"pullState={pullVis.State}, pullId={rig.Arrows.GetPullingArrowId(pullHand)}, heldId={rig.Arrows.GetHeldArrowId(pullHand)}");

                        Assert.IsTrue(rejectedOut.Events.HasTeleportRejected, $"Teleport must be rejected ({tag})");
                        if (!shouldCompleteThisFrame)
                        {
                            Assert.AreEqual(HandState.HoldingEmbeddedArrow, pullVis.State, $"Rejected teleport must NOT cancel pull ({tag})");
                            Assert.AreEqual(embId, rig.Arrows.GetPullingArrowId(pullHand), $"Pull ID must remain ({tag})");
                        }
                        else
                        {
                            Assert.AreEqual(HandState.HoldingArrow, pullVis.State, $"Rejected teleport must allow pull completion ({tag})");
                            Assert.AreEqual(embId, rig.Arrows.GetHeldArrowId(pullHand), $"Original ID must be handed to hand ({tag})");
                            Assert.AreEqual(0, rig.Arrows.GetPullingArrowId(pullHand));
                        }
                    }
                    finally
                    {
                        rig.Dispose();
                    }

                    yield return null;
                }
            }
        }

        [Test]
        public void TeleportStart_BothHandsPullingSimultaneously_CancelsBothAndRestoresBoth()
        {
            Vector3 leftEmbOrigin = new Vector3(-4.3f, 1.3f, -0.8f);
            Vector3 rightEmbOrigin = new Vector3(-3.7f, 1.3f, -0.8f);
            int leftId = _game.Arrows.SpawnEmbeddedArrowForTest(leftEmbOrigin, Quaternion.identity, 0.12f);
            int rightId = _game.Arrows.SpawnEmbeddedArrowForTest(rightEmbOrigin, Quaternion.identity, 0.12f);
            Assert.IsTrue(_game.Arrows.TryGetArrowInstance(leftId, out Transform leftRoot, out _, out _));
            Assert.IsTrue(_game.Arrows.TryGetArrowInstance(rightId, out Transform rightRoot, out _, out _));

            Vector3 leftGrab = leftEmbOrigin + Vector3.forward * 0.45f;
            Vector3 rightGrab = rightEmbOrigin + Vector3.forward * 0.45f;

            Step(leftGrab, rightGrab, 0f, 0f);
            Step(leftGrab, rightGrab, 1f, 1f);
            Assert.AreEqual(leftId, _game.Arrows.GetPullingArrowId(HandSide.Left));
            Assert.AreEqual(rightId, _game.Arrows.GetPullingArrowId(HandSide.Right));

            // Pull both partially (5cm).
            Step(leftGrab - Vector3.forward * 0.05f, rightGrab - Vector3.forward * 0.05f, 1f, 1f);
            Assert.Greater(Vector3.Distance(leftRoot.position, leftEmbOrigin), 0.04f);
            Assert.Greater(Vector3.Distance(rightRoot.position, rightEmbOrigin), 0.04f);

            // Start teleport -> BOTH hands cancelled, BOTH arrows restored to exact original depth/ID!
            WeaponFrameOutput tpOut = Step(
                leftGrab - Vector3.forward * 0.05f,
                rightGrab - Vector3.forward * 0.05f,
                1f,
                1f,
                rightStick: Vector2.up);

            TestContext.WriteLine(
                $"[D3-BothHands] HasArc={_travel.HasArc}, LState={tpOut.LeftHand.State}, RState={tpOut.RightHand.State}, " +
                $"LPullId={_game.Arrows.GetPullingArrowId(HandSide.Left)}, RPullId={_game.Arrows.GetPullingArrowId(HandSide.Right)}, " +
                $"LErr={Vector3.Distance(leftRoot.position, leftEmbOrigin):F4}m, RErr={Vector3.Distance(rightRoot.position, rightEmbOrigin):F4}m");

            Assert.IsTrue(_travel.HasArc);
            Assert.AreEqual(HandState.WaitingForNewPress, tpOut.LeftHand.State);
            Assert.AreEqual(HandState.WaitingForNewPress, tpOut.RightHand.State);
            Assert.AreEqual(0, _game.Arrows.GetPullingArrowId(HandSide.Left));
            Assert.AreEqual(0, _game.Arrows.GetPullingArrowId(HandSide.Right));
            Assert.That(Vector3.Distance(leftRoot.position, leftEmbOrigin), Is.LessThan(0.001f));
            Assert.That(Vector3.Distance(rightRoot.position, rightEmbOrigin), Is.LessThan(0.001f));
            Assert.IsTrue(_game.Arrows.FieldManager.TryGetArrowSnapshot(leftId, out FieldArrowSnapshot lSnap));
            Assert.IsTrue(_game.Arrows.FieldManager.TryGetArrowSnapshot(rightId, out FieldArrowSnapshot rSnap));
            Assert.AreEqual(FieldArrowState.Embedded, lSnap.State);
            Assert.AreEqual(FieldArrowState.Embedded, rSnap.State);
        }

        [TestCase(HandSide.Left)]
        [TestCase(HandSide.Right)]
        public void TeleportAccepted_ThenAimCancelled_DoesNotRevivePull_AndPreviouslyRecoveredArrowStaysHeld(HandSide hand)
        {
            Vector3 idle = new Vector3(-4.9f, 1.3f, -1.5f);
            Vector3 embOrigin = new Vector3(-4.0f, 1.3f, -0.8f);
            int embId = _game.Arrows.SpawnEmbeddedArrowForTest(embOrigin, Quaternion.identity, 0.12f);
            Assert.IsTrue(_game.Arrows.TryGetArrowInstance(embId, out Transform embRoot, out _, out _));

            Vector3 grabPt = embOrigin + Vector3.forward * 0.45f;
            StepForPull(hand, grabPt, 0f, idle, 0f);
            StepForPull(hand, grabPt, 1f, idle, 0f);
            StepForPull(hand, grabPt - Vector3.forward * 0.05f, 1f, idle, 0f);

            // Frame N: Teleport accepted -> cancels pull.
            WeaponFrameOutput accepted = StepForPull(hand, grabPt - Vector3.forward * 0.05f, 1f, idle, 0f, rightStick: Vector2.up);
            Assert.IsTrue(_travel.HasArc);
            Assert.AreEqual(HandState.WaitingForNewPress, GetHand(accepted, hand).State);
            Assert.AreEqual(0, _game.Arrows.GetPullingArrowId(hand));
            Assert.That(Vector3.Distance(embRoot.position, embOrigin), Is.LessThan(0.001f));

            // Frame N+1: Cancel teleport aim via stick click -> restored pull MUST NOT revive!
            WeaponFrameOutput cancelledAim = StepForPull(hand, grabPt - Vector3.forward * 0.05f, 1f, idle, 0f, rightStick: Vector2.up, isRightStickClicked: true);
            Assert.IsFalse(_travel.HasArc);
            Assert.AreEqual(HandState.WaitingForNewPress, GetHand(cancelledAim, hand).State);
            Assert.AreEqual(0, _game.Arrows.GetPullingArrowId(hand));
            Assert.That(Vector3.Distance(embRoot.position, embOrigin), Is.LessThan(0.001f));

            // Release stick & grip, pull arrow completely to recover it on a previous frame.
            StepForPull(hand, grabPt, 0f, idle, 0f);
            StepForPull(hand, grabPt, 1f, idle, 0f);
            WeaponFrameOutput recovered = StepForPull(hand, grabPt - Vector3.forward * 0.12f, 1f, idle, 0f);
            Assert.AreEqual(HandState.HoldingArrow, GetHand(recovered, hand).State);
            Assert.AreEqual(embId, _game.Arrows.GetHeldArrowId(hand));

            // Next frame: Start teleport while already holding recovered normal arrow -> arrow stays held!
            WeaponFrameOutput tpWithHeld = StepForPull(hand, grabPt - Vector3.forward * 0.12f, 1f, idle, 0f, rightStick: Vector2.up);
            Assert.IsTrue(_travel.HasArc);
            Assert.AreEqual(HandState.HoldingArrow, GetHand(tpWithHeld, hand).State);
            Assert.AreEqual(embId, _game.Arrows.GetHeldArrowId(hand));
            Assert.IsFalse(tpWithHeld.Events.HasDroppedArrow);
        }

        private WeaponFrameOutput StepForPull(
            HandSide pullHand,
            Vector3 pullPos,
            float pullGrip,
            Vector3 otherPos,
            float otherGrip,
            Vector2 rightStick = default,
            bool isRightStickClicked = false)
        {
            Vector3 leftPos = pullHand == HandSide.Left ? pullPos : otherPos;
            Vector3 rightPos = pullHand == HandSide.Right ? pullPos : otherPos;
            float leftGrip = pullHand == HandSide.Left ? pullGrip : otherGrip;
            float rightGrip = pullHand == HandSide.Right ? pullGrip : otherGrip;
            return Step(leftPos, rightPos, leftGrip, rightGrip, rightStick, isRightStickClicked);
        }

        private static WeaponFrameOutput StepRigByRole(
            RangeArrowsTestRig rig,
            HandSide weaponHand,
            HandFrameInput weaponIn,
            HandFrameInput pullIn,
            GrabCandidate[] weaponExtra = null,
            GrabCandidate[] pullExtra = null)
        {
            HandFrameInput left = weaponHand == HandSide.Left ? weaponIn : pullIn;
            HandFrameInput right = weaponHand == HandSide.Right ? weaponIn : pullIn;
            GrabCandidate[] lExtra = weaponHand == HandSide.Left ? weaponExtra : pullExtra;
            GrabCandidate[] rExtra = weaponHand == HandSide.Right ? weaponExtra : pullExtra;
            return rig.StepFrame(left, right, lExtra, rExtra);
        }

        private static HandVisualState GetHand(in WeaponFrameOutput output, HandSide side) =>
            side == HandSide.Left ? output.LeftHand : output.RightHand;
    }
}

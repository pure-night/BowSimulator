using System.Collections;
using BowSimulator.Flight;
using BowSimulator.Flight.Recovery;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.Weapons;
using UnityEngine.SceneManagement;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Projectiles
{
    public sealed class ArrowPoolPlayModeTests
    {
        private static ArrowLaunchParams Shot => new ArrowLaunchParams(
            RangeLayout.Targets[0].FaceCenter - Vector3.forward, Vector3.forward, 48f);

        [Test]
        public void PrewarmAndExpandWithoutTakingTheFirstShot()
        {
            using var rig = new RangeArrowsTestRig(initialArrowCount: 1);
            var arrows = rig.Arrows;
            Assert.AreEqual(1, arrows.PooledAvailableCount);
            int first = arrows.FireArrowForTest(Shot);
            Assert.AreEqual(0, arrows.PooledAvailableCount);
            Assert.IsTrue(arrows.TryGetArrowInstance(first, out var root, out var controller, out _));
            int second = arrows.FireArrowForTest(Shot);
            Assert.IsTrue(arrows.TryGetArrowInstance(second, out var other, out var next, out _));
            Assert.AreNotSame(root, other);
            Assert.IsTrue(controller.IsFlying && next.IsFlying);
            Assert.AreEqual(2, arrows.PoolCapacity);
            Assert.AreEqual(2, arrows.FieldManager.FlyingArrowCount);
            Assert.AreEqual(0, arrows.FieldManager.CountedFieldArrowCount);

            controller.CancelFlight();
            Assert.AreEqual(1, arrows.PooledAvailableCount);
            int third = arrows.FireArrowForTest(Shot);
            Assert.IsFalse(arrows.TryGetArrowInstance(first, out _, out _, out _));
            Assert.IsTrue(arrows.TryGetArrowInstance(third, out var reused, out var same, out _));
            Assert.AreSame(root, reused);
            Assert.AreSame(controller, same);
            Assert.AreNotEqual(first, third);
            Assert.AreEqual(2, arrows.PoolCapacity);
            Assert.IsTrue(next.IsFlying);
        }

        [Test]
        public void B7_FadeThenRentSameObjectAndKeepFieldLimitIndependentOfCapacity()
        {
            using var rig = new RangeArrowsTestRig(initialArrowCount: 1);
            var arrows = rig.Arrows;
            var field = arrows.FieldManager;
            int first = arrows.SpawnEmbeddedArrowForTest(Vector3.up, Quaternion.identity);
            Assert.IsTrue(arrows.TryGetArrowInstance(first, out var original, out var flight, out _));
            for (int i = 1; i < 60; i++)
                arrows.SpawnEmbeddedArrowForTest(Vector3.up, Quaternion.identity);
            Assert.AreEqual(60, field.CountedFieldArrowCount);
            Assert.AreEqual(0, field.FadingArrowCount);
            arrows.SpawnDroppedArrowForTest(Vector3.up, Quaternion.identity);
            Assert.AreEqual(61, arrows.PoolCapacity);
            Assert.AreEqual(60, field.CountedFieldArrowCount);
            Assert.AreEqual(1, field.FadingArrowCount);
            Assert.IsTrue(field.TryGetArrowSnapshot(first, out var old));
            Assert.AreEqual(FieldArrowState.FadingOut, old.State);
            Assert.IsFalse(field.TryBeginGrab(first, original.position, out _));
            arrows.StepSimulation(0.299f);
            Assert.AreEqual(0, arrows.PooledAvailableCount);
            arrows.StepSimulation(0.001f);
            Assert.AreEqual(1, arrows.PooledAvailableCount);
            Assert.IsFalse(original.gameObject.activeSelf);
            int id = arrows.FireArrowForTest(Shot);
            Assert.IsTrue(arrows.TryGetArrowInstance(id, out var reused, out var current, out _));
            Assert.AreSame(original, reused);
            Assert.AreSame(flight, current);
            Assert.AreEqual(60, field.CountedFieldArrowCount);
            Assert.IsTrue(current.IsFlying);
            Assert.AreEqual(0, current.ImpactCount);
            Assert.AreEqual(0, current.SimulatedFlightTime);
        }

        [Test]
        public void ReentrantRemovalCannotResetTheNextRental()
        {
            using var rig = new RangeArrowsTestRig(initialArrowCount: 1);
            var arrows = rig.Arrows;
            int first = arrows.FireArrowForTest(Shot);
            Assert.IsTrue(arrows.TryGetArrowInstance(first, out _, out var controller, out _));
            int next = 0;
            arrows.FieldManager.OnArrowRemoved += info =>
            {
                if (info.ArrowId == first) next = arrows.FireArrowForTest(Shot);
            };
            controller.CancelFlight();
            Assert.IsTrue(arrows.TryGetArrowInstance(next, out _, out var reused, out _));
            Assert.AreSame(controller, reused);
            Assert.AreEqual(1, arrows.ActiveArrowCount);
            Assert.AreEqual(0, arrows.PooledAvailableCount);
            Assert.IsTrue(reused.IsFlying);
            rig.StepArrowsUntilIdle();
            Assert.AreEqual(1, rig.Score.HistoryCount);
        }

        [Test]
        public void PredictAndFireUseSameTargetAndIndependentRegistries()
        {
            using var rig = new RangeArrowsTestRig(initialArrowCount: 0);
            var prediction = ArrowTrajectoryPredictor.PredictTrajectory(Shot, rig.FlightConfig, null, rig.Caster);
            Assert.IsTrue(prediction.HasImpact);
            Assert.AreEqual(ArrowSurfaceKind.Target, prediction.SurfaceKind);
            var other = new ArrowSurfaceRegistry();
            Assert.IsFalse(other.TryGetSurface(prediction.HitCollider, out _));
            other.RegisterIgnored(prediction.HitCollider);
            Assert.IsFalse(rig.Caster.Registry.IsIgnored(prediction.HitCollider));
            int id = rig.Arrows.FireArrowForTest(Shot);
            Assert.IsTrue(rig.Arrows.TryGetArrowInstance(id, out _, out var flight, out _));
            rig.StepArrowsUntilIdle();
            Assert.IsTrue(flight.HasFirstImpact);
            Assert.AreSame(prediction.HitCollider, flight.FirstImpact.HitCollider);
            Assert.Less(Vector3.Distance(prediction.ImpactPoint, flight.FirstImpact.HitPoint), 0.001f);
            Assert.AreEqual(prediction.SurfaceKind, flight.FirstImpact.SurfaceKind);
            rig.Arrows.Dispose();
            Assert.IsFalse(rig.Caster.Registry.TryGetSurface(prediction.HitCollider, out _));
            Assert.IsTrue(other.IsIgnored(prediction.HitCollider));
        }

        [Test]
        public void FailedTrackedLaunchRegistersSameControllerExactlyOnce()
        {
            using var rig = new RangeArrowsTestRig(initialArrowCount: 1);
            var arrows = rig.Arrows;
            var grip = new Vector3(-4f, 1.30f, 0.2f);
            var nock = grip + rig.WeaponProfile.GetLocalRestingNockPosition();
            var left = HandFrameInput.CreateConnected(grip, Quaternion.identity, 0f);
            var right = HandFrameInput.CreateConnected(nock + Vector3.right * 0.2f, Quaternion.identity, 0f);
            rig.StepFrame(left, right);
            left.GripValue = right.GripValue = 0.85f;
            rig.StepFrame(left, right,
                new[] { new GrabCandidate(GrabCandidateKind.GroundBow, 1, grip, true) },
                new[] { new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 2, right.Position, true) });
            right.Position = nock;
            right.HasExplicitArrowPose = true;
            right.ArrowNockPosition = nock;
            right.ArrowForward = Vector3.forward;
            rig.StepFrame(left, right);
            right.Position = nock + new Vector3(0f, -0.008f, -0.55f);
            right.HasExplicitArrowPose = false;
            for (int i = 0; i < 20; i++) rig.StepFrame(left, right);

            int oldId = arrows.NockedArrowId;
            Assert.IsTrue(arrows.TryGetArrowInstance(oldId, out _, out var original, out _));
            // 발사 직전에 현장 기록을 낙하로 바꿔 기존 ID의 보호 상태 전제만 깨뜨린다.
            Assert.IsTrue(arrows.FieldManager.DropTrackedArrow(oldId));
            int launched = 0;
            arrows.OnArrowLaunched += (id, _) => launched = id;
            right.GripValue = 0f;
            Assert.IsTrue(rig.StepFrame(left, right).Shot.HasShot);
            Assert.Greater(launched, oldId);
            Assert.IsFalse(arrows.FieldManager.TryGetArrowSnapshot(oldId, out _));
            Assert.IsTrue(arrows.TryGetArrowInstance(launched, out _, out var flight, out _));
            Assert.AreSame(original, flight);
            Assert.AreEqual(1, arrows.PoolCapacity);
            Assert.AreEqual(1, arrows.FieldManager.TotalTrackedCount);
            rig.StepArrowsUntilIdle();
            Assert.AreEqual(ArrowSurfaceKind.Target, flight.FirstImpact.SurfaceKind);
            Assert.AreEqual(1, rig.Score.HistoryCount);
        }

        [UnityTest]
        public IEnumerator SharedPhysicsWorldFiltersOtherSceneBeforeSelectingNearestHit()
        {
            using var rig = new RangeArrowsTestRig(initialArrowCount: 1);
            var other = SceneManager.CreateScene("ArrowPoolIsolation");
            AsyncOperation unload;
            try
            {
                var barrier = new GameObject("Other scene");
                SceneManager.MoveGameObjectToScene(barrier, other);
                barrier.transform.position = Shot.TipWorldPosition + Vector3.forward * 0.5f;
                var box = barrier.AddComponent<BoxCollider>();
                box.size = Vector3.one * 0.25f;
                Physics.SyncTransforms();
                var isolated = new UnityPhysicsSegmentCaster(other, new ArrowSurfaceRegistry());
                var near = ArrowTrajectoryPredictor.PredictTrajectory(Shot, rig.FlightConfig, null, isolated);
                var far = ArrowTrajectoryPredictor.PredictTrajectory(Shot, rig.FlightConfig, null, rig.Caster);
                Assert.AreSame(box, near.HitCollider);
                Assert.AreEqual(ArrowSurfaceKind.Target, far.SurfaceKind);
                Assert.Greater(far.ImpactPoint.z, near.ImpactPoint.z);
                int id = rig.Arrows.FireArrowForTest(Shot);
                rig.StepArrowsUntilIdle();
                Assert.IsTrue(rig.Arrows.TryGetArrowInstance(id, out _, out var hit, out _));
                Assert.AreSame(far.HitCollider, hit.FirstImpact.HitCollider);
            }
            finally
            {
                unload = SceneManager.UnloadSceneAsync(other);
            }
            yield return unload;
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator SerializedTemplateExpandsAndReenablesOnlyCachedColliders()
        {
            var template = UnityEditor.AssetDatabase.LoadAssetAtPath<RangeArrowTemplate>(
                "Assets/_Project/Prefabs/Projectiles/RangeArrow.prefab");
            Assert.IsNotNull(template);
            using var rig = new RangeArrowsTestRig(initialArrowCount: 0, template: template);
            var arrows = rig.Arrows;
            int first = arrows.FireArrowForTest(Shot);
            Assert.IsTrue(arrows.TryGetArrowInstance(first, out var root, out var flight, out var visual));
            var copy = root.GetComponent<RangeArrowTemplate>();
            var part = copy.Colliders[0];
            Assert.AreSame(copy.DropRigidbody, flight.DropRigidbody);
            Assert.AreSame(copy.Tip, flight.TipPoint);
            Assert.IsTrue(rig.Caster.Registry.IsIgnored(part));
            var child = new GameObject("Unbound");
            var extra = child.AddComponent<BoxCollider>();
            extra.enabled = false;
            child.transform.SetParent(root, false);
            Assert.IsFalse(rig.Caster.Registry.IsIgnored(extra));

            for (int i = 0; i < 8; i++)
            {
                visual.SetBlocked(true);
                visual.SetOpacity(0f);
                flight.CancelFlight();
                Assert.IsFalse(rig.Caster.Registry.IsIgnored(part));
                int id = arrows.FireArrowForTest(Shot);
                Assert.IsTrue(arrows.TryGetArrowInstance(id, out var reused, out var next, out _));
                Assert.AreSame(root, reused);
                Assert.AreSame(flight, next);
                Assert.IsTrue(rig.Caster.Registry.IsIgnored(part));
                Assert.IsFalse(rig.Caster.Registry.IsIgnored(extra));
                Assert.IsTrue(next.DropRigidbody.isKinematic);
                Assert.IsFalse(next.DropRigidbody.useGravity);
                Assert.IsFalse(next.HasPenetrated || next.HasRicocheted);
            }

            Assert.AreEqual(1, arrows.PoolCapacity);
            rig.StepArrowsUntilIdle();
            Assert.AreEqual(1, rig.Score.HistoryCount);
            arrows.Dispose();
            Assert.IsFalse(rig.Caster.Registry.IsIgnored(part));
            yield return null;
            Assert.IsTrue(root == null);
        }
#endif
    }
}

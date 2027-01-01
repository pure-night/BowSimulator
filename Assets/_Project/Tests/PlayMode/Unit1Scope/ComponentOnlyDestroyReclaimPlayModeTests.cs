using System.Collections;
using BowSimulator.Composition;
using BowSimulator.Core;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BowSimulator.Tests.PlayMode.Unit1Scope
{
    public sealed class ComponentOnlyDestroyReclaimPlayModeTests
    {
        private const int MaxBoundedFrames = 6;

        private Scene _hostScene;
        private Scene _rangeScene;
        private GameManager _entry;
        private RangePreferences _preferences;

        [SetUp]
        public void SetUp()
        {
            ScopeGenerationLedger.ResetStaticGuardsForTests();
            ScopeLifecycleTelemetry.Reset();
            MapScopeLoader.TestMapInstallerTransform = null;
            _hostScene = SceneManager.GetActiveScene();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            MapScopeLoader.TestMapInstallerTransform = null;
            ScopeLifecycleTelemetry.Reset();
            if (_hostScene.IsValid() && _hostScene.isLoaded)
                SceneManager.SetActiveScene(_hostScene);
            if (_rangeScene.IsValid() && _rangeScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_rangeScene);
            ScopeGenerationLedger.ResetStaticGuardsForTests();
            yield return null;
        }

        private IEnumerator LoadActiveManualRange(ControlledLeaseProvider provider)
        {
            void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != "ForestRange") return;
                _rangeScene = scene;
                SceneManager.SetActiveScene(scene);
                _entry = scene.GetRootGameObjects()[0].GetComponent<GameManager>();
                _preferences = new RangePreferences(null);
                _entry.BindPreferences(_preferences);
                _entry.UseManualSimulation();
                _entry.BindProvider(provider);
            }

            SceneManager.sceneLoaded += HandleSceneLoaded;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= HandleSceneLoaded;

            provider.Complete(_entry);
            yield return null;
            Assert.IsTrue(_entry.IsReady);
        }

        private static IEnumerator WaitForT1Bounded(ScopeGenerationLedger ledger)
        {
            for (int i = 0; i < MaxBoundedFrames; i++)
            {
                yield return null;
                if (ledger.ShutdownHandle != null && ledger.ShutdownHandle.IsT1Complete)
                    yield break;
            }
        }

        [UnityTest]
        public IEnumerator DestroyEntryComponentOnly_WhileHostGameObjectAndSceneStayAlive_ReclaimsAllTargetsAndReturnsLeaseOnce()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveManualRange(provider);

            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            ScoreSession oldScore = _entry.Score;
            GameObject entryObject = _entry.gameObject;
            GameObject mapHost = ledger.ParentScope.Host;
            GameObject facilityHost = ledger.ChildScopes[0].Host;
            Transform runtimeRoot = _entry.transform.Find("RuntimeRoot");
            WeaponControllerBehaviour weapon = _entry.GetComponent<WeaponControllerBehaviour>();

            Assert.IsTrue(entryObject && mapHost && facilityHost && runtimeRoot && weapon);

            // 씬과 소유 GameObject를 유지한 채 GameManager 컴포넌트만 단독 제거한다.
            Object.Destroy(_entry);
            yield return WaitForT1Bounded(ledger);

            Assert.IsTrue(entryObject != null, "Owner GameObject should remain alive when only GameManager component is destroyed");
            Assert.IsTrue(!_entry, "GameManager component should be destroyed");
            Assert.IsNotNull(ledger.ShutdownHandle);
            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.IsTrue(oldScore.IsShutdownBlocked);
            Assert.IsNull(RenderSettings.sun);
            Assert.IsTrue(!mapHost, "MapScopeHost remained alive after Destroy(entry)");
            Assert.IsTrue(!facilityHost, "FacilityScopeHost remained alive after Destroy(entry)");
            Assert.IsTrue(!runtimeRoot, "RuntimeRoot remained alive after Destroy(entry)");
            Assert.IsTrue(!weapon, "WeaponControllerBehaviour remained alive after Destroy(entry)");
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete, "T1 did not complete within bounded frames after Destroy(entry)");
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(0, ledger.ShutdownHandle.AliveTrackedTargetCount);
            Assert.AreEqual(0, ledger.ShutdownHandle.UnreturnedLeaseCount);
            Assert.AreEqual(0, ledger.ExplicitHostDestroyRequestCount);
            Assert.AreEqual(0, ledger.ExternalTargetDestroyRequestCount);
            Assert.AreEqual(4, ledger.ReclaimedTargetDestroyRequestCount);
            Assert.AreEqual(4, ledger.TotalDestroyRequestCount);
            Assert.AreEqual(1, ledger.ParentScope.HostDestroyRequestCount);
            Assert.AreEqual(1, ledger.ChildScopes[0].HostDestroyRequestCount);
            Assert.AreEqual(1, ledger.GetRuntimeRootDestroyRequestCount(runtimeRoot));
            Assert.AreEqual(1, ledger.GetRuntimeComponentDestroyRequestCount(weapon));
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
        }

        [UnityTest]
        public IEnumerator DestroyParentScopeComponentOnly_WhileHostGameObjectAndSceneStayAlive_ReclaimsAllTargetsAndReturnsLeaseOnce()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveManualRange(provider);

            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            ScoreSession oldScore = _entry.Score;
            GameObject mapHost = ledger.ParentScope.Host;
            ManualLifetimeScope parentScope = ledger.ParentScope.Scope;
            GameObject facilityHost = ledger.ChildScopes[0].Host;
            Transform runtimeRoot = _entry.transform.Find("RuntimeRoot");
            WeaponControllerBehaviour weapon = _entry.GetComponent<WeaponControllerBehaviour>();

            Assert.IsTrue(mapHost && parentScope && facilityHost && runtimeRoot && weapon);

            // 씬과 호스트 GameObject를 유지한 채 부모 ManualLifetimeScope 컴포넌트만 단독 제거한다.
            Object.Destroy(parentScope);
            yield return WaitForT1Bounded(ledger);

            Assert.IsTrue(!parentScope, "Parent ManualLifetimeScope component should be destroyed");
            Assert.IsNotNull(ledger.ShutdownHandle);
            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.IsFalse(_entry.IsReady);
            Assert.IsNull(_entry.Score);
            Assert.IsTrue(oldScore.IsShutdownBlocked);
            Assert.IsNull(RenderSettings.sun);
            Assert.IsTrue(!mapHost, "MapScopeHost remained alive after Destroy(parentScope)");
            Assert.IsTrue(!facilityHost, "FacilityScopeHost remained alive after Destroy(parentScope)");
            Assert.IsTrue(!runtimeRoot, "RuntimeRoot remained alive after Destroy(parentScope)");
            Assert.IsTrue(!weapon, "WeaponControllerBehaviour remained alive after Destroy(parentScope)");
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete, "T1 did not complete within bounded frames after Destroy(parentScope)");
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(0, ledger.ShutdownHandle.AliveTrackedTargetCount);
            Assert.AreEqual(0, ledger.ShutdownHandle.UnreturnedLeaseCount);
            Assert.AreEqual(0, ledger.ExplicitHostDestroyRequestCount);
            Assert.AreEqual(0, ledger.ExternalTargetDestroyRequestCount);
            Assert.AreEqual(4, ledger.ReclaimedTargetDestroyRequestCount);
            Assert.AreEqual(4, ledger.TotalDestroyRequestCount);
            Assert.AreEqual(1, ledger.ParentScope.HostDestroyRequestCount);
            Assert.AreEqual(1, ledger.ChildScopes[0].HostDestroyRequestCount);
            Assert.AreEqual(1, ledger.GetRuntimeRootDestroyRequestCount(runtimeRoot));
            Assert.AreEqual(1, ledger.GetRuntimeComponentDestroyRequestCount(weapon));
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
        }

        [UnityTest]
        public IEnumerator DestroyChildScopeComponentOnly_WhileHostGameObjectAndSceneStayAlive_ReclaimsAllTargetsAndReturnsLeaseOnce()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveManualRange(provider);

            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            ScoreSession oldScore = _entry.Score;
            GameObject mapHost = ledger.ParentScope.Host;
            GameObject facilityHost = ledger.ChildScopes[0].Host;
            ManualLifetimeScope childScope = ledger.ChildScopes[0].Scope;
            Transform runtimeRoot = _entry.transform.Find("RuntimeRoot");
            WeaponControllerBehaviour weapon = _entry.GetComponent<WeaponControllerBehaviour>();

            Assert.IsTrue(mapHost && facilityHost && childScope && runtimeRoot && weapon);

            // 씬과 호스트 GameObject를 유지한 채 자식 ManualLifetimeScope 컴포넌트만 단독 제거한다.
            Object.Destroy(childScope);
            yield return WaitForT1Bounded(ledger);

            Assert.IsTrue(!childScope, "Child ManualLifetimeScope component should be destroyed");
            Assert.IsNotNull(ledger.ShutdownHandle);
            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.IsFalse(_entry.IsReady);
            Assert.IsNull(_entry.Score);
            Assert.IsTrue(oldScore.IsShutdownBlocked);
            Assert.IsNull(RenderSettings.sun);
            Assert.IsTrue(!facilityHost, "FacilityScopeHost remained alive after Destroy(childScope)");
            Assert.IsTrue(!mapHost, "MapScopeHost remained alive after Destroy(childScope)");
            Assert.IsTrue(!runtimeRoot, "RuntimeRoot remained alive after Destroy(childScope)");
            Assert.IsTrue(!weapon, "WeaponControllerBehaviour remained alive after Destroy(childScope)");
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete, "T1 did not complete within bounded frames after Destroy(childScope)");
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(0, ledger.ShutdownHandle.AliveTrackedTargetCount);
            Assert.AreEqual(0, ledger.ShutdownHandle.UnreturnedLeaseCount);
            Assert.AreEqual(0, ledger.ExplicitHostDestroyRequestCount);
            Assert.AreEqual(0, ledger.ExternalTargetDestroyRequestCount);
            Assert.AreEqual(4, ledger.ReclaimedTargetDestroyRequestCount);
            Assert.AreEqual(4, ledger.TotalDestroyRequestCount);
            Assert.AreEqual(1, ledger.ParentScope.HostDestroyRequestCount);
            Assert.AreEqual(1, ledger.ChildScopes[0].HostDestroyRequestCount);
            Assert.AreEqual(1, ledger.GetRuntimeRootDestroyRequestCount(runtimeRoot));
            Assert.AreEqual(1, ledger.GetRuntimeComponentDestroyRequestCount(weapon));
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
        }

        [UnityTest]
        public IEnumerator ForcedSceneUnload_HasZeroDuplicateDestroyRequests_AndReturnsLeaseOnce()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveManualRange(provider);

            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            ScoreSession oldScore = _entry.Score;
            GameObject mapHost = ledger.ParentScope.Host;
            GameObject facilityHost = ledger.ChildScopes[0].Host;
            Transform runtimeRoot = _entry.transform.Find("RuntimeRoot");
            WeaponControllerBehaviour weapon = _entry.GetComponent<WeaponControllerBehaviour>();

            yield return SceneManager.UnloadSceneAsync(_rangeScene);
            yield return WaitForT1Bounded(ledger);

            Assert.IsNotNull(ledger.ShutdownHandle);
            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.IsTrue(oldScore.IsShutdownBlocked);
            Assert.IsNull(RenderSettings.sun);
            Assert.IsTrue(!mapHost && !facilityHost && !runtimeRoot && !weapon);
            Assert.AreEqual(0, ledger.ExplicitHostDestroyRequestCount);
            Assert.AreEqual(0, ledger.ExternalTargetDestroyRequestCount);
            Assert.AreEqual(0, ledger.ReclaimedTargetDestroyRequestCount);
            Assert.AreEqual(0, ledger.TotalDestroyRequestCount);
            Assert.AreEqual(0, ledger.ParentScope.HostDestroyRequestCount);
            Assert.AreEqual(0, ledger.ChildScopes[0].HostDestroyRequestCount);
            Assert.AreEqual(0, ledger.GetRuntimeRootDestroyRequestCount(runtimeRoot));
            Assert.AreEqual(0, ledger.GetRuntimeComponentDestroyRequestCount(weapon));
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
        }

        [UnityTest]
        public IEnumerator DestroyWholeEntryHierarchyGameObject_HasZeroDuplicateDestroyRequests_AndReturnsLeaseOnce()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveManualRange(provider);

            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            ScoreSession oldScore = _entry.Score;
            GameObject entryObject = _entry.gameObject;
            GameObject mapHost = ledger.ParentScope.Host;
            GameObject facilityHost = ledger.ChildScopes[0].Host;
            Transform runtimeRoot = _entry.transform.Find("RuntimeRoot");
            WeaponControllerBehaviour weapon = _entry.GetComponent<WeaponControllerBehaviour>();

            Object.Destroy(entryObject);
            yield return WaitForT1Bounded(ledger);

            Assert.IsTrue(!entryObject && !mapHost && !facilityHost && !runtimeRoot && !weapon);
            Assert.IsNotNull(ledger.ShutdownHandle);
            Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.IsTrue(oldScore.IsShutdownBlocked);
            Assert.IsNull(RenderSettings.sun);
            Assert.AreEqual(0, ledger.ExplicitHostDestroyRequestCount);
            Assert.AreEqual(0, ledger.ExternalTargetDestroyRequestCount);
            Assert.AreEqual(0, ledger.ReclaimedTargetDestroyRequestCount);
            Assert.AreEqual(0, ledger.TotalDestroyRequestCount);
            Assert.AreEqual(0, ledger.ParentScope.HostDestroyRequestCount);
            Assert.AreEqual(0, ledger.ChildScopes[0].HostDestroyRequestCount);
            Assert.AreEqual(0, ledger.GetRuntimeRootDestroyRequestCount(runtimeRoot));
            Assert.AreEqual(0, ledger.GetRuntimeComponentDestroyRequestCount(weapon));
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
        }

        [UnityTest]
        public IEnumerator DestroySingleParentHostGameObject_HasZeroDuplicateDestroyRequestForSelf_AndReclaimsRemainingThreeOnce()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveManualRange(provider);

            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            GameObject mapHost = ledger.ParentScope.Host;
            GameObject facilityHost = ledger.ChildScopes[0].Host;
            Transform runtimeRoot = _entry.transform.Find("RuntimeRoot");
            WeaponControllerBehaviour weapon = _entry.GetComponent<WeaponControllerBehaviour>();

            Object.Destroy(mapHost);
            yield return WaitForT1Bounded(ledger);

            Assert.IsTrue(!mapHost && !facilityHost && !runtimeRoot && !weapon);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(0, ledger.ParentScope.HostDestroyRequestCount);
            Assert.AreEqual(1, ledger.ChildScopes[0].HostDestroyRequestCount);
            Assert.AreEqual(1, ledger.GetRuntimeRootDestroyRequestCount(runtimeRoot));
            Assert.AreEqual(1, ledger.GetRuntimeComponentDestroyRequestCount(weapon));
            Assert.AreEqual(0, ledger.ExplicitHostDestroyRequestCount);
            Assert.AreEqual(0, ledger.ExternalTargetDestroyRequestCount);
            Assert.AreEqual(3, ledger.ReclaimedTargetDestroyRequestCount);
            Assert.AreEqual(3, ledger.TotalDestroyRequestCount);
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
        }

        [UnityTest]
        public IEnumerator DestroySingleChildHostGameObject_HasZeroDuplicateDestroyRequestForSelf_AndReclaimsRemainingThreeOnce()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveManualRange(provider);

            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            GameObject mapHost = ledger.ParentScope.Host;
            GameObject facilityHost = ledger.ChildScopes[0].Host;
            Transform runtimeRoot = _entry.transform.Find("RuntimeRoot");
            WeaponControllerBehaviour weapon = _entry.GetComponent<WeaponControllerBehaviour>();

            Object.Destroy(facilityHost);
            yield return WaitForT1Bounded(ledger);

            Assert.IsTrue(!mapHost && !facilityHost && !runtimeRoot && !weapon);
            Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
            Assert.AreEqual(1, ledger.ParentScope.HostDestroyRequestCount);
            Assert.AreEqual(0, ledger.ChildScopes[0].HostDestroyRequestCount);
            Assert.AreEqual(1, ledger.GetRuntimeRootDestroyRequestCount(runtimeRoot));
            Assert.AreEqual(1, ledger.GetRuntimeComponentDestroyRequestCount(weapon));
            Assert.AreEqual(0, ledger.ExplicitHostDestroyRequestCount);
            Assert.AreEqual(0, ledger.ExternalTargetDestroyRequestCount);
            Assert.AreEqual(3, ledger.ReclaimedTargetDestroyRequestCount);
            Assert.AreEqual(3, ledger.TotalDestroyRequestCount);
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
        }
    }
}

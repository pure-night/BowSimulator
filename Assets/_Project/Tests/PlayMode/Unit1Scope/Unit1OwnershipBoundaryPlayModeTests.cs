using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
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
    public sealed class Unit1OwnershipBoundaryPlayModeTests
    {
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
            void OnLoaded(Scene scene, LoadSceneMode mode)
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

            SceneManager.sceneLoaded += OnLoaded;
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
            SceneManager.sceneLoaded -= OnLoaded;

            provider.Complete(_entry);
            yield return null;
            Assert.IsTrue(_entry.IsReady);
        }

        [UnityTest]
        public IEnumerator CancellationCallback_ReentrantDisposeAndCloseAsync_BlocksPrematureT1_DestroysNextFrame_AndReturnsLeaseOnce()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveManualRange(provider);

            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            ScoreSession oldScore = _entry.Score;
            Transform runtimeRoot = _entry.transform.Find("RuntimeRoot");
            Assert.IsNotNull(runtimeRoot);
            Assert.IsNotNull(RenderSettings.sun);

            bool hasSeenReadyInCallback = true;
            bool hasSeenScoreInCallback = true;
            bool hasSeenT1CompleteDuringT0 = true;
            int releaseAttemptsDuringT0 = -1;
            Task<ScopeTeardownState> reentrantCloseTask = null;

            // 정상 맵에 취소 토큰과 대기 준비를 등록하고, 취소 콜백에서 중첩 Dispose/CloseAsync + EndPendingPrepare 호출
            var cts = new CancellationTokenSource();
            CancellationToken token = ledger.RegisterCancellationSource(cts);
            ledger.BeginPendingPrepare();

            using (token.Register(() =>
            {
                hasSeenReadyInCallback = _entry.IsReady;
                hasSeenScoreInCallback = _entry.Score != null;
                _entry.Dispose();
                reentrantCloseTask = _entry.CloseAsync();
                ledger.EndPendingPrepare();
                hasSeenT1CompleteDuringT0 = ledger.ShutdownHandle.IsT1Complete;
                releaseAttemptsDuringT0 = provider.ReleaseAttempts;
            }))
            {
                Task<ScopeTeardownState> outerTask = _entry.CloseAsync();

                // 취소 콜백 시점에 이미 공개·Score가 차단됐고, T0 완료 전에는 T1 완료·사용권 반환이 불가해야 한다.
                Assert.IsFalse(hasSeenReadyInCallback);
                Assert.IsFalse(hasSeenScoreInCallback);
                Assert.IsFalse(hasSeenT1CompleteDuringT0);
                Assert.AreEqual(0, releaseAttemptsDuringT0);
                Assert.IsTrue(ledger.ShutdownHandle.IsT0Complete);
                Assert.AreSame(outerTask, reentrantCloseTask);

                // T0 직후 환경 복원·구독 0·Score 차단 확인
                Assert.IsNull(RenderSettings.sun);
                Assert.IsNull(_entry.Score);
                Assert.IsTrue(oldScore.IsShutdownBlocked);
                Assert.AreEqual(0, provider.ReleaseAttempts);

                // 한 프레임 뒤 실물 소멸 및 T1 반환 1회 완료
                yield return null;
                Assert.IsTrue(runtimeRoot == null, "RuntimeRoot was abandoned alive after reentrant Dispose in cancel callback");

                yield return null;
                Assert.IsTrue(ledger.ShutdownHandle.IsT1Complete, "T1 did not complete after reentrant Dispose in cancel callback");
                Assert.AreEqual(ScopeTeardownState.Completed, ledger.ShutdownHandle.State);
                Assert.AreEqual(1, provider.SuccessfulReleases);
                Assert.AreEqual(0, _entry.transform.childCount);
            }
        }

        [UnityTest]
        public IEnumerator OnApplicationQuit_JoinsCommonT0_AndDoesNotFakeLeaseReturnWhileObjectsStayAlive()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveManualRange(provider);

            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            ScoreSession oldScore = _entry.Score;
            Transform runtimeRoot = _entry.transform.Find("RuntimeRoot");
            Assert.IsNotNull(runtimeRoot);

            // OnApplicationQuit 호출 시 공통 T0에 합류해야 하며, 실물이 생존 중이면 반환 성공을 꾸미지 않고 미결로 기록한다.
            _entry.SendMessage("OnApplicationQuit");

            ShutdownCompletionHandle handle = _entry.ShutdownHandle;
            Assert.IsNotNull(handle, "OnApplicationQuit did not enter common T0 shutdown");
            Assert.IsTrue(handle.IsT0Complete);
            Assert.IsTrue(handle.IsQuitWithoutNextFrame);
            Assert.IsFalse(handle.IsT1Complete);
            Assert.IsTrue(handle.HasUnresolvedPending);
            Assert.AreEqual(ScopeTeardownState.PendingDeferredDestroy, handle.State);
            Assert.Greater(handle.AliveTrackedTargetCount, 0);
            Assert.AreEqual(1, handle.UnreturnedLeaseCount);
            Assert.IsTrue(handle.CompletionTask.IsCompleted);
            Assert.AreEqual(ScopeTeardownState.PendingDeferredDestroy, handle.CompletionTask.Result);

            Assert.IsFalse(_entry.IsReady);
            Assert.IsNull(_entry.Score);
            Assert.IsTrue(oldScore.IsShutdownBlocked);
            Assert.IsNull(RenderSettings.sun);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            Assert.AreEqual(0, provider.ReleaseAttempts);

            // 후속 Dispose 재호출도 이중 실행 0건
            _entry.Dispose();
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ForcedDestroyOfSingleScopeHost_WhileSceneStaysLoaded_DestroysRemainingRootsAndCompletesT1()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveManualRange(provider);

            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            GameObject mapHost = ledger.ParentScope.Host;
            GameObject facilityHost = ledger.ChildScopes[0].Host;
            Transform runtimeRoot = _entry.transform.Find("RuntimeRoot");
            WeaponControllerBehaviour weapon = _entry.GetComponent<WeaponControllerBehaviour>();

            Assert.IsTrue(mapHost && facilityHost && runtimeRoot && weapon);

            // 씬 언로드가 아니라 개별 부모 스코프 호스트 1개만 강제 파괴한다.
            UnityEngine.Object.Destroy(mapHost);

            yield return null;
            Assert.IsNotNull(_entry.ShutdownHandle);
            Assert.IsTrue(_entry.ShutdownHandle.IsT0Complete);
            Assert.IsFalse(_entry.IsReady);
            Assert.IsNull(_entry.Score);
            Assert.IsNull(RenderSettings.sun);

            // 나머지 형제 호스트·RuntimeRoot·WeaponControllerBehaviour가 방치되지 않고 파괴되어야 한다.
            yield return null;
            Assert.IsTrue(!mapHost, "MapScopeHost still alive");
            Assert.IsTrue(!facilityHost, "Sibling FacilityScopeHost was abandoned alive");
            Assert.IsTrue(!runtimeRoot, "RuntimeRoot was abandoned alive");
            Assert.IsTrue(!weapon, "WeaponControllerBehaviour was abandoned alive");

            yield return null;
            Assert.IsTrue(_entry.ShutdownHandle.IsT1Complete, "T1 hung because sibling/root objects were abandoned");
            Assert.AreEqual(ScopeTeardownState.Completed, _entry.ShutdownHandle.State);
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
        }

        [UnityTest]
        public IEnumerator ForcedDestroyOfFacilityScopeHost_WhileSceneStaysLoaded_DestroysParentHostAndRootsAndCompletesT1()
        {
            var provider = new ControlledLeaseProvider();
            yield return LoadActiveManualRange(provider);

            ScopeGenerationLedger ledger = _entry.ActiveLedger;
            GameObject mapHost = ledger.ParentScope.Host;
            GameObject facilityHost = ledger.ChildScopes[0].Host;
            Transform runtimeRoot = _entry.transform.Find("RuntimeRoot");
            WeaponControllerBehaviour weapon = _entry.GetComponent<WeaponControllerBehaviour>();

            Assert.IsTrue(mapHost && facilityHost && runtimeRoot && weapon);

            // 개별 자식 스코프 호스트만 강제 파괴해도 부모 호스트·루트가 방치되지 않는다.
            UnityEngine.Object.Destroy(facilityHost);

            yield return null;
            Assert.IsNotNull(_entry.ShutdownHandle);
            Assert.IsTrue(_entry.ShutdownHandle.IsT0Complete);

            yield return null;
            Assert.IsTrue(!facilityHost, "FacilityScopeHost still alive");
            Assert.IsTrue(!mapHost, "Parent MapScopeHost was abandoned alive");
            Assert.IsTrue(!runtimeRoot, "RuntimeRoot was abandoned alive");
            Assert.IsTrue(!weapon, "WeaponControllerBehaviour was abandoned alive");

            yield return null;
            Assert.IsTrue(_entry.ShutdownHandle.IsT1Complete);
            Assert.AreEqual(ScopeTeardownState.Completed, _entry.ShutdownHandle.State);
            Assert.AreEqual(1, provider.SuccessfulReleases);
            Assert.AreEqual(1, ledger.ExternalUnitDisposeCount);
        }
    }
}

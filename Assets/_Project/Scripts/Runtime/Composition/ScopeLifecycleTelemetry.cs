using System;
using System.Diagnostics;
using BowSimulator.Core;
using BowSimulator.Scoring;

namespace BowSimulator.Composition
{
    /// <summary>
    /// 테스트 빌드 전용 실경계 관찰·계측 훅.
    /// 비개발/비시험 빌드에서는 호출부가 컴파일에서 제외되어 런타임 비용 0을 유지한다.
    /// </summary>
    public static class ScopeLifecycleTelemetry
    {
#if UNITY_INCLUDE_TESTS
        public static event Action<ScopeLifecycleRecord> OnRecord;
        public static event Action<ScopeTeardownFault> OnFault;
        public static event Action<int, GameManager, ScoreSession, ManualLifetimeScope, ManualLifetimeScope> OnPublished;
        public static event Action<int, string, int> OnInstallRegistered;
        public static event Action<int, bool> OnFirstActivation;
#endif

        [Conditional("UNITY_INCLUDE_TESTS")]
        public static void Reset()
        {
#if UNITY_INCLUDE_TESTS
            OnRecord = null;
            OnFault = null;
            OnPublished = null;
            OnInstallRegistered = null;
            OnFirstActivation = null;
#endif
        }

        public static long CaptureTimestamp()
        {
#if UNITY_INCLUDE_TESTS
            return OnRecord != null ? Stopwatch.GetTimestamp() : 0L;
#else
            return 0L;
#endif
        }

        public static long CaptureAllocatedBytes()
        {
#if UNITY_INCLUDE_TESTS
            return OnRecord != null ? GC.GetTotalMemory(false) : 0L;
#else
            return 0L;
#endif
        }

        [Conditional("UNITY_INCLUDE_TESTS")]
        public static void Emit(
            ScopeLifecycleEventKind kind,
            int generation,
            string scopeKey,
            long startTicks = 0L,
            long startBytes = 0L)
        {
#if UNITY_INCLUDE_TESTS
            Action<ScopeLifecycleRecord> handler = OnRecord;
            if (handler == null) return;
            long elapsed = startTicks > 0L ? Stopwatch.GetTimestamp() - startTicks : 0L;
            long deltaBytes = startBytes > 0L ? Math.Max(0L, GC.GetTotalMemory(false) - startBytes) : 0L;
            handler.Invoke(new ScopeLifecycleRecord(kind, generation, scopeKey, elapsed, deltaBytes));
#endif
        }

        [Conditional("UNITY_INCLUDE_TESTS")]
        public static void EmitFault(ScopeTeardownFault fault)
        {
#if UNITY_INCLUDE_TESTS
            OnFault?.Invoke(fault);
            Emit(ScopeLifecycleEventKind.TeardownFault, fault.Generation, fault.ResourceId);
#endif
        }

        [Conditional("UNITY_INCLUDE_TESTS")]
        public static void EmitPublished(
            int generation,
            GameManager entry,
            ScoreSession score,
            ManualLifetimeScope mapScope,
            ManualLifetimeScope facilityScope)
        {
#if UNITY_INCLUDE_TESTS
            OnPublished?.Invoke(generation, entry, score, mapScope, facilityScope);
            Emit(ScopeLifecycleEventKind.Publish, generation, "Map");
#endif
        }

        [Conditional("UNITY_INCLUDE_TESTS")]
        public static void EmitInstallRegistered(int generation, string scopeKey, int registrationCount)
        {
#if UNITY_INCLUDE_TESTS
            OnInstallRegistered?.Invoke(generation, scopeKey, registrationCount);
#endif
        }

        [Conditional("UNITY_INCLUDE_TESTS")]
        public static void EmitFirstActivation(int generation, bool isManual)
        {
#if UNITY_INCLUDE_TESTS
            OnFirstActivation?.Invoke(generation, isManual);
            Emit(ScopeLifecycleEventKind.FirstActivation, generation, "Map");
#endif
        }
    }
}

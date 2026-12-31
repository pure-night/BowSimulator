using System;
using System.Collections.Generic;
using BowSimulator.Flight;
using BowSimulator.Scoring;
using BowSimulator.VR;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace BowSimulator.Tests.PlayMode.Unit1Observation
{
    /// <summary>
    /// 04 §2.8: 제품이 실제로 만든 세션·점수·등록부·입력 맵·비행만 받아 적습니다.
    /// 만들거나 바꾸지 않으며, Dispose에서 구독과 실물 참조를 모두 놓습니다.
    /// </summary>
    internal sealed class RunObserver : IDisposable
    {
        // 씬 역직렬화 중의 생성은 주 스레드가 아닐 수 있다.
        private readonly object _gate = new object();
        private readonly List<WeaponExecutionSession> _sessions = new List<WeaponExecutionSession>();
        private readonly List<WeaponExecutionSession> _released = new List<WeaponExecutionSession>();
        private readonly Dictionary<WeaponExecutionSession, int> _firstDraws = new Dictionary<WeaponExecutionSession, int>();
        private readonly List<ScoreSession> _scores = new List<ScoreSession>();
        private readonly Dictionary<ScoreSession, int> _launches = new Dictionary<ScoreSession, int>();
        private readonly Dictionary<ScoreSession, int> _records = new Dictionary<ScoreSession, int>();
        private readonly List<ArrowSurfaceRegistry> _registries = new List<ArrowSurfaceRegistry>();
        private readonly List<ArrowFlightController> _flights = new List<ArrowFlightController>();
        private readonly List<InputActionMap> _leftMaps = new List<InputActionMap>();
        private readonly List<InputActionMap> _rightMaps = new List<InputActionMap>();

        internal RunObserver()
        {
            WeaponControllerBehaviour.OnSessionCreated += HandleSessionCreated;
            WeaponControllerBehaviour.OnSessionConsuming += HandleSessionConsuming;
            WeaponControllerBehaviour.OnSessionReleased += HandleSessionReleased;
            HandActions.OnMapCreated += HandleMapCreated;
            ScoreSession.OnSessionCreated += HandleScoreCreated;
            ScoreSession.OnShotLaunched += HandleShotLaunched;
            ScoreSession.OnRecordInserted += HandleRecordInserted;
            ArrowSurfaceRegistry.OnRegistryCreated += HandleRegistryCreated;
            ArrowFlightController.OnFlightStarted += HandleFlightStarted;
        }

        internal IReadOnlyList<WeaponExecutionSession> Sessions => _sessions;
        internal IReadOnlyList<WeaponExecutionSession> Released => _released;
        internal IReadOnlyList<ScoreSession> Scores => _scores;
        internal IReadOnlyList<ArrowSurfaceRegistry> Registries => _registries;
        internal IReadOnlyList<ArrowFlightController> Flights => _flights;
        internal int MapCount => _leftMaps.Count + _rightMaps.Count;
        internal int ConsumedFrames { get; private set; }

        internal WeaponExecutionSession Session => Only(_sessions);
        internal ScoreSession Score => Only(_scores);
        internal ArrowSurfaceRegistry Registry => Only(_registries);
        internal InputActionMap LeftMap => Only(_leftMaps);
        internal InputActionMap RightMap => Only(_rightMaps);

        internal int LaunchesOf(ScoreSession score) => _launches.TryGetValue(score, out int count) ? count : 0;
        internal int RecordsOf(ScoreSession score) => _records.TryGetValue(score, out int count) ? count : 0;

        /// <summary>세션이 처음 한 프레임을 소비한 순간의 최대 당김(cm)입니다.</summary>
        internal int FirstDrawOf(WeaponExecutionSession session)
        {
            Assert.IsTrue(_firstDraws.TryGetValue(session, out int centimeters), "아직 소비하지 않은 세션입니다.");
            return centimeters;
        }

        /// <summary>정상 실행에서 실물이 하나씩만 만들어졌는지 확인합니다.</summary>
        internal void AssertSingleRun(int mapCount)
        {
            Assert.AreEqual(1, _sessions.Count, "무기 세션");
            Assert.AreEqual(1, _scores.Count, "점수 세션");
            Assert.AreEqual(1, _registries.Count, "표면 등록부");
            Assert.AreEqual(mapCount, MapCount, "손 입력 맵");
        }

        /// <summary>공개되지 않은 임시 세션까지 발사와 기록이 하나도 없었는지 확인합니다.</summary>
        internal void AssertNoShots()
        {
            Assert.AreEqual(0, _flights.Count, "비행 시작");
            Assert.AreEqual(0, _launches.Count, "발사 확정");
            Assert.AreEqual(0, _records.Count, "기록 삽입");
            foreach (var score in _scores)
            {
                Assert.AreEqual(0, score.Shots);
                Assert.AreEqual(0, score.Entries);
            }
        }

        public void Dispose()
        {
            WeaponControllerBehaviour.OnSessionCreated -= HandleSessionCreated;
            WeaponControllerBehaviour.OnSessionConsuming -= HandleSessionConsuming;
            WeaponControllerBehaviour.OnSessionReleased -= HandleSessionReleased;
            HandActions.OnMapCreated -= HandleMapCreated;
            ScoreSession.OnSessionCreated -= HandleScoreCreated;
            ScoreSession.OnShotLaunched -= HandleShotLaunched;
            ScoreSession.OnRecordInserted -= HandleRecordInserted;
            ArrowSurfaceRegistry.OnRegistryCreated -= HandleRegistryCreated;
            ArrowFlightController.OnFlightStarted -= HandleFlightStarted;
            _sessions.Clear();
            _released.Clear();
            _firstDraws.Clear();
            _scores.Clear();
            _launches.Clear();
            _records.Clear();
            _registries.Clear();
            _flights.Clear();
            _leftMaps.Clear();
            _rightMaps.Clear();
            ConsumedFrames = 0;
        }

        private static T Only<T>(List<T> items)
        {
            Assert.AreEqual(1, items.Count, typeof(T).Name);
            return items[0];
        }

        private void HandleSessionCreated(WeaponExecutionSession session) => _sessions.Add(session);
        private void HandleSessionReleased(WeaponExecutionSession session) => _released.Add(session);
        private void HandleFlightStarted(ArrowFlightController flight) => _flights.Add(flight);
        private void HandleShotLaunched(ScoreSession score) => _launches[score] = LaunchesOf(score) + 1;
        private void HandleRecordInserted(ScoreSession score) => _records[score] = RecordsOf(score) + 1;

        private void HandleSessionConsuming(WeaponExecutionSession session)
        {
            ConsumedFrames++;
            if (!_firstDraws.ContainsKey(session))
                _firstDraws.Add(session, session.PersonalDrawSettings.ActiveMaxDrawCm);
        }

        private void HandleMapCreated(InputActionMap map, bool isLeft) => (isLeft ? _leftMaps : _rightMaps).Add(map);

        private void HandleScoreCreated(ScoreSession score)
        {
            lock (_gate) _scores.Add(score);
        }

        private void HandleRegistryCreated(ArrowSurfaceRegistry registry)
        {
            lock (_gate) _registries.Add(registry);
        }
    }
}

using System;
using BowSimulator.Composition;
using BowSimulator.Flight;
using BowSimulator.Projectiles;
using BowSimulator.Scoring;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Unit1Scope
{
    /// <summary>
    /// 자동 비행 한 발의 실물과 점수 세션을 종료 뒤까지 보관하고 값을 읽습니다.
    /// 원장의 T0 시작·완료 기록 순간에도 값을 남겨 강제 언로드처럼 호출자가 경계를 잡을 수 없는 종료도 관측합니다.
    /// </summary>
    internal sealed class FlightRaceProbe : IDisposable
    {
        private readonly int _generation;
        private readonly ScoreSession _score;
        private readonly RangeArrows _arrows;
        private int _flightNotices;
        private int _arrowNotices;
        private int _scoreNotices;
        private int _records;

        internal ArrowFlightController Flight { get; private set; }
        internal Transform ArrowRoot { get; private set; }
        internal int T0StartCount { get; private set; }
        internal int T0CompleteCount { get; private set; }
        internal FlightRaceSample AtT0Start { get; private set; }
        internal FlightRaceSample AtT0Complete { get; private set; }

        internal FlightRaceProbe(ScopeGenerationLedger ledger, ScoreSession score, RangeArrows arrows)
        {
            _generation = ledger.Generation;
            _score = score;
            _arrows = arrows;
            _score.OnChanged += HandleScoreChanged;
            _arrows.OnArrowLaunched += HandleArrowLaunched;
            _arrows.OnArrowImpacted += HandleArrowImpacted;
            ScoreSession.OnRecordInserted += HandleRecordInserted;
            ScopeLifecycleTelemetry.OnRecord += HandleScopeRecord;
        }

        internal void Fire(ArrowLaunchParams launch)
        {
            int id = _arrows.FireArrowForTest(launch);
            Assert.IsTrue(_arrows.TryGetArrowInstance(id, out Transform root, out ArrowFlightController flight, out _));
            Assert.IsFalse(flight.UseManualStepping, "자동 비행이어야 합니다.");
            Assert.IsFalse(_arrows.FieldManager.UseManualTick, "자동 비행이어야 합니다.");
            ArrowRoot = root;
            Flight = flight;
            flight.OnAnyImpact += HandleImpact;
            flight.OnFlightEnded += HandleFlightEnded;
        }

        /// <summary>실물이 파괴된 뒤에도 보관한 관리 객체의 실제 값을 읽습니다.</summary>
        internal FlightRaceSample Read() => new FlightRaceSample(Flight.SimulatedFlightTime, Flight.CurrentTipPosition,
            Flight.ImpactCount, _flightNotices, _arrowNotices, _scoreNotices, _score.Shots, _records,
            _score.Entries, _score.Total);

        public void Dispose()
        {
            _score.OnChanged -= HandleScoreChanged;
            _arrows.OnArrowLaunched -= HandleArrowLaunched;
            _arrows.OnArrowImpacted -= HandleArrowImpacted;
            ScoreSession.OnRecordInserted -= HandleRecordInserted;
            ScopeLifecycleTelemetry.OnRecord -= HandleScopeRecord;
            if (ReferenceEquals(Flight, null)) return;
            Flight.OnAnyImpact -= HandleImpact;
            Flight.OnFlightEnded -= HandleFlightEnded;
        }

        private void HandleImpact(ArrowImpactInfo impact) => _flightNotices++;
        private void HandleFlightEnded(ArrowFlightEndInfo end) => _flightNotices++;
        private void HandleArrowLaunched(int id, ArrowLaunchParams launch) => _arrowNotices++;
        private void HandleArrowImpacted(int id, ArrowImpactInfo impact) => _arrowNotices++;
        private void HandleScoreChanged() => _scoreNotices++;

        private void HandleRecordInserted(ScoreSession score)
        {
            if (ReferenceEquals(score, _score)) _records++;
        }

        private void HandleScopeRecord(ScopeLifecycleRecord record)
        {
            if (record.Generation != _generation) return;
            if (record.Kind == ScopeLifecycleEventKind.T0Start)
            {
                T0StartCount++;
                AtT0Start = Read();
            }
            else if (record.Kind == ScopeLifecycleEventKind.T0Complete)
            {
                T0CompleteCount++;
                AtT0Complete = Read();
            }
        }
    }
}

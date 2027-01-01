using BowSimulator.Flight;
using BowSimulator.Scoring;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Unit1Scope
{
    /// <summary>한 순간의 실제 비행 시뮬레이션 값과 통지·득점 누계입니다. 종료 경계 앞뒤를 통째로 비교합니다.</summary>
    internal readonly struct FlightRaceSample
    {
        internal float FlightSeconds { get; }
        internal Vector3 TipPosition { get; }
        internal int ImpactCount { get; }
        internal int FlightNotices { get; }
        internal int ArrowNotices { get; }
        internal int ScoreNotices { get; }
        internal int Shots { get; }
        internal int Records { get; }
        internal int Entries { get; }
        internal int Total { get; }

        /// <summary>비행 실물, 점수 세션, 통지 누계에서 지금 값을 직접 읽습니다. 비교는 모든 필드의 기본 값 비교입니다.</summary>
        internal FlightRaceSample(ArrowFlightController flight, ScoreSession score, FlightRaceProbe notices)
        {
            FlightSeconds = flight.SimulatedFlightTime;
            TipPosition = flight.CurrentTipPosition;
            ImpactCount = flight.ImpactCount;
            FlightNotices = notices.FlightNotices;
            ArrowNotices = notices.ArrowNotices;
            ScoreNotices = notices.ScoreNotices;
            Shots = score.Shots;
            Records = notices.Records;
            Entries = score.Entries;
            Total = score.Total;
        }

        public override string ToString() =>
            $"비행 {FlightSeconds:F4}s 촉 {TipPosition.ToString("F4")} 접촉 {ImpactCount} 비행통지 {FlightNotices} " +
            $"화살통지 {ArrowNotices} 점수통지 {ScoreNotices} 발사 {Shots} 기록 {Records} Entries {Entries} 합계 {Total}";
    }
}

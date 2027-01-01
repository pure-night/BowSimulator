using System;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Unit1Scope
{
    /// <summary>한 순간의 실제 비행 시뮬레이션 값과 통지·득점 누계입니다. 종료 경계 앞뒤를 통째로 비교합니다.</summary>
    internal readonly struct FlightRaceSample : IEquatable<FlightRaceSample>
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

        internal FlightRaceSample(float flightSeconds, Vector3 tipPosition, int impactCount, int flightNotices,
            int arrowNotices, int scoreNotices, int shots, int records, int entries, int total)
        {
            FlightSeconds = flightSeconds;
            TipPosition = tipPosition;
            ImpactCount = impactCount;
            FlightNotices = flightNotices;
            ArrowNotices = arrowNotices;
            ScoreNotices = scoreNotices;
            Shots = shots;
            Records = records;
            Entries = entries;
            Total = total;
        }

        public bool Equals(FlightRaceSample other) =>
            FlightSeconds.Equals(other.FlightSeconds) && TipPosition.Equals(other.TipPosition) &&
            ImpactCount == other.ImpactCount && FlightNotices == other.FlightNotices &&
            ArrowNotices == other.ArrowNotices && ScoreNotices == other.ScoreNotices &&
            Shots == other.Shots && Records == other.Records && Entries == other.Entries && Total == other.Total;

        public override bool Equals(object other) => other is FlightRaceSample sample && Equals(sample);

        public override int GetHashCode() => HashCode.Combine(FlightSeconds, TipPosition, ImpactCount, Entries);

        public override string ToString() =>
            $"비행 {FlightSeconds:F4}s 촉 {TipPosition.ToString("F4")} 접촉 {ImpactCount} 비행통지 {FlightNotices} " +
            $"화살통지 {ArrowNotices} 점수통지 {ScoreNotices} 발사 {Shots} 기록 {Records} Entries {Entries} 합계 {Total}";
    }
}

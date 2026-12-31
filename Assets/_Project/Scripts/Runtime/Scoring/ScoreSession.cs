using System;
using UnityEngine;

namespace BowSimulator.Scoring
{
    public sealed class ScoreSession
    {
        public const int ListCapacity = 10;
        public const int PlotCapacity = 12;
        private readonly ShotRecord[] _history = new ShotRecord[ListCapacity];
        private readonly ShotRecord[,] _plot = new ShotRecord[5, PlotCapacity];
        private readonly int[] _hits = new int[5];
        private int _generation;
        public int Shots { get; private set; }
        public int Entries { get; private set; }
        public int Total { get; private set; }
        public int HistoryCount => Math.Min(Entries, ListCapacity);
        public double? Average => Entries == 0 ? null : (double)Total / Entries;
        public event Action OnChanged;

#if UNITY_INCLUDE_TESTS
        public static event Action<ScoreSession> SessionCreated;
        public static event Action<ScoreSession> ShotLaunched;
        public static event Action<ScoreSession> RecordInserted;
#endif

        public ScoreSession()
        {
#if UNITY_INCLUDE_TESTS
            SessionCreated?.Invoke(this);
#endif
        }

        public void Launch(ShotTicket ticket, Vector3 tip, bool hasAssist)
        {
            ticket.Begin(this, _generation, tip, hasAssist);
            Shots++;
#if UNITY_INCLUDE_TESTS
            ShotLaunched?.Invoke(this);
#endif
            OnChanged?.Invoke();
        }

        // Call only on the entry plane of the front face, before penetration or reflection.
        public bool TryRecord(ShotTicket ticket, TargetFace face, Vector3 contact,
            Vector2 faceOffset, ImpactKind kind)
        {
            if (ticket.Session != this || ticket.Generation != _generation) return false;
            int index = PlotIndex(face.Range);
            if (ticket.HasRebounded) kind = ImpactKind.Rebounded;
            var record = new ShotRecord(Entries + 1, face, faceOffset,
                Vector3.Distance(ticket.Origin, contact), ticket.HasAssist, kind);
            ticket.End();
            _history[Entries++ % ListCapacity] = record;
            _plot[index, _hits[index]++ % PlotCapacity] = record;
            Total += record.Points;
#if UNITY_INCLUDE_TESTS
            RecordInserted?.Invoke(this);
#endif
            OnChanged?.Invoke();
            return true;
        }

        public ShotRecord Recent(int age)
        {
            if (age < 0 || age >= HistoryCount) throw new ArgumentOutOfRangeException(nameof(age));
            return _history[(Entries - 1 - age) % ListCapacity];
        }

        public int MarkCount(int range) => Math.Min(_hits[PlotIndex(range)], PlotCapacity);

        public ShotRecord Mark(int range, int age)
        {
            if (age < 0 || age >= MarkCount(range)) throw new ArgumentOutOfRangeException(nameof(age));
            int index = PlotIndex(range);
            return _plot[index, (_hits[index] - 1 - age) % PlotCapacity];
        }

        public void Clear()
        {
            _generation++;
            Shots = Entries = Total = 0;
            Array.Clear(_hits, 0, _hits.Length);
            OnChanged?.Invoke();
        }

        private static int PlotIndex(int range) => range switch
        {
            5 => 0, 10 => 1, 20 => 2, 30 => 3, 50 => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(range))
        };
    }
}

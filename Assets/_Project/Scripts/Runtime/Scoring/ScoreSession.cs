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
        private bool _isShutdownBlocked;
        private Delegate _cachedOnChangedKey;
        private Delegate[] _cachedOnChangedList;

        public int Shots { get; private set; }
        public int Entries { get; private set; }
        public int Total { get; private set; }
        public bool IsShutdownBlocked => _isShutdownBlocked;
        public int HistoryCount => Math.Min(Entries, ListCapacity);
        public double? Average => Entries == 0 ? null : (double)Total / Entries;
        public event Action OnChanged;

#if UNITY_INCLUDE_TESTS
        public static event Action<ScoreSession> OnSessionCreated;
        public static event Action<ScoreSession> OnShotLaunched;
        public static event Action<ScoreSession> OnRecordInserted;
#endif

        public ScoreSession()
        {
#if UNITY_INCLUDE_TESTS
            OnSessionCreated?.Invoke(this);
#endif
        }

        /// <summary>
        /// T0 종료 차단: 기존 기록을 초기화하지 않고 진행 중인 OnChanged 나머지 구독자와 후속 발사/기록 쓰기를 즉시 차단한다.
        /// 맵/시설 소유자(예: GameFlow.Dispose)가 소유 세션 종료 시 1회 호출한다.
        /// </summary>
        public void StopForShutdown()
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            _isShutdownBlocked = true;
            OnChanged = null;
            _cachedOnChangedKey = null;
            _cachedOnChangedList = null;
        }

        public void Launch(ShotTicket ticket, Vector3 tip, bool hasAssist)
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            ticket.Begin(this, _generation, tip, hasAssist);
            Shots++;
#if UNITY_INCLUDE_TESTS
            OnShotLaunched?.Invoke(this);
#endif
            InvokeChanged();
        }

        // Call only on the entry plane of the front face, before penetration or reflection.
        public bool TryRecord(ShotTicket ticket, TargetFace face, Vector3 contact,
            Vector2 faceOffset, ImpactKind kind)
        {
            if (_isShutdownBlocked || ticket.Session != this || ticket.Generation != _generation) return false;
            int index = PlotIndex(face.Range);
            if (ticket.HasRebounded) kind = ImpactKind.Rebounded;
            var record = new ShotRecord(Entries + 1, face, faceOffset,
                Vector3.Distance(ticket.Origin, contact), ticket.HasAssist, kind);
            ticket.End();
            _history[Entries++ % ListCapacity] = record;
            _plot[index, _hits[index]++ % PlotCapacity] = record;
            Total += record.Points;
#if UNITY_INCLUDE_TESTS
            OnRecordInserted?.Invoke(this);
#endif
            InvokeChanged();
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
            if (_isShutdownBlocked)
            {
                return;
            }

            _generation++;
            Shots = Entries = Total = 0;
            Array.Clear(_hits, 0, _hits.Length);
            InvokeChanged();
        }

        private void InvokeChanged()
        {
            if (_isShutdownBlocked)
            {
                return;
            }

            Action initial = OnChanged;
            if (initial == null)
            {
                _cachedOnChangedKey = null;
                _cachedOnChangedList = null;
                return;
            }

            if (!ReferenceEquals(initial, _cachedOnChangedKey) || _cachedOnChangedList == null)
            {
                _cachedOnChangedKey = initial;
                _cachedOnChangedList = initial.GetInvocationList();
            }

            Delegate[] list = _cachedOnChangedList;
            Delegate snapshotAtStart = _cachedOnChangedKey;
            for (int i = 0; i < list.Length; i++)
            {
                if (_isShutdownBlocked)
                {
                    return;
                }

                Action current = OnChanged;
                if (current == null)
                {
                    return;
                }

                Delegate target = list[i];
                if (!ReferenceEquals(current, snapshotAtStart) && !ContainsOnChangedHandler(current, target))
                {
                    continue;
                }

                ((Action)target).Invoke();
            }
        }

        private bool ContainsOnChangedHandler(Action current, Delegate target)
        {
            if (!ReferenceEquals(current, _cachedOnChangedKey) || _cachedOnChangedList == null)
            {
                _cachedOnChangedKey = current;
                _cachedOnChangedList = current.GetInvocationList();
            }

            Delegate[] list = _cachedOnChangedList;
            for (int i = 0; i < list.Length; i++)
            {
                if (ReferenceEquals(list[i], target) || list[i].Equals(target))
                {
                    return true;
                }
            }

            return false;
        }

        private static int PlotIndex(int range) => range switch
        {
            5 => 0, 10 => 1, 20 => 2, 30 => 3, 50 => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(range))
        };
    }
}

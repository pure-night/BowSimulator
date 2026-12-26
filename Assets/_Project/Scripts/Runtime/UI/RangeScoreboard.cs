using System.Globalization;
using BowSimulator.Scoring;
using UnityEngine;
using UnityEngine.UI;

namespace BowSimulator.UI
{
    public sealed class RangeScoreboard
    {
        private static readonly Color[] Bands =
        {
            new Color32(255,205,64,255), new Color32(212,67,51,255), new Color32(49,151,195,255),
            new Color32(28,34,40,255), new Color32(240,236,216,255)
        };
        private static readonly Vector2 Plot = new Vector2(-565, 28);
        private static readonly Vector2 Reset = new Vector2(997, -695);
        private const float ResetSeconds = 1f;
        private readonly ScoreSession _session;
        private readonly WorldPanel _panel;
        private readonly Text _latest;
        private readonly Text _distance;
        private readonly Text _kind;
        private readonly Text _summary;
        private readonly Text[,] _rows = new Text[ScoreSession.ListCapacity, 5];
        private readonly RectTransform[] _rings = new RectTransform[10];
        private readonly RectTransform[] _edges = new RectTransform[10];
        private readonly RectTransform[] _marks = new RectTransform[ScoreSession.PlotCapacity];
        private readonly RectTransform _outline;
        private readonly RectTransform _horizontal;
        private readonly RectTransform _vertical;
        private readonly PanelRing _progress;
        private readonly PanelRing _body;
        private float _elapsed;
        private int _touching;
        internal Transform Root => _panel.Root;
        public Vector3 ResetPosition => _panel.Root.TransformPoint(Reset);

        public RangeScoreboard(Transform anchor, Font font, ScoreSession session)
        {
            _session = session;
            _panel = new WorldPanel("Session", anchor, font, 2400, 1600);
            _panel.Root.localPosition = Vector3.back * 0.004f;
            _panel.Box(-565, 717, 1170, 5, WorldPanel.Mint);
            _panel.Label("탄착 위치", -563, 671, 1160, 53, WorldPanel.Mint, TextAnchor.MiddleLeft, true);
            _body = _panel.Ring(Plot.x, Plot.y, 1200, new Color32(160,123,75,255));
            for (int i = 9; i >= 0; i--)
            {
                _rings[i] = _panel.Ring(Plot.x, Plot.y, 100, Bands[i / 2]).rectTransform;
                _edges[i] = _panel.Ring(Plot.x, Plot.y, 100, i == 6 || i == 7 ? Color.white : WorldPanel.Ink, 2).rectTransform;
            }
            for (int i = _marks.Length - 1; i >= 0; i--)
                _marks[i] = _panel.Ring(0, 0, 10, i == 0 ? WorldPanel.Ink : new Color(0.18f,0.75f,0.63f,0.7f)).rectTransform;
            _outline = _panel.Ring(0, 0, 16, Color.white, 3f).rectTransform;
            _horizontal = _panel.Box(0, 0, 60, 3, Color.white).rectTransform;
            _vertical = _panel.Box(0, 0, 3, 60, Color.white).rectTransform;
            _panel.Box(609, 717, 1080, 5, WorldPanel.Gold);
            _latest = _panel.Label("", 322, 571, 500, 232, WorldPanel.Gold, TextAnchor.MiddleLeft, true);
            _kind = _panel.Label("", 897, 619, 505, 60, WorldPanel.Gold, TextAnchor.MiddleRight);
            _distance = _panel.Label("", 880, 516, 540, 48, WorldPanel.Paper, TextAnchor.MiddleRight);
            string[] columns = { "번호", "표적", "실제", "점수", "표시" };
            int[] centres = { 159, 339, 539, 739, 989 };
            int[] widths = { 180, 160, 220, 160, 320 };
            for (int c = 0; c < columns.Length; c++)
                _panel.Label(columns[c], centres[c], 370, 160, 51, WorldPanel.Mint);
            for (int i = 0; i < ScoreSession.ListCapacity; i++)
            {
                int y = 287 - i * 90;
                if (i % 2 == 0) _panel.Box(609, y, 1080, 87, WorldPanel.Field);
                for (int c = 0; c < columns.Length; c++)
                    _rows[i, c] = _panel.Label("", centres[c], y, widths[c], c < 4 ? 72 : 50,
                        i == 0 ? WorldPanel.Gold : WorldPanel.Paper);
            }
            _summary = _panel.Label("", -198, -697, 1890, 61, WorldPanel.Paper, TextAnchor.MiddleLeft, true);
            _panel.Box(Reset.x, Reset.y, 328, 144, WorldPanel.Field);
            _panel.Label("초기화", 1050, Reset.y, 206, 53, WorldPanel.Gold);
            _panel.Ring(904, Reset.y, 90, WorldPanel.Ink, 12);
            _progress = _panel.Ring(904, Reset.y, 90, WorldPanel.Gold, 12);
            _progress.Set(12, 0);
            _session.OnChanged += HandleChange;
            HandleChange();
        }

        public void Detach() => _session.OnChanged -= HandleChange;

        public bool Contains(Vector3 finger)
        {
            var p = _panel.Root.InverseTransformPoint(finger);
            return Mathf.Abs(p.x - Reset.x) <= 164 && Mathf.Abs(p.y - Reset.y) <= 72 && Mathf.Abs(p.z) <= 45;
        }

        public void Touch(bool isLeft, bool isRight, float dt)
        {
            int touching = isLeft && (_touching != 2 || !isRight) ? 1 : isRight ? 2 : 0;
            if (touching != _touching) _elapsed = 0;
            _touching = touching;
            if (touching != 0 && _elapsed < ResetSeconds)
            {
                _elapsed += dt;
                if (_elapsed >= ResetSeconds) _session.Clear();
            }
            _progress.Set(12, Mathf.Clamp01(_elapsed / ResetSeconds));
        }

        private static string Decimal(double value) => System.Math.Round(value, 1,
            System.MidpointRounding.AwayFromZero).ToString("F1", CultureInfo.InvariantCulture);

        private static string Tags(ShotRecord record)
        {
            string kind = record.Kind == ImpactKind.Rebounded ? "튕김" :
                record.Kind == ImpactKind.Dropped ? "떨어짐" : "";
            if (!record.HasAssist) return kind;
            return kind.Length == 0 ? "보조" : kind + " · 보조";
        }

        private void HandleChange()
        {
            bool hasResult = _session.Entries != 0;
            var shot = hasResult ? _session.Recent(0) : default;
            int range = shot.Face.Range;
            _latest.text = hasResult ? $"{shot.Points}점" : "–";
            _kind.text = hasResult ? Tags(shot) : "";
            _distance.text = hasResult ? $"표적 {range}m · 실제 {Decimal(shot.Distance)}m" : "";
            string mean = _session.Average.HasValue ? Decimal(_session.Average.Value) : "–";
            _summary.text = $"발사 {_session.Shots}     표적 기록 {_session.Entries}     합계 {_session.Total}     평균 {mean}";
            for (int i = 0; i < ScoreSession.ListCapacity; i++)
            {
                if (i >= _session.HistoryCount)
                {
                    for (int c = 0; c < 5; c++) _rows[i, c].text = "";
                    continue;
                }
                var entry = _session.Recent(i);
                _rows[i, 0].text = entry.Number.ToString("00");
                // Keep the digit height when the running index exceeds four digits.
                var number = _rows[i, 0];
                float scaleX = entry.Number < 10000 ? 1f :
                    Mathf.Min(1f, number.rectTransform.rect.width / Mathf.Max(1f, number.preferredWidth));
                number.rectTransform.localScale = new Vector3(scaleX, 1f, 1f);
                _rows[i, 1].text = $"{entry.Face.Range}m";
                _rows[i, 2].text = Decimal(entry.Distance) + "m";
                _rows[i, 3].text = $"{entry.Points}점";
                _rows[i, 4].text = Tags(entry);
            }
            _body.enabled = hasResult;
            for (int i = 0; i < _rings.Length; i++)
            {
                _rings[i].gameObject.SetActive(hasResult);
                _edges[i].gameObject.SetActive(hasResult);
                if (!hasResult) continue;
                float diameter = 2400f * shot.Face.RingWidth * (i + 1) / shot.Face.BodyDiameter;
                _rings[i].sizeDelta = _edges[i].sizeDelta = Vector2.one * diameter;
            }
            int count = hasResult ? _session.MarkCount(range) : 0;
            for (int i = 0; i < _marks.Length; i++)
            {
                _marks[i].gameObject.SetActive(i < count);
                if (i >= count) continue;
                var mark = _session.Mark(range, i);
                _marks[i].anchoredPosition = Plot + mark.BoardOffset * 1000f;
                _marks[i].sizeDelta = Vector2.one * (mark.MarkDiameter * 1000f);
            }
            _horizontal.gameObject.SetActive(hasResult);
            _vertical.gameObject.SetActive(hasResult);
            _outline.gameObject.SetActive(hasResult);
            _outline.sizeDelta = _marks[0].sizeDelta + Vector2.one * 6f;
            _outline.anchoredPosition = _vertical.anchoredPosition = _horizontal.anchoredPosition = _marks[0].anchoredPosition;
        }
    }
}

using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.UI;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.UI
{
    public sealed class WorldPanelTests
    {
        private GameObject _parent;
        private Font _font;

        [SetUp]
        public void SetUp()
        {
            _parent = new GameObject("Panel test");
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 42);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_parent);
            Object.Destroy(_font);
        }

        [Test]
        public void C1_VisibleScoringBandsAndMarksHaveRenderedGeometry()
        {
            var scores = new ScoreSession();
            var board = new RangeScoreboard(_parent.transform, _font, scores);
            var ticket = new ShotTicket();
            scores.Launch(ticket, Vector3.zero, false);
            Assert.IsTrue(scores.TryRecord(ticket, new TargetFace(20), Vector3.forward * 20, Vector2.zero, ImpactKind.Stuck));
            Canvas.ForceUpdateCanvases();
            int rendered = 0;
            foreach (var ring in _parent.GetComponentsInChildren<PanelRing>())
            {
                Assert.IsTrue(ring.TryGetComponent<CanvasRenderer>(out var renderer));
                if (renderer.GetMesh() is Mesh mesh && mesh.vertexCount > 0) rendered++;
            }
            // Ten bands with outlines, backing, hit, hit outline, reset track.
            Assert.That(rendered, Is.EqualTo(24));
            board.Detach();
        }

        [Test]
        public void C2_ScoreboardDigitHeightsAndLongestRowFitInWorldSpace()
        {
            var scores = new ScoreSession();
            var board = new RangeScoreboard(_parent.transform, _font, scores);
            var ticket = new ShotTicket();
            scores.Launch(ticket, Vector3.zero, true);
            Assert.IsTrue(scores.TryRecord(ticket, new TargetFace(50), Vector3.forward * 50.4f,
                Vector2.zero, ImpactKind.Dropped));
            Canvas.ForceUpdateCanvases();
            int numericLabels = 0;
            foreach (var label in _parent.GetComponentsInChildren<UnityEngine.UI.Text>())
            {
                if (label.text.Length == 0) continue;
                var rect = label.rectTransform;
                if (rect.anchoredPosition.y < 0) continue;
                Assert.LessOrEqual(label.preferredWidth, rect.rect.width + 1f, label.text);
                if (!char.IsDigit(label.text[0])) continue;
                numericLabels++;
                float minimumMeters = rect.anchoredPosition.y > 400 ? 0.16f : 0.05f;
                const string digits = "0123456789";
                _font.RequestCharactersInTexture(digits, label.fontSize, label.fontStyle);
                foreach (char digit in digits)
                {
                    Assert.IsTrue(_font.GetCharacterInfo(digit, out var glyph, label.fontSize, label.fontStyle));
                    Assert.GreaterOrEqual(glyph.glyphHeight * rect.lossyScale.y, minimumMeters, label.text);
                }
            }
            Assert.AreEqual(5, numericLabels);
            board.Detach();
        }

        [Test]
        public void C3_ResetRequiresOneContinuousHandAndDoesNotAcceptLateHits()
        {
            var scores = new ScoreSession();
            var board = new RangeScoreboard(_parent.transform, _font, scores);
            var ticket = new ShotTicket();
            scores.Launch(ticket, Vector3.zero, false);
            Assert.IsTrue(scores.TryRecord(ticket, new TargetFace(5), Vector3.forward * 5, Vector2.zero, ImpactKind.Stuck));
            var incoming = new ShotTicket();
            scores.Launch(incoming, Vector3.zero, true);
            Assert.IsTrue(board.Contains(board.ResetPosition));
            Assert.IsFalse(board.Contains(board.ResetPosition + Vector3.up));
            board.Touch(true, false, 0.75f);
            board.Touch(false, true, 0.75f);
            Assert.AreEqual(1, scores.Entries);
            board.Touch(false, true, 0.25f);
            Assert.AreEqual(0, scores.Shots);
            Assert.IsFalse(scores.TryRecord(incoming, new TargetFace(5), Vector3.forward * 5, Vector2.zero, ImpactKind.Stuck));
            scores.Launch(ticket, Vector3.zero, false);
            board.Touch(false, true, 1f);
            Assert.AreEqual(1, scores.Shots);
            board.Detach();
        }

        [Test]
        public void A9_PanelStaysFixedAndHeldTriggerDoesNotLeakOnReopening()
        {
            var preferences = new RangePreferences("BowMenuTest.");
            var menu = new SettingsPanel(_parent.transform, _font, null, preferences);
            Pose eye = new Pose(Vector3.up * 1.6f, Quaternion.identity);
            Pose hand = new Pose(eye.position + new Vector3(0.352f, 0.196f, 0), Quaternion.identity);
            void Tick(bool button, bool trigger) =>
                menu.Tick(eye, button, hand, hand, false, true, false, trigger);
            Tick(true, true);
            Assert.IsTrue(menu.IsOpen);
            foreach (var label in menu.Anchor.GetComponentsInChildren<UnityEngine.UI.Text>())
                if (label.text.Contains("불투명도"))
                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, label.text);
            var opening = menu.Anchor.position;
            Assert.Less(Vector3.Distance(new Vector3(0, 1.5f, 1.2f), opening), 0.0001f);
            eye.position += Vector3.right;
            Tick(false, true);
            Assert.AreEqual(opening, menu.Anchor.position);
            Assert.IsTrue(menu.IsOpen);
            Tick(false, false);
            Tick(false, true);
            Assert.IsFalse(menu.IsOpen);
            menu.Detach();
        }
    }
}

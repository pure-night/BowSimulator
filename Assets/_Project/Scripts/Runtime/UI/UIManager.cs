using System;
using BowSimulator.Gear;
using BowSimulator.Locomotion;
using BowSimulator.RangeArt;
using BowSimulator.Scoring;
using BowSimulator.Settings;
using BowSimulator.VR;
using BowSimulator.Weapons;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BowSimulator.UI
{
    internal sealed class UIManager : IUIManager
    {
        private const float DeniedSeconds = 0.6f;
        private readonly RangeVisual _range;
        private readonly LongbowVisual _bow;
        private readonly RangeTravel _travel;
        private readonly Transform _eyes;
        private readonly HandBridge _leftBridge;
        private readonly HandBridge _rightBridge;
        private readonly MarkerVisual _denied;
        private readonly MarkerVisual _padlock;
        private readonly RangeGear _gear;
        private readonly GameObject _root;
        private readonly Font _font;
        private readonly SettingsPanel _menu;
        private readonly RangeScoreboard _board;
        private readonly TeleportGuide _guide;
        private readonly Text _notice;
        private bool _isStopped;
        private bool _isDisposed;

        public event Action<RecallButton> OnRecallRequested;
        public bool IsOpen => !_isDisposed && _menu.IsOpen;
        public Transform MenuAnchor => _menu.Anchor;

        public UIManager(Transform parent, Transform eyes, RangeVisual range, LongbowVisual bow,
            RangeTravel travel, RangeGear gear, HandBridge left, HandBridge right,
            MarkerVisual denied, MarkerVisual padlock, Material overlay, float radius,
            ScoreSession score, RangePreferences preferences)
        {
            _range = range;
            _bow = bow;
            _travel = travel;
            _gear = gear;
            _eyes = eyes;
            _leftBridge = left;
            _rightBridge = right;
            _denied = denied;
            _padlock = padlock;
            _root = new GameObject("Range UI");
            _root.transform.SetParent(parent, false);
            try
            {
                left.SetViewer(eyes);
                right.SetViewer(eyes);
                denied.SetViewer(eyes);
                padlock.SetViewer(eyes);
                _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 42);
                _board = new RangeScoreboard(range.ScoreboardScreenAnchor, _font, score);
                _menu = new SettingsPanel(_root.transform, _font, overlay, preferences);
                _menu.OnRecall += HandleRecall;
                _guide = new TeleportGuide(_root.transform, eyes, overlay, radius);
                var notice = new WorldPanel("Rack status", _root.transform, _font, 300, 65, overlay);
                _notice = notice.Label("", 0, 0, 290, 28, WorldPanel.Paper);
                notice.Root.gameObject.SetActive(false);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void SetControllerOpacity(float opacity)
        {
            if (_isStopped) return;
            _leftBridge.SetOpacity(opacity);
            _rightBridge.SetOpacity(opacity);
        }

        private void HandleRecall(bool isBow) =>
            OnRecallRequested?.Invoke(isBow ? RecallButton.Bow : RecallButton.Quiver);

        public void Notify(string notice)
        {
            if (!_isStopped) _menu.Notify(notice);
        }

        public bool ConsumeMenuInput(in HandSample left, in HandSample right, Pose eyes,
            Pose leftAim, Pose rightAim, bool canPlay, out bool canRight)
        {
            if (_isStopped)
            {
                canRight = false;
                return true;
            }
            bool wasOpen = _menu.IsOpen;
            bool canLeft = canPlay && left.HasButtons && left.HasRotation && left.HasEstimate;
            canRight = canPlay && right.HasButtons && right.HasRotation && right.HasEstimate;
            _menu.Tick(eyes, canPlay && left.IsMenuPressed, leftAim, rightAim,
                canLeft, canRight, left.IsSelectPressed, right.IsSelectPressed);
            // 메뉴 조작의 통지에서 종료됐으면 이 프레임의 손 입력은 더 쓰지 않는다.
            if (_isStopped) canRight = false;
            return _isStopped || !canPlay || wasOpen || _menu.IsOpen;
        }

        private bool AtControl(Vector3 palm)
        {
            const float reach = 0.1f;
            var rack = _range.Rack;
            return _board.Contains(palm) ||
                (palm - rack.GetButtonPressPoint(RecallButton.Bow).position).sqrMagnitude <= reach * reach ||
                (palm - rack.GetButtonPressPoint(RecallButton.Quiver).position).sqrMagnitude <= reach * reach;
        }

        public void Present(in WeaponFrameOutput frame, float deltaTime)
        {
            if (_isStopped) return;
            _guide.Draw(_travel);
            var left = frame.LeftHand;
            var right = frame.RightHand;
            _leftBridge.Draw(in left, _menu.IsOpen || AtControl(left.VirtualPosition));
            _rightBridge.Draw(in right, _menu.IsOpen || AtControl(right.VirtualPosition));
            _board.Touch(!left.IsLocked && left.State == HandState.Empty && _board.Contains(left.VirtualPosition),
                !right.IsLocked && right.State == HandState.Empty && _board.Contains(right.VirtualPosition), deltaTime);
            _padlock.transform.position = _bow.LockMarkerAnchor.position;
            _padlock.SetVisible(frame.Weapon.IsSafetyLocked);
            _denied.transform.position = right.VirtualPosition + Vector3.up * 0.13f;
            if (frame.Events.HasTeleportRejected) _denied.ShowFor(DeniedSeconds);
            var notice = _notice.transform.parent;
            bool hasNotice = _gear.RackNoticeRemainingSeconds > 0 && _gear.RackNoticeText.Length > 0;
            if (hasNotice != notice.gameObject.activeSelf) notice.gameObject.SetActive(hasNotice);
            if (hasNotice)
            {
                notice.SetPositionAndRotation(_gear.RackNoticeAnchorPosition, _eyes.rotation);
                _notice.text = _gear.RackNoticeText;
            }
        }

        /// <summary>종료가 시작되면 설정 패널의 구독과 화면 진행만 먼저 막습니다. 실물 해제는 Dispose가 맡습니다.</summary>
        internal void StopForShutdown()
        {
            if (_isStopped) return;
            _isStopped = true;
            // 생성 도중 실패한 해제에서는 메뉴가 아직 없을 수 있다.
            if (_menu == null) return;
            _menu.OnRecall -= HandleRecall;
            _menu.Detach();
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            StopForShutdown();
            OnRecallRequested = null;
            _board?.Detach();
            _guide?.Release();
            _leftBridge.SetViewer(null);
            _rightBridge.SetViewer(null);
            if (_denied) _denied.SetViewer(null);
            if (_padlock) _padlock.SetViewer(null);
            if (_board != null && _board.Root)
            {
                _board.Root.gameObject.SetActive(false);
                Object.Destroy(_board.Root.gameObject);
            }
            if (_root)
            {
                _root.SetActive(false);
                Object.Destroy(_root);
            }
            if (_font) Object.Destroy(_font);
        }
    }
}

using System;
using BowSimulator.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace BowSimulator.UI
{
    public sealed class SettingsPanel
    {
        private const int RecallBow = 22;
        private const int RecallQuiver = 23;
        private const int ClosePanel = 24;
        private const int GuideToggle = 25;
        private readonly Text _guideState;
        private static readonly string[] Names =
        {
            "왼손 그립", "오른손 그립", "이동 방식", "회전 방식", "최대 당김", "진동",
            "조준점", "전체 궤적", "예상 착탄점", "몸 불투명도", "기기 불투명도"
        };
        private static readonly RangeOption[] Order =
        {
            RangeOption.LeftGrip, RangeOption.RightGrip, RangeOption.MoveMode, RangeOption.TurnMode,
            RangeOption.DrawCentimeters, RangeOption.Haptics, RangeOption.Reticle, RangeOption.Trajectory,
            RangeOption.Impact, RangeOption.BodyOpacity, RangeOption.ControllerOpacity
        };
        private static readonly string[] Movement = { "스틱 이동", "텔레포트", "병행" };
        private static readonly string[] Vibration = { "끔", "약", "중간", "강", "최대" };
        private readonly RangePreferences _preferences;
        private readonly WorldPanel _panel;
        private readonly Text[] _values = new Text[11];
        private readonly Image[] _buttons = new Image[26];
        private readonly Text _notice;
        private readonly LineRenderer[] _lasers = new LineRenderer[2];
        private readonly bool[] _isPressed = new bool[2];
        private bool _isMenuDown;
        private bool _isDetached;
        private float _until;
        public bool IsOpen => _panel.Root.gameObject.activeSelf;
        public Transform Anchor => _panel.Root;
        public event Action<bool> OnRecall;

        public SettingsPanel(Transform parent, Font font, Material overlay, RangePreferences preferences)
        {
            _preferences = preferences;
            _panel = new WorldPanel("Settings", parent, font, 900, 700, overlay);
            _panel.Label("사격장 설정", -210, 296, 412, 41, WorldPanel.Paper, TextAnchor.MiddleLeft, true);
            Button(ClosePanel, "닫기", 352, 296, 134);
            _panel.Box(0, 251, 840, 2, WorldPanel.Mint);
            _panel.Box(0, 16, 2, 413, WorldPanel.Field);
            for (int i = 0; i < Order.Length; i++)
            {
                int x = i < 6 ? -427 : 10;
                int y = 204 - (i % 6) * 73;
                _panel.Label(Names[i], x + 77, y, 138, 20, WorldPanel.Paper, TextAnchor.MiddleLeft);
                _values[i] = _panel.Label("", x + 285, y, 153, 23, WorldPanel.Mint);
                Button(2 * i, "−", x + 179, y, 54);
                Button(2 * i + 1, "+", x + 391, y, 54);
                HandleChange(Order[i]);
            }
            _buttons[GuideToggle] = _panel.Box(222, -161, 396, 56, WorldPanel.Field);
            _guideState = _panel.Label("", 222, -161, 375, 23, WorldPanel.Mint);
            RefreshGuide();
            _notice = _panel.Label("", 90, 296, 340, 22, WorldPanel.Gold);
            _panel.Box(0, -211, 840, 2, WorldPanel.Field);
            Button(RecallBow, "활 부르기", -219, -276, 397);
            Button(RecallQuiver, "화살통 부르기", 219, -276, 397);
            for (int i = 0; i < 2; i++)
            {
                var line = new GameObject("Ray").AddComponent<LineRenderer>();
                line.transform.SetParent(_panel.Root, false);
                line.useWorldSpace = true;
                line.sharedMaterial = overlay;
                line.positionCount = 2;
                line.sortingOrder = 101;
                line.startWidth = 0.002f;
                line.endWidth = 0.004f;
                line.startColor = line.endColor = i == 0 ? WorldPanel.Mint : WorldPanel.Gold;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                _lasers[i] = line;
            }
            _preferences.OnChanged += HandleChange;
            _panel.Root.gameObject.SetActive(false);
        }

        private void Button(int id, string text, int x, int y, int width)
        {
            _buttons[id] = _panel.Box(x, y, width, width > 150 ? 80 : 56, WorldPanel.Field);
            _panel.Label(text, x, y, width, 28, WorldPanel.Paper, TextAnchor.MiddleCenter, true);
        }

        private void HandleChange(RangeOption option)
        {
            if (_isDetached) return;
            int value = _preferences[option];
            _values[Array.IndexOf(Order, option)].text = option switch
            {
                RangeOption.LeftGrip or RangeOption.RightGrip => value == 0 ? "홀딩" : "토글",
                RangeOption.MoveMode => Movement[value],
                RangeOption.TurnMode => value == 0 ? "끊어 돌기" : "부드럽게 돌기",
                RangeOption.DrawCentimeters => value + " cm",
                RangeOption.Haptics => Vibration[value / 25],
                RangeOption.BodyOpacity or RangeOption.ControllerOpacity => value + "%",
                _ => value == 0 ? "끄기" : "켜기"
            };
        }

        private void RefreshGuide() =>
            _guideState.text = _preferences.ShowShortGuide ? "초반 조준선   켜짐" : "초반 조준선   꺼짐";

        public void Notify(string text)
        {
            if (_isDetached) return;
            _notice.text = text;
            _until = Time.unscaledTime + 1f;
        }

        public void Detach()
        {
            _isDetached = true;
            _preferences.OnChanged -= HandleChange;
        }

        public void Tick(Pose eye, bool menu, Pose left, Pose right, bool leftValid, bool rightValid,
            bool leftSelect, bool rightSelect)
        {
            if (_isDetached) return;
            bool toggle = menu && !_isMenuDown;
            _isMenuDown = menu;
            bool wasOpen = IsOpen;
            if (toggle)
            {
                if (!wasOpen)
                {
                    Vector3 front = eye.forward;
                    _panel.Root.SetPositionAndRotation(eye.position + front * 1.2f - Vector3.up * 0.1f,
                        Quaternion.LookRotation(front, Vector3.up));
                }
                _panel.Root.gameObject.SetActive(!wasOpen);
            }
            if (IsOpen)
            {
                if (_notice.text.Length > 0 && Time.unscaledTime >= _until) _notice.text = "";
                int first = Pointer(0, left, leftValid);
                int second = Pointer(1, right, rightValid);
                for (int i = 0; i < _buttons.Length; i++)
                    _buttons[i].color = i == first || i == second ? new Color32(40, 117, 107, 255) : WorldPanel.Field;
                if (wasOpen)
                {
                    int action = leftSelect && !_isPressed[0] && first >= 0 ? first :
                        rightSelect && !_isPressed[1] ? second : -1;
                    if (action == ClosePanel) _panel.Root.gameObject.SetActive(false);
                    else if (action == GuideToggle)
                {
                    _preferences.SetShortGuide(!_preferences.ShowShortGuide);
                    RefreshGuide();
                }
                else if (action >= RecallBow) OnRecall?.Invoke(action == RecallBow);
                    else if (action >= 0) _preferences.Adjust(Order[action / 2], action % 2 == 0 ? -1 : 1);
                }
            }
            // 조작의 콜백에서 종료됐으면 진행 중이던 Tick도 더 쓰지 않는다.
            if (_isDetached) return;
            _isPressed[0] = !leftValid || leftSelect;
            _isPressed[1] = !rightValid || rightSelect;
        }

        private int Pointer(int index, Pose pose, bool valid)
        {
            LineRenderer ray = _lasers[index];
            ray.enabled = valid;
            if (!valid) return -1;
            var plane = new Plane(_panel.Root.forward, _panel.Root.position);
            var aim = new Ray(pose.position, pose.forward);
            bool hit = plane.Raycast(aim, out float distance);
            var point = aim.GetPoint(hit ? distance : 1.2f);
            ray.SetPosition(0, pose.position);
            ray.SetPosition(1, point);
            if (!hit) return -1;
            Vector2 local = _panel.Root.InverseTransformPoint(point);
            for (int i = 0; i < _buttons.Length; i++)
            {
                RectTransform area = _buttons[i].rectTransform;
                if (area.rect.Contains(local - area.anchoredPosition)) return i;
            }
            return -1;
        }
    }
}

using System;
using System.Globalization;
using UnityEngine;

namespace BowSimulator.Settings
{
    public sealed class RangePreferences
    {
        private static readonly (string key, int minimum, int maximum, int step, int initial, int scale)[] Options =
        {
            ("grip.left", 0, 1, 1, 0, 1),
            ("grip.right", 0, 1, 1, 0, 1),
            ("move.mode", 0, 2, 1, 2, 1),
            ("turn.mode", 0, 1, 1, 0, 1),
            ("draw.maxCm", 45, 70, 1, 55, 1),
            ("assist.reticle", 0, 1, 1, 0, 1),
            ("assist.trajectory", 0, 1, 1, 0, 1),
            ("assist.impact", 0, 1, 1, 0, 1),
            ("haptic.level", 0, 100, 25, 50, 100),
            ("opacity.body", 10, 60, 5, 25, 100),
            ("opacity.controller", 20, 80, 5, 45, 100)
        };

        private readonly int[] _values = new int[Options.Length];
        private readonly string _prefix;
        private double _saveAt = double.PositiveInfinity;
        public event Action<RangeOption> OnChanged;
        public int this[RangeOption option] => _values[(int)option];
        public float HapticGain => this[RangeOption.Haptics] * 0.01f;
        // Visual guide only. Keep the eleven indexed settings and scored assist mask stable.
        public const string GuideKey = "guide.shortLine";
        public bool ShowShortGuide { get; private set; } = true;

        public void SetShortGuide(bool enabled)
        {
            if (ShowShortGuide == enabled) return;
            ShowShortGuide = enabled;
            if (_prefix == null) return;
            PlayerPrefs.SetString(_prefix + GuideKey, enabled ? "1" : "0");
            _saveAt = Math.Min(_saveAt, Time.realtimeSinceStartupAsDouble + 0.75);
        }

        public bool HasAssist => this[RangeOption.Reticle] + this[RangeOption.Trajectory] + this[RangeOption.Impact] > 0;
        public static int Count => Options.Length;
        public static string Key(RangeOption option) => Options[(int)option].key;

        public RangePreferences(string prefix = "")
        {
            _prefix = prefix;
            ShowShortGuide = prefix == null || PlayerPrefs.GetString(prefix + GuideKey, "1") != "0";
            for (int i = 0; i < Options.Length; i++)
            {
                var rule = Options[i];
                _values[i] = rule.initial;
                if (prefix == null) continue;
                string saved = PlayerPrefs.GetString(prefix + rule.key, "");
                if (!decimal.TryParse(saved, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n)
                    || n < 0 || n > rule.maximum) continue;
                decimal scaled = n * rule.scale;
                if (scaled == decimal.Truncate(scaled) && IsValid(i, (int)scaled))
                    _values[i] = (int)scaled;
            }
        }

        public bool Set(RangeOption option, int value)
        {
            int i = (int)option;
            if (!IsValid(i, value)) return false;
            if (_values[i] == value) return true;
            _values[i] = value;
            var rule = Options[i];
            if (_prefix != null)
            {
                PlayerPrefs.SetString(_prefix + rule.key,
                    ((decimal)value / rule.scale).ToString(CultureInfo.InvariantCulture));
                _saveAt = Math.Min(_saveAt, Time.realtimeSinceStartupAsDouble + 0.75);
            }
            InvokeChanged(option);
            return true;
        }

        /// <summary>
        /// 통지 도중 해제된 구독자는 건너뛴다(§7.3). 설정은 게임보다 오래 사는 외부 소유일 수 있으므로
        /// 앞 구독자가 게임을 종료해도 남아 있는 무관한 구독자에게는 끝까지 통지한다.
        /// </summary>
        private void InvokeChanged(RangeOption option)
        {
            Action<RangeOption> atStart = OnChanged;
            if (atStart == null) return;
            foreach (Delegate target in atStart.GetInvocationList())
            {
                Action<RangeOption> current = OnChanged;
                if (current == null) return;
                if (!ReferenceEquals(current, atStart) && Array.IndexOf(current.GetInvocationList(), target) < 0)
                    continue;
                ((Action<RangeOption>)target).Invoke(option);
            }
        }

        public void Adjust(RangeOption option, int direction)
        {
            var rule = Options[(int)option];
            Set(option, this[option] + Math.Sign(direction) * rule.step);
        }

        public void SaveIfDue()
        {
            if (Time.realtimeSinceStartupAsDouble >= _saveAt) Save();
        }

        public void Save()
        {
            if (double.IsPositiveInfinity(_saveAt)) return;
            PlayerPrefs.Save();
            _saveAt = double.PositiveInfinity;
        }

        private static bool IsValid(int index, int value)
        {
            var rule = Options[index];
            return value >= rule.minimum && value <= rule.maximum && (value - rule.minimum) % rule.step == 0;
        }
    }
}

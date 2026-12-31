using System.Collections.Generic;
using BowSimulator.Settings;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>접두사가 없는 실제 사용자 설정 12개를 읽기만 해서 시험 전후가 같은지 확인합니다.</summary>
    internal sealed class UserSettingsSnapshot
    {
        private const string Missing = "<없음>";
        private readonly Dictionary<string, string> _values = Read();

        internal static IEnumerable<string> Keys()
        {
            for (int i = 0; i < RangePreferences.Count; i++) yield return RangePreferences.Key((RangeOption)i);
            yield return RangePreferences.GuideKey;
        }

        internal void AssertUnchanged() => CollectionAssert.AreEquivalent(_values, Read(), "실제 사용자 설정이 바뀌었습니다.");

        private static Dictionary<string, string> Read()
        {
            var values = new Dictionary<string, string>();
            foreach (string key in Keys())
                values[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key, Missing) : Missing;
            return values;
        }
    }
}

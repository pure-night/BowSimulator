using System.Collections.Generic;
using BowSimulator.RangeArt;
using BowSimulator.Tests.PlayMode.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BowSimulator.Tests.PlayMode.Unit1Scope
{
    /// <summary>
    /// 한 순간의 씬 표시 상태(위치·회전·활성·글자·선·컨트롤러 불투명도)를 적어 두고 같은 프레임 안에서 다시 비교합니다.
    /// 종료가 반환한 뒤 남은 호출 경로가 해제된 화면에 쓴 값을 찾는 읽기 전용 관찰 도구입니다.
    /// </summary>
    internal sealed class PresentationSnapshot
    {
        private readonly List<Transform> _transforms = new List<Transform>();
        private readonly List<(Vector3 position, Quaternion rotation, bool isActive)> _states =
            new List<(Vector3 position, Quaternion rotation, bool isActive)>();
        private readonly List<Text> _texts = new List<Text>();
        private readonly List<string> _contents = new List<string>();
        private readonly List<LineRenderer> _lines = new List<LineRenderer>();
        private readonly List<bool> _lineStates = new List<bool>();
        private readonly List<GhostControllerVisual> _ghosts = new List<GhostControllerVisual>();
        private readonly List<float> _opacities = new List<float>();

        internal int TransformCount => _transforms.Count;
        internal int TextCount => _texts.Count;

        internal PresentationSnapshot(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                _transforms.AddRange(root.GetComponentsInChildren<Transform>(true));
                _texts.AddRange(root.GetComponentsInChildren<Text>(true));
                _lines.AddRange(root.GetComponentsInChildren<LineRenderer>(true));
                _ghosts.AddRange(root.GetComponentsInChildren<GhostControllerVisual>(true));
            }
            foreach (var item in _transforms) _states.Add(StateOf(item));
            foreach (var text in _texts) _contents.Add(text.text);
            foreach (var line in _lines) _lineStates.Add(line.enabled);
            foreach (var ghost in _ghosts) _opacities.Add(OpacityOf(ghost));
        }

        /// <summary>적어 둔 뒤 달라진 항목입니다. 같은 프레임의 지연 파괴 대상은 아직 살아 있습니다.</summary>
        internal List<string> FindChanges()
        {
            var changes = new List<string>();
            for (int i = 0; i < _transforms.Count; i++)
            {
                if (!_transforms[i]) changes.Add("파괴된 Transform #" + i);
                else if (!StateOf(_transforms[i]).Equals(_states[i])) changes.Add("표시 " + _transforms[i].name);
            }
            for (int i = 0; i < _texts.Count; i++)
                if (_texts[i] && _texts[i].text != _contents[i])
                    changes.Add($"글자 {_contents[i]} → {_texts[i].text}");
            for (int i = 0; i < _lines.Count; i++)
                if (_lines[i] && _lines[i].enabled != _lineStates[i]) changes.Add("선 " + _lines[i].name);
            for (int i = 0; i < _ghosts.Count; i++)
                if (_ghosts[i] && OpacityOf(_ghosts[i]) != _opacities[i])
                    changes.Add($"불투명도 {_opacities[i]} → {OpacityOf(_ghosts[i])}");
            return changes;
        }

        private static (Vector3 position, Quaternion rotation, bool isActive) StateOf(Transform item) =>
            (item.position, item.rotation, item.gameObject.activeSelf);

        private static float OpacityOf(GhostControllerVisual ghost) => FlowProbe.Read<Color>(ghost, "_color").a;
    }
}

using System;
using BowSimulator.Projectiles;
using BowSimulator.RangeArt;
using BowSimulator.VR;
using UnityEngine;

namespace BowSimulator.Core
{
    public sealed class RangePrefabCatalog : ScriptableObject
    {
        [SerializeField] private RangeVisual _range;
        [SerializeField] private Light _lateMorning;
        [SerializeField] private RangeRigTemplate _rig;
        [SerializeField] private HologramBodyVisual _body;
        [SerializeField] private GloveVisual _leftGlove;
        [SerializeField] private GloveVisual _rightGlove;
        [SerializeField] private GhostControllerVisual _leftGhost;
        [SerializeField] private GhostControllerVisual _rightGhost;
        [SerializeField] private LongbowVisual _bow;
        [SerializeField] private QuiverVisual _quiver;
        [SerializeField] private RangeArrowTemplate _arrow;
        [SerializeField] private ImpactEffectVisual _impact;
        [SerializeField] private MarkerVisual _returnRing;
        [SerializeField] private MarkerVisual _dropWarning;
        [SerializeField] private MarkerVisual _teleportDenied;
        [SerializeField] private MarkerVisual _lockMarker;

        public RangeVisual Range => _range;
        public Light LateMorning => _lateMorning;
        public RangeRigTemplate Rig => _rig;
        public HologramBodyVisual Body => _body;
        public GloveVisual LeftGlove => _leftGlove;
        public GloveVisual RightGlove => _rightGlove;
        public GhostControllerVisual LeftGhost => _leftGhost;
        public GhostControllerVisual RightGhost => _rightGhost;
        public LongbowVisual Bow => _bow;
        public QuiverVisual Quiver => _quiver;
        public RangeArrowTemplate Arrow => _arrow;
        public ImpactEffectVisual Impact => _impact;
        public MarkerVisual ReturnRing => _returnRing;
        public MarkerVisual DropWarning => _dropWarning;
        public MarkerVisual TeleportDenied => _teleportDenied;
        public MarkerVisual LockMarker => _lockMarker;

        public void Validate()
        {
            if (!_range) throw new InvalidOperationException(nameof(Range));
            if (!_lateMorning) throw new InvalidOperationException(nameof(LateMorning));
            if (!_rig) throw new InvalidOperationException(nameof(Rig));
            if (!_body) throw new InvalidOperationException(nameof(Body));
            if (!_leftGlove) throw new InvalidOperationException(nameof(LeftGlove));
            if (!_rightGlove) throw new InvalidOperationException(nameof(RightGlove));
            if (!_leftGhost) throw new InvalidOperationException(nameof(LeftGhost));
            if (!_rightGhost) throw new InvalidOperationException(nameof(RightGhost));
            if (!_bow) throw new InvalidOperationException(nameof(Bow));
            if (!_quiver) throw new InvalidOperationException(nameof(Quiver));
            if (!_arrow) throw new InvalidOperationException(nameof(Arrow));
            if (!_impact) throw new InvalidOperationException(nameof(Impact));
            if (!_returnRing) throw new InvalidOperationException(nameof(ReturnRing));
            if (!_dropWarning) throw new InvalidOperationException(nameof(DropWarning));
            if (!_teleportDenied) throw new InvalidOperationException(nameof(TeleportDenied));
            if (!_lockMarker) throw new InvalidOperationException(nameof(LockMarker));

            if (!_leftGlove.IsLeft || _rightGlove.IsLeft)
                throw new InvalidOperationException("LeftGlove / RightGlove");

            // 방향·종류 필드가 없는 원본은 제작 시 결정한 자산 이름으로 구분한다.
            RequireName(_leftGhost, "GhostControllerLeft");
            RequireName(_rightGhost, "GhostControllerRight");
            RequireName(_returnRing, nameof(ReturnRing));
            RequireName(_dropWarning, nameof(DropWarning));
            RequireName(_teleportDenied, nameof(TeleportDenied));
            RequireName(_lockMarker, nameof(LockMarker));
            if (_lateMorning.type != LightType.Directional)
                throw new InvalidOperationException(nameof(LateMorning));

            ValidateMap(_range);
            _rig.Validate();
            _arrow.Validate();
        }

        private static void RequireName(Component source, string expected)
        {
            if (source.name != expected) throw new InvalidOperationException(expected);
        }

        public static void ValidateMap(RangeVisual map)
        {
            if (!map || !map.Rack || !map.Rack.transform.IsChildOf(map.transform))
                throw new InvalidOperationException("Range.Rack");

            RequireAnchor(map, map.StartPoint, nameof(map.StartPoint));
            RequireAnchor(map, map.PerformancePoint, nameof(map.PerformancePoint));
            RequireAnchor(map, map.ScoreboardScreenAnchor, nameof(map.ScoreboardScreenAnchor));
            RequireAnchor(map, map.Rack.BowSocket, nameof(map.Rack.BowSocket));
            RequireAnchor(map, map.Rack.QuiverSocket, nameof(map.Rack.QuiverSocket));
            RequireAnchor(map, map.Rack.GetButtonPressPoint(RecallButton.Bow), "BowButton");
            RequireAnchor(map, map.Rack.GetButtonPressPoint(RecallButton.Quiver), "QuiverButton");
            if (map.TargetCount != RangeLayout.Targets.Count)
                throw new InvalidOperationException(nameof(map.TargetCount));

            for (int i = 0; i < map.TargetCount; i++)
            {
                Transform face = map.GetTargetFace(i);
                RequireAnchor(map, face, "TargetFace");
                for (int j = 0; j < i; j++)
                    if (map.GetTargetFace(j) == face) throw new InvalidOperationException("Duplicate TargetFace");
            }
        }

        private static void RequireAnchor(RangeVisual map, Transform anchor, string slot)
        {
            if (!anchor || !anchor.IsChildOf(map.transform)) throw new InvalidOperationException(slot);
        }
    }
}

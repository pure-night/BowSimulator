using UnityEngine;

namespace BowSimulator.RangeArt.Generation
{
    /// <summary>숲속 개인 사격장 전체의 설계입니다. 월드 원점에 회전 없이 놓습니다.</summary>
    public static class RangeModel
    {
        public const string StartPointName = "StartPoint";
        public const string PerformancePointName = "PerformancePoint";
        public const string RackName = "Rack";

        public static ArtNode Build()
        {
            ArtNode range = new ArtNode("Range") { IsStatic = true };
            AddPoint(range, StartPointName, RangeLayout.StartPosition);
            AddPoint(range, PerformancePointName, RangeLayout.PerformancePosition);
            for (int i = 0; i < RangeLayout.Targets.Count; i++)
            {
                // 과녁 앞면의 바깥 방향이 +Z가 되도록 반 바퀴 돌립니다.
                ArtNode face = AddPoint(range, GetFaceName(i), RangeLayout.Targets[i].FaceCenter);
                face.Rotation = new Quaternion(0f, 1f, 0f, 0f);
            }

            range.Children.Add(TerrainModel.BuildGround());
            for (int i = 0; i < TerrainModel.BermCount; i++)
            {
                range.Children.Add(TerrainModel.BuildBerm(i));
            }

            for (int i = 0; i < RangeLayout.Targets.Count; i++)
            {
                range.Children.Add(TargetModel.Build(i));
            }

            range.Children.Add(PropModel.BuildRock());
            range.Children.Add(PropModel.BuildThinBoard());
            range.Children.Add(PropModel.BuildWoodBox());
            range.Children.Add(ScoreboardModel.Build());
            ArtNode rack = RackModel.Build();
            rack.Position = RangeLayout.RackPosition;
            range.Children.Add(rack);
            range.Children.Add(TerrainModel.BuildFence());
            range.Children.Add(TerrainModel.BuildTufts());
            range.Children.Add(ForestModel.Build());
            return range;
        }

        public static string GetFaceName(int targetIndex)
        {
            return "TargetFace" + RangeLayout.Targets[targetIndex].DistanceMeters + "m";
        }

        private static ArtNode AddPoint(ArtNode range, string name, Vector3 position)
        {
            ArtNode point = range.AddChild(name, position);
            point.IsStatic = false;
            return point;
        }
    }
}

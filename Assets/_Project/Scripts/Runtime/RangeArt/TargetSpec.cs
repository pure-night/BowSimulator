using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>표적 하나의 위치와 과녁 규격입니다. 단위는 m입니다.</summary>
    public readonly struct TargetSpec
    {
        public TargetSpec(int distanceMeters, float x, float faceDiameter, float bodyDiameter)
        {
            DistanceMeters = distanceMeters;
            FaceCenter = new Vector3(x, RangeLayout.TargetCenterHeight, distanceMeters);
            FaceDiameter = faceDiameter;
            BodyDiameter = bodyDiameter;
        }

        /// <summary>표적 거리입니다. 앞면이 정확히 이 Z에 있습니다.</summary>
        public int DistanceMeters { get; }

        /// <summary>과녁 중심이자 앞면 중심입니다.</summary>
        public Vector3 FaceCenter { get; }

        public float FaceDiameter { get; }

        public float BodyDiameter { get; }

        public float RingWidth => FaceDiameter * 0.05f;

        /// <summary>n점 고리의 바깥 반지름입니다.</summary>
        public float GetRingRadius(int score)
        {
            return (11 - score) * RingWidth;
        }
    }
}

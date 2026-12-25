using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>표시가 바라볼 머리(카메라)입니다. 장면 시작 때 한 번 지정합니다.</summary>
    public static class ArtViewer
    {
        private static Transform _current;

        /// <summary>지정하지 않았으면 메인 카메라를 한 번 찾아 기억합니다.</summary>
        public static Transform Current
        {
            get
            {
                if (_current == null && Camera.main != null)
                {
                    _current = Camera.main.transform;
                }

                return _current;
            }
        }

        public static void Set(Transform viewer)
        {
            _current = viewer;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _current = null;
        }
    }
}

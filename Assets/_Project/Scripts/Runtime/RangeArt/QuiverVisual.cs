using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>
    /// 화살통 외형입니다. 원점은 통의 중심, +Y가 입구, +Z가 몸통의 앞쪽입니다.
    /// 가슴 끈과 버클은 등에 걸렸을 때만 보입니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QuiverVisual : MonoBehaviour
    {
        public const float LengthMeters = 0.60f;
        public const float DiameterMeters = 0.14f;

        /// <summary>등에 걸 때 머리 중심에서 화살통 원점까지의 거리입니다. 방향은 몸통 방향을 씁니다.</summary>
        public static readonly Vector3 BackOffsetFromHead = new Vector3(0f, -0.38f, -0.24f);

        [Header("부착 지점")]
        [SerializeField] private Transform _mouth;
        [SerializeField] private Transform _bodyGrip;
        [SerializeField] private Transform _buckle;

        [Header("모양")]
        [SerializeField] private Renderer _harness;
        [SerializeField] private MarkerVisual _bodyDetachRing;
        [SerializeField] private MarkerVisual _buckleDetachRing;
        [SerializeField] private GameObject _collisionRoot;

        private QuiverMount _mount = QuiverMount.Free;

        /// <summary>입구 테두리의 중심입니다. 허리에 걸 때 이 점을 자리 중심에 맞춥니다.</summary>
        public Transform Mouth => _mouth;

        /// <summary>색이 다른 가죽 손잡이 띠의 중심입니다.</summary>
        public Transform BodyGrip => _bodyGrip;

        public Transform Buckle => _buckle;

        /// <summary>몸에서 떼어 놓았을 때 쓸 단순 충돌체입니다. 기본은 꺼져 있습니다.</summary>
        public GameObject CollisionRoot => _collisionRoot;

        public QuiverMount Mount => _mount;

        internal void SetViewer(Transform viewer)
        {
            if (_bodyDetachRing) _bodyDetachRing.SetViewer(viewer);
            if (_buckleDetachRing) _buckleDetachRing.SetViewer(viewer);
        }

        public void Configure(
            Transform mouth, Transform bodyGrip, Transform buckle, Renderer harness,
            MarkerVisual bodyDetachRing, MarkerVisual buckleDetachRing, GameObject collisionRoot)
        {
            _mouth = mouth;
            _bodyGrip = bodyGrip;
            _buckle = buckle;
            _harness = harness;
            _bodyDetachRing = bodyDetachRing;
            _buckleDetachRing = buckleDetachRing;
            _collisionRoot = collisionRoot;
        }

        public void SetMount(QuiverMount mount)
        {
            _mount = mount;
            _harness.enabled = mount == QuiverMount.Back;
            if (mount != QuiverMount.Back)
            {
                SetDetachHint(false, false);
            }
        }

        /// <summary>빈손이 범위 안에 있고 벗을 수 있을 때만 해당 고리를 켭니다.</summary>
        public void SetDetachHint(bool isBuckleReady, bool isBodyReady)
        {
            bool isOnBack = _mount == QuiverMount.Back;
            SetRing(_buckleDetachRing, isBuckleReady && isOnBack);
            SetRing(_bodyDetachRing, isBodyReady && isOnBack);
        }

        private void Awake()
        {
            SetMount(_mount);
        }

        private static void SetRing(MarkerVisual ring, bool isVisible)
        {
            if (ring.IsVisible != isVisible)
            {
                ring.SetVisible(isVisible);
            }
        }
    }
}

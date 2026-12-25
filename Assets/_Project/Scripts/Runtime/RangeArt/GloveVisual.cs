using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>
    /// 장갑 한 짝입니다. 원점은 막대를 쥐었을 때 손안의 중심, +Y가 엄지 쪽, +Z가 손끝 쪽입니다.
    /// 활을 쥐면 장갑의 원점과 방향을 장궁 원점과 그대로 맞춥니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GloveVisual : MonoBehaviour
    {
        public const int PoseCount = 6;

        [SerializeField] private SkinnedMeshRenderer _renderer;
        [SerializeField] private Transform _palm;
        [SerializeField] private Transform _gripPoint;
        [SerializeField] private Transform _arrowPinchPoint;
        [SerializeField] private Transform _stringPoint;
        [SerializeField] private bool _isLeft;
        [SerializeField, Min(0.001f)] private float _changeSeconds = 0.08f;

        private readonly float[] _weights = new float[PoseCount];
        private HandPose _pose = HandPose.Open;
        private bool _isChanging;

        public bool IsLeft => _isLeft;
        public HandPose Pose => _pose;

        /// <summary>손바닥 기준점입니다.</summary>
        public Transform Palm => _palm;

        /// <summary>활 그립이나 화살통 끈이 놓이는 손안의 중심입니다.</summary>
        public Transform GripPoint => _gripPoint;

        /// <summary>화살 집기에서 엄지와 검지가 만나는 점입니다.</summary>
        public Transform ArrowPinchPoint => _arrowPinchPoint;

        /// <summary>시위 당김에서 시위와 오늬가 놓이는 점입니다. 검지와 중지 사이입니다.</summary>
        public Transform StringPoint => _stringPoint;

        public void Configure(
            SkinnedMeshRenderer gloveRenderer, Transform palm, Transform gripPoint,
            Transform arrowPinchPoint, Transform stringPoint, bool isLeft)
        {
            _renderer = gloveRenderer;
            _palm = palm;
            _gripPoint = gripPoint;
            _arrowPinchPoint = arrowPinchPoint;
            _stringPoint = stringPoint;
            _isLeft = isLeft;
        }

        /// <summary>손 모양을 0.08초에 걸쳐 바꿉니다. 입력 처리와는 무관합니다.</summary>
        public void SetPose(HandPose pose)
        {
            _isChanging |= _pose != pose;
            _pose = pose;
        }

        /// <summary>손 모양을 바로 바꿉니다.</summary>
        public void SetPoseImmediate(HandPose pose)
        {
            _pose = pose;
            _isChanging = true;
            Advance(1f);
        }

        private void OnDisable()
        {
            if (_isChanging)
            {
                Advance(1f);
            }
        }

        private void LateUpdate()
        {
            if (_isChanging)
            {
                Advance(Time.deltaTime / _changeSeconds);
            }
        }

        // 펴기(0)는 기본 메시라 블렌드셰이프가 없습니다.
        private void Advance(float step)
        {
            bool isMoving = false;
            for (int i = 1; i < PoseCount; i++)
            {
                float target = i == (int)_pose ? 1f : 0f;
                float weight = Mathf.MoveTowards(_weights[i], target, step);
                isMoving |= weight != target;
                if (weight != _weights[i])
                {
                    _weights[i] = weight;
                    _renderer.SetBlendShapeWeight(i - 1, weight * 100f);
                }
            }

            _isChanging = isMoving;
        }
    }
}

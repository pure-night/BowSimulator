using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>
    /// 반투명 몸통과 다리, 불투명 벨트입니다. 원점은 몸통 축 바로 아래의 바닥, +Z가 몸통 앞입니다.
    /// 몸통 방향의 추정은 이동 코드가 하고, 이 컴포넌트는 받은 자세를 그립니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HologramBodyVisual : MonoBehaviour
    {
        private readonly ArtTint _tint = new ArtTint();
        public const float ModelEyeHeight = 1.60f;
        public const float BeltHeightRatio = 0.67f;
        public const float AxisBehindHead = 0.05f;
        public const float MinOpacity = 0.10f;
        public const float MaxOpacity = 0.60f;

        [SerializeField] private Transform _model;
        [SerializeField] private Renderer _hologram;
        [SerializeField] private Color _color = new Color(0.749f, 0.937f, 1f, 0.25f);

        public void Configure(Transform model, Renderer hologram, Color color)
        {
            _model = model;
            _hologram = hologram;
            _color = color;
        }

        /// <summary>
        /// 머리 중심과 몸통 방향(도), 바닥 높이, 현재 눈높이(m)를 받아 몸통을 놓습니다.
        /// 눈높이가 낮아지면 몸통도 같은 비율로 낮아집니다.
        /// </summary>
        public void SetPose(Vector3 headCenter, float bodyYawDegrees, float floorY, float eyeHeight)
        {
            Quaternion rotation = Quaternion.Euler(0f, bodyYawDegrees, 0f);
            Vector3 position = headCenter - rotation * new Vector3(0f, 0f, AxisBehindHead);
            position.y = floorY;
            transform.SetPositionAndRotation(position, rotation);
            _model.localScale = new Vector3(1f, Mathf.Max(0.2f, eyeHeight / ModelEyeHeight), 1f);
        }

        /// <summary>설정 메뉴의 몸통 투명도(10~60%)입니다. 벨트는 바뀌지 않습니다.</summary>
        public void SetOpacity(float opacity)
        {
            _color.a = Mathf.Clamp(opacity, MinOpacity, MaxOpacity);
            _tint.Apply(_hologram, _color);
        }

        private void Awake()
        {
            SetOpacity(_color.a);
        }
    }
}

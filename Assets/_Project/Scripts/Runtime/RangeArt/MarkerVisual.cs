using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>
    /// 자물쇠, 금지, 고리 같은 안내 표시 하나입니다. 색뿐 아니라 모양으로 구분합니다.
    /// 배경 고리 위에 진행 고리(_fill)와 사용 중 표시(_cross)를 겹칠 수 있습니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MarkerVisual : MonoBehaviour
    {
        private readonly ArtTint _tint = new ArtTint();
        [SerializeField] private Renderer _shape;
        [SerializeField] private Renderer _fill;
        [SerializeField] private Renderer _cross;
        [SerializeField] private Color _color = Color.white;
        [SerializeField] private Color _crossColor = Color.white;
        [SerializeField] private bool _facesViewer = true;

        private float _hideAfter = -1f;
        private bool _isVisible;
        private bool _isOccupied;
        private float _progress;

        private Transform _viewer;

        internal void SetViewer(Transform viewer) => _viewer = viewer;

        public bool IsVisible => _isVisible;

        public void Configure(
            Renderer shape, Renderer fill, Renderer cross, Color color, Color crossColor, bool facesViewer)
        {
            _shape = shape;
            _fill = fill;
            _cross = cross;
            _color = color;
            _crossColor = crossColor;
            _facesViewer = facesViewer;
        }

        public void SetVisible(bool isVisible)
        {
            _hideAfter = -1f;
            _isVisible = isVisible;
            Refresh();
        }

        /// <summary>정한 시간 동안만 보여 줍니다. 텔레포트 불가 표시는 0.6초입니다.</summary>
        public void ShowFor(float seconds)
        {
            SetVisible(true);
            _hideAfter = seconds;
        }

        /// <summary>고리가 채워지는 정도(0~1)입니다. 진행 고리가 있는 표시에만 보입니다.</summary>
        public void SetProgress(float progress)
        {
            _progress = Mathf.Clamp01(progress);
            Refresh();
        }

        /// <summary>장착 자리가 사용 중이면 고리 안에 ✕를 보여 줍니다.</summary>
        public void SetOccupied(bool isOccupied)
        {
            _isOccupied = isOccupied;
            Refresh();
        }

        private void Awake()
        {
            Refresh();
        }

        private void OnDisable()
        {
            _progress = 0f;
            _isOccupied = false;
            SetVisible(false);
        }

        private void LateUpdate()
        {
            if (!_isVisible)
            {
                return;
            }

            if (_hideAfter >= 0f)
            {
                _hideAfter -= Time.deltaTime;
                if (_hideAfter < 0f)
                {
                    SetVisible(false);
                    return;
                }
            }

            if (!_facesViewer)
            {
                return;
            }

            Transform viewer = _viewer;
            if (viewer == null)
            {
                return;
            }

            Vector3 away = transform.position - viewer.position;
            if (away.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(away, viewer.up);
            }
        }

        private void Refresh()
        {
            Color mainColor = _isOccupied && _cross != null ? _crossColor : _color;
            Draw(_shape, _isVisible, mainColor, 1f);
            Draw(_fill, _isVisible && _progress > 0f, mainColor, _progress);
            Draw(_cross, _isVisible && _isOccupied, _crossColor, 1f);
        }

        private void Draw(Renderer target, bool isVisible, Color color, float fill)
        {
            if (target == null)
            {
                return;
            }

            target.enabled = isVisible;
            if (isVisible)
            {
                _tint.Apply(target, color, fill);
            }
        }
    }
}

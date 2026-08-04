using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 풀링 투사체의 표현 전용 플립북 (화염방사기 분사 연출 등).
    /// 스타일이 적용되면 자식 View 렌더러를 프레임 애니메이션·진행 방향 회전·성장 스케일로
    /// 덮어쓰고, 스타일이 없으면 프리팹 기본 외형으로 되돌린다. 판정에는 관여하지 않는다.
    /// 시간은 스케일드 타임을 쓴다 — 불릿 타임 중에는 세계와 함께 느려진다.
    /// </summary>
    public sealed class ProjectileFlipbookVisual : MonoBehaviour
    {
        [Tooltip("프리팹의 자식 View 렌더러 (기본 탄환 스프라이트 소유)")]
        [SerializeField] private SpriteRenderer _renderer;

        [Tooltip("스타일 없이 발사될 때 쓰는 공통 기본 스타일 — 비어 있으면 프리팹 기본 외형 유지")]
        [SerializeField] private ProjectileVisualStyleData _defaultStyle;

        private ProjectileVisualStyle _style;
        private Projectile _projectile;
        private float _elapsed;
        private float _startFrameOffset;
        private bool _defaultsCaptured;
        private Sprite _defaultSprite;
        private Color _defaultColor;
        private Vector3 _defaultScale;
        private Quaternion _defaultRotation;
        private Vector3 _defaultLocalPosition;

        private void Awake()
        {
            _projectile = GetComponent<Projectile>();
        }

        /// <summary>
        /// 발사 시 호출된다. style이 null이면 기본 스타일(_defaultStyle)로 폴백하고,
        /// 그마저 없거나 프레임이 비어 있으면 프리팹 기본 외형으로 복원한다.
        /// </summary>
        public void Apply(ProjectileVisualStyle style, Vector2 direction)
        {
            if (_renderer == null)
            {
                return;
            }

            CaptureDefaultsOnce();

            if (style == null && _defaultStyle != null)
            {
                style = _defaultStyle.Style;
            }

            if (style == null || !style.HasFrames)
            {
                _style = null;
                RestoreDefaults();
                return;
            }

            _style = style;
            _elapsed = 0f;
            _startFrameOffset = Random.value * style.Frames.Length;   // 발사마다 위상 변화 (분사 균일화 방지)
            _renderer.color = Color.white;
            _renderer.transform.rotation = Quaternion.FromToRotation(Vector3.right, direction);
            _renderer.transform.localPosition = _defaultLocalPosition;   // 풀 재사용 시 이전 포물선 오프셋 제거
            ApplyFrameAndScale();
        }

        private void Update()
        {
            if (_style == null)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            ApplyFrameAndScale();
            ApplyArcOffset();
        }

        /// <summary>
        /// 가짜 높이 포물선 (표현 전용): 자폭 거리 비행 진행률에 맞춰 렌더러만 위로 띄운다.
        /// 콜라이더·판정은 바닥 평면 그대로라 탄막 회피 규칙에 영향이 없다.
        /// </summary>
        private void ApplyArcOffset()
        {
            if (_style.ArcHeight <= 0f || _projectile == null)
            {
                return;
            }

            float progress = _projectile.ArcProgress01;
            if (progress < 0f)
            {
                return;
            }

            float height = _style.ArcHeight * 4f * progress * (1f - progress);
            _renderer.transform.localPosition = _defaultLocalPosition + Vector3.up * height;
        }

        /// <summary>폭발 연출을 현재 스타일 프레임으로 1회 재생한다 (투사체가 풀로 돌아가도 계속 재생).</summary>
        public void PlayExplosionBurst(Vector2 worldPosition)
        {
            if (_style == null || !_style.HasExplosionFrames)
            {
                return;
            }

            ExplosionBurstVisual.Spawn(
                worldPosition,
                _style,
                _renderer != null ? _renderer.sortingOrder + 1 : 0);
        }

        private void ApplyFrameAndScale()
        {
            int frameCount = _style.Frames.Length;
            int frame = (int)(_startFrameOffset + _elapsed * _style.FramesPerSecond) % frameCount;
            _renderer.sprite = _style.Frames[frame];

            float grow = Mathf.Clamp01(_elapsed / _style.GrowSeconds);
            float scale = Mathf.Lerp(_style.StartScale, _style.EndScale, grow);
            _renderer.transform.localScale = new Vector3(scale, scale, 1f);
        }

        private void CaptureDefaultsOnce()
        {
            if (_defaultsCaptured)
            {
                return;
            }

            _defaultsCaptured = true;
            _defaultSprite = _renderer.sprite;
            _defaultColor = _renderer.color;
            _defaultScale = _renderer.transform.localScale;
            _defaultRotation = _renderer.transform.rotation;
            _defaultLocalPosition = _renderer.transform.localPosition;
        }

        private void RestoreDefaults()
        {
            _renderer.sprite = _defaultSprite;
            _renderer.color = _defaultColor;
            _renderer.transform.localScale = _defaultScale;
            _renderer.transform.rotation = _defaultRotation;
            _renderer.transform.localPosition = _defaultLocalPosition;
        }
    }
}

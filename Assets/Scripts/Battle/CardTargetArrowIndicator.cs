using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 카드 대상 선택 중 마우스가 가리키는 적 머리 위에 뜨는 초록 픽셀 화살표.
    /// 대상 선택은 불릿 타임에서 진행되므로 프레임 순환은 언스케일드 타임을 쓴다 —
    /// 세계가 느려져도 화살표는 정상 속도로 통통 튄다. 판정에는 관여하지 않는다.
    /// </summary>
    public sealed class CardTargetArrowIndicator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _renderer;

        [Tooltip("바운스 프레임 (card_target_arrow_sheet 슬라이스 0..3)")]
        [SerializeField] private Sprite[] _frames;

        [Tooltip("적 발밑(트랜스폼) 기준 화살표 피벗 높이 — 16px 몸통(0.8u) 위 여백 포함")]
        [SerializeField] private float _heightOffset = 1f;

        [Min(1f)]
        [SerializeField] private float _framesPerSecond = 8f;

        /// <summary>지정한 적 위치 위로 화살표를 옮기고 켠다.</summary>
        public void ShowOver(Vector2 enemyPosition)
        {
            transform.position = new Vector3(
                enemyPosition.x,
                enemyPosition.y + _heightOffset,
                0f);
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
        }

        public void Hide()
        {
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (_renderer == null || _frames == null || _frames.Length == 0)
            {
                return;
            }

            int frame = (int)(Time.unscaledTime * _framesPerSecond)
                % _frames.Length;
            _renderer.sprite = _frames[frame];
        }
    }
}

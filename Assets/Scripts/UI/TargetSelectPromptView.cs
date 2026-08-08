using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 카드 대상 선택 안내 배너 — 상단 TARGET SELECT 라벨과 하단 리본이
    /// 페이드+슬라이드로 등장한다. 대상 선택은 불릿타임 중이므로 애니메이션은
    /// unscaled 시간으로 진행한다 (시간 배율 변경은 TimeScaleController 소관 — 여기서 건드리지 않는다).
    /// </summary>
    public sealed class TargetSelectPromptView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _canvasGroup;

        [Tooltip("상단 TARGET SELECT 라벨 그룹 — 위에서 아래로 슬라이드")]
        [SerializeField] private RectTransform _topLabel;

        [Tooltip("하단 안내 리본 — 아래에서 위로 슬라이드")]
        [SerializeField] private RectTransform _ribbon;

        [Min(0.01f)]
        [SerializeField] private float _showSeconds = 0.18f;

        [Min(0f)]
        [SerializeField] private float _slideDistance = 14f;

        private Vector2 _topLabelRestPosition;
        private Vector2 _ribbonRestPosition;
        private float _elapsedSeconds;
        private bool _restPositionsCaptured;

        public void Show()
        {
            CaptureRestPositions();
            _elapsedSeconds = 0f;
            gameObject.SetActive(true);
            ApplyProgress(0f);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_elapsedSeconds >= _showSeconds)
            {
                return;
            }

            _elapsedSeconds += Time.unscaledDeltaTime;
            ApplyProgress(Mathf.Clamp01(_elapsedSeconds / _showSeconds));
        }

        private void ApplyProgress(float progress01)
        {
            float eased = UiEasing.Evaluate(UiEase.OutCubic, progress01);
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = eased;
            }

            float remaining = (1f - eased) * _slideDistance;
            if (_topLabel != null)
            {
                _topLabel.anchoredPosition =
                    _topLabelRestPosition + new Vector2(0f, remaining);
            }

            if (_ribbon != null)
            {
                _ribbon.anchoredPosition =
                    _ribbonRestPosition + new Vector2(0f, -remaining);
            }
        }

        // Awake는 첫 SetActive(true) 시점에야 불리므로, 씬에 저장된 기준 위치는
        // 첫 Show에서 슬라이드 오프셋이 더해지기 전에 직접 붙잡아 둔다.
        private void CaptureRestPositions()
        {
            if (_restPositionsCaptured)
            {
                return;
            }

            _restPositionsCaptured = true;
            if (_topLabel != null)
            {
                _topLabelRestPosition = _topLabel.anchoredPosition;
            }

            if (_ribbon != null)
            {
                _ribbonRestPosition = _ribbon.anchoredPosition;
            }
        }
    }
}

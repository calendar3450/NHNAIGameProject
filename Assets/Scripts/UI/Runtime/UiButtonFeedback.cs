using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 버튼이 지금 클릭 가능한지 몸으로 느껴지게 하는 공용 피드백.
    /// - 호버: 밝아지고 살짝 커진다 / 눌림: 어두워진다
    /// - 비활성: 라벨까지 함께 어두워진다 — Button 틴트는 targetGraphic에만 걸려
    ///   라벨 텍스트가 멀쩡해 보이는 문제를 CanvasGroup 알파로 해결한다.
    /// 일시정지(timeScale 0) 중에도 반응해야 하므로 unscaled 시간만 쓴다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiButtonFeedback : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler
    {
        private const float HoverScale = 1.05f;
        private const float DisabledAlpha = 0.55f;
        private const float ScaleLerpSpeed = 14f;

        private Button _button;
        private CanvasGroup _canvasGroup;
        private Vector3 _baseScale;
        private bool _isHovered;

        /// <summary>
        /// 버튼에 표준 상호작용 피드백을 적용한다(중복 호출 안전).
        /// normal을 살짝 어둡게 잡아 호버 시 원색(1.0)으로 '밝아지는' 변화를 만든다
        /// — 틴트는 곱연산이라 normal이 1이면 호버를 더 밝게 만들 수 없다.
        /// </summary>
        public static void Apply(Button button)
        {
            if (button == null)
            {
                return;
            }

            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.58f, 0.58f, 0.58f, 1f);
            colors.selectedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = colors;

            if (button.GetComponent<UiButtonFeedback>() == null)
            {
                button.gameObject.AddComponent<UiButtonFeedback>();
            }
        }

        private void Awake()
        {
            _button = GetComponent<Button>();
            _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
            {
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            _baseScale = transform.localScale;
        }

        private void OnDisable()
        {
            _isHovered = false;
            transform.localScale = _baseScale;
        }

        private void Update()
        {
            bool interactable = _button == null || _button.IsInteractable();
            _canvasGroup.alpha = interactable ? 1f : DisabledAlpha;

            Vector3 targetScale = _isHovered && interactable
                ? _baseScale * HoverScale
                : _baseScale;
            transform.localScale = Vector3.Lerp(
                transform.localScale,
                targetScale,
                1f - Mathf.Exp(-ScaleLerpSpeed * Time.unscaledDeltaTime));
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
        }
    }
}

using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI.Cards.Demo
{
    public sealed class StatusEffectIconView :
        MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text counter;
        [SerializeField] private TooltipPresenter tooltip;

        private StatusEffectDisplayModel model;
        private Coroutine pulseRoutine;
        private Vector3 baseScale = Vector3.one;

        public string BoundStatusId =>
            model.Runtime?.StatusEffectId;

        public void Initialize(
            Image iconImage,
            TMP_Text counterText,
            TooltipPresenter tooltipPresenter)
        {
            icon = iconImage;
            counter = counterText;
            tooltip = tooltipPresenter;
            baseScale = transform.localScale;
        }

        public void Bind(StatusEffectDisplayModel displayModel)
        {
            model = displayModel;
            if (icon != null)
            {
                icon.sprite = model.Presentation.HudSprite;
                icon.enabled = icon.sprite != null;
            }

            if (counter != null)
            {
                counter.text = FormatCounter(model);
            }
        }

        public void PlayPulse()
        {
            if (pulseRoutine != null)
            {
                StopCoroutine(pulseRoutine);
            }

            if (isActiveAndEnabled)
            {
                pulseRoutine = StartCoroutine(Pulse());
            }
        }

        private IEnumerator Pulse()
        {
            const float duration = 0.25f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float scale = Mathf.Lerp(1.25f, 1f, t);
                transform.localScale = baseScale * scale;
                yield return null;
            }

            transform.localScale = baseScale;
            pulseRoutine = null;
        }

        private void OnDisable()
        {
            if (pulseRoutine != null)
            {
                StopCoroutine(pulseRoutine);
                pulseRoutine = null;
            }

            transform.localScale = baseScale;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            tooltip?.Schedule(
                FormatTooltip(model),
                transform as RectTransform);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            tooltip?.Hide();
        }

        public static string FormatCounter(StatusEffectDisplayModel displayModel)
        {
            switch (displayModel.Presentation.CounterDisplayMode)
            {
                case StatusEffectCounterDisplayMode.Strength:
                    return displayModel.Runtime.StackCount.ToString();
                case StatusEffectCounterDisplayMode.StrengthAndDuration:
                    return $"{displayModel.Runtime.StackCount} × {displayModel.Runtime.RemainingUnits}";
                default:
                    return $"× {displayModel.Runtime.RemainingUnits}";
            }
        }

        public static string FormatTooltip(StatusEffectDisplayModel displayModel)
        {
            string polarity =
                displayModel.Presentation.Polarity == StatusEffectPolarity.Buff
                    ? "버프"
                    : "디버프";
            string counter = FormatCounter(displayModel);
            return $"{displayModel.Presentation.DisplayName} · {polarity}\n"
                + $"{displayModel.Presentation.Description}\n{counter}";
        }
    }
}

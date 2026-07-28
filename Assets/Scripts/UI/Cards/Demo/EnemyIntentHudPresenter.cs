using System.Collections;
using Game.Cards;
using Game.Enemies;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Displays the current enemy intent using catalog-owned sprites and player-facing
    /// values. Animation and tooltip views consume the exposed presentation item.
    /// </summary>
    public sealed class EnemyIntentHudPresenter :
        MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler
    {
        [SerializeField] private GameObject intentRoot;
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text valueText;
        [SerializeField] private IntentPresentationCatalog catalog;
        [SerializeField] private TooltipPresenter tooltip;
        [SerializeField] private CardModeVisualStyle visualStyle;

        private CardTurnController turnController;
        private CardEnemyTurnPresentationCoordinator presentationCoordinator;
        private Coroutine emphasisRoutine;
        private Vector3 baseScale = Vector3.one;

        public IntentPresentationItem CurrentPresentation { get; private set; }

        public void Initialize(
            GameObject root,
            Image icon,
            TMP_Text value,
            IntentPresentationCatalog presentationCatalog,
            TooltipPresenter tooltipPresenter = null,
            CardModeVisualStyle style = null)
        {
            intentRoot = root;
            iconImage = icon;
            valueText = value;
            catalog = presentationCatalog;
            tooltip = tooltipPresenter;
            visualStyle = style;
            if (intentRoot != null)
            {
                baseScale = intentRoot.transform.localScale;
            }
            Refresh(null);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (intentRoot != null
                && !string.IsNullOrWhiteSpace(CurrentPresentation.Tooltip))
            {
                tooltip?.Schedule(
                    CurrentPresentation.Tooltip,
                    intentRoot.transform as RectTransform);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            tooltip?.Hide();
        }

        public bool Bind(CardTurnController controller)
        {
            if (controller == null
                || intentRoot == null
                || iconImage == null
                || valueText == null
                || catalog == null)
            {
                return false;
            }

            Unbind();
            turnController = controller;
            turnController.OnEnemyIntentChanged += HandleIntentChanged;
            Refresh(turnController.CurrentIntent);
            return true;
        }

        public void BindPresentationCoordinator(
            CardEnemyTurnPresentationCoordinator coordinator)
        {
            UnbindPresentationCoordinator();
            presentationCoordinator = coordinator;
            if (presentationCoordinator != null)
            {
                presentationCoordinator.OnWindupStarted += HandleWindupStarted;
                presentationCoordinator.OnImpact += HandleImpact;
            }
        }

        public void Unbind()
        {
            if (turnController != null)
            {
                turnController.OnEnemyIntentChanged -= HandleIntentChanged;
                turnController = null;
            }

            tooltip?.Hide();
            StopEmphasis();
            UnbindPresentationCoordinator();
            Refresh(null);
        }

        private void OnDisable()
        {
            Unbind();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void HandleIntentChanged(EnemyActionData action)
        {
            Refresh(action);
            PlayEmphasis();
        }

        private void HandleWindupStarted()
        {
            PlayEmphasis();
        }

        private void HandleImpact(EnemyActionResult result)
        {
            StopEmphasis();
            if (intentRoot != null)
            {
                intentRoot.SetActive(false);
            }
        }

        private void UnbindPresentationCoordinator()
        {
            if (presentationCoordinator == null)
            {
                return;
            }

            presentationCoordinator.OnWindupStarted -= HandleWindupStarted;
            presentationCoordinator.OnImpact -= HandleImpact;
            presentationCoordinator = null;
        }

        private void PlayEmphasis()
        {
            StopEmphasis();
            if (!isActiveAndEnabled || intentRoot == null || !intentRoot.activeSelf)
            {
                return;
            }

            emphasisRoutine = StartCoroutine(Emphasize());
        }

        private IEnumerator Emphasize()
        {
            float duration = visualStyle == null
                ? 0.25f
                : visualStyle.IntentEmphasisSeconds;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
                float scale = Mathf.Lerp(1.25f, 1f, t);
                intentRoot.transform.localScale = baseScale * scale;
                yield return null;
            }

            intentRoot.transform.localScale = baseScale;
            emphasisRoutine = null;
        }

        private void StopEmphasis()
        {
            if (emphasisRoutine != null)
            {
                StopCoroutine(emphasisRoutine);
                emphasisRoutine = null;
            }

            if (intentRoot != null)
            {
                intentRoot.transform.localScale = baseScale;
            }
        }

        private void Refresh(EnemyActionData action)
        {
            CurrentPresentation = IntentPresentationMapper.Map(action, catalog);
            bool visible = action != null;
            if (intentRoot != null)
            {
                intentRoot.SetActive(visible);
            }

            if (iconImage != null)
            {
                iconImage.sprite = CurrentPresentation.Icon;
                iconImage.enabled = visible
                    && CurrentPresentation.Icon != null;
            }

            if (valueText != null)
            {
                valueText.text = visible
                    ? CurrentPresentation.Value
                    : string.Empty;
            }
        }
    }
}

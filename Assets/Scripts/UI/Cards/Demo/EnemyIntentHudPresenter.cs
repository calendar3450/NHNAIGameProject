using System.Collections;
using Game.Cards;
using Game.Core.Events;
using Game.Core.Runtime;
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
        [SerializeField] private TMP_Text displayNameText;
        [SerializeField] private TMP_Text valueText;
        [SerializeField] private Image secondaryIconImage;
        [SerializeField] private TMP_Text secondaryValueText;
        [SerializeField] private IntentPresentationCatalog catalog;
        [SerializeField] private TooltipPresenter tooltip;
        [SerializeField] private CardModeVisualStyle visualStyle;

        private CardTurnController turnController;
        private CardEnemyTurnPresentationCoordinator presentationCoordinator;
        private Coroutine emphasisRoutine;
        private Vector3 baseScale = Vector3.one;
        private CanvasGroup selfHostedVisualGroup;
        private float visibleAlpha = 1f;
        private bool isVisualVisible;
        private PlayerState observedPlayer;
        private EnemyState observedEnemy;

        public IntentPresentationItem CurrentPresentation { get; private set; }

        public void Initialize(
            GameObject root,
            Image icon,
            TMP_Text value,
            IntentPresentationCatalog presentationCatalog,
            TooltipPresenter tooltipPresenter = null,
            CardModeVisualStyle style = null,
            Image secondaryIcon = null,
            TMP_Text secondaryValue = null,
            TMP_Text displayName = null)
        {
            intentRoot = root;
            iconImage = icon;
            displayNameText = displayName;
            valueText = value;
            secondaryIconImage = secondaryIcon;
            secondaryValueText = secondaryValue;
            catalog = presentationCatalog;
            tooltip = tooltipPresenter;
            visualStyle = style;
            if (intentRoot != null)
            {
                baseScale = intentRoot.transform.localScale;
                ConfigureSelfHostedVisualGroup();
            }
            Refresh(null);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (isVisualVisible
                && intentRoot != null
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
            turnController.OnTurnCompleted += HandleTurnCompleted;
            turnController.OnPhaseChanged += HandlePhaseChanged;
            SubscribeCombatants();
            RefreshCurrentIntent();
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
                turnController.OnTurnCompleted -= HandleTurnCompleted;
                turnController.OnPhaseChanged -= HandlePhaseChanged;
                UnsubscribeCombatants();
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
            RefreshCurrentIntent();
            PlayEmphasis();
        }

        private void HandleTurnCompleted(CardTurnResult result)
        {
            RefreshCurrentIntent();
        }

        private void HandlePhaseChanged(CardTurnPhase phase)
        {
            RefreshCurrentIntent();
        }

        private void HandleCombatantHealthChanged(HealthChangedEventArgs args)
        {
            RefreshCurrentIntent();
        }

        private void HandleCombatantBlockChanged(BlockChangedEventArgs args)
        {
            RefreshCurrentIntent();
        }

        private void HandleCombatantStatusChanged(StatusEffectsChangedEventArgs args)
        {
            RefreshCurrentIntent();
        }

        private void SubscribeCombatants()
        {
            observedPlayer = turnController?.PlayerState;
            observedEnemy = turnController?.SelectedEnemy;
            SubscribeCombatant(observedPlayer);
            SubscribeCombatant(observedEnemy);
        }

        private void UnsubscribeCombatants()
        {
            UnsubscribeCombatant(observedPlayer);
            UnsubscribeCombatant(observedEnemy);
            observedPlayer = null;
            observedEnemy = null;
        }

        private void SubscribeCombatant(CombatantState combatant)
        {
            if (combatant == null)
            {
                return;
            }

            combatant.OnHealthChanged += HandleCombatantHealthChanged;
            combatant.OnBlockChanged += HandleCombatantBlockChanged;
            combatant.OnStatusEffectsChanged += HandleCombatantStatusChanged;
        }

        private void UnsubscribeCombatant(CombatantState combatant)
        {
            if (combatant == null)
            {
                return;
            }

            combatant.OnHealthChanged -= HandleCombatantHealthChanged;
            combatant.OnBlockChanged -= HandleCombatantBlockChanged;
            combatant.OnStatusEffectsChanged -= HandleCombatantStatusChanged;
        }

        private void HandleWindupStarted()
        {
            PlayEmphasis();
        }

        private void HandleImpact(EnemyActionResult result)
        {
            StopEmphasis();
            tooltip?.Hide();
            SetVisualVisible(false);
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
            if (!isActiveAndEnabled || intentRoot == null || !isVisualVisible)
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
            tooltip?.Hide();
            CurrentPresentation = IntentPresentationMapper.Map(action, catalog);
            bool visible = action != null;
            SetVisualVisible(visible);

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

            RefreshDisplayName(visible);

            RefreshSecondaryIntent(visible);
        }

        private void RefreshCurrentIntent()
        {
            tooltip?.Hide();
            if (turnController == null || turnController.CurrentCardAction == null)
            {
                Refresh(turnController?.CurrentIntent);
                return;
            }

            EnemyIntentForecast forecast = EnemyIntentForecast.Create(
                turnController.CurrentCardAction,
                turnController.SelectedEnemy,
                turnController.PlayerState,
                turnController.EnemyBlockRuntime);
            CurrentPresentation = IntentPresentationMapper.Map(
                turnController.CurrentCardAction,
                forecast,
                catalog);
            SetVisualVisible(true);
            if (iconImage != null)
            {
                iconImage.sprite = CurrentPresentation.Icon;
                iconImage.enabled = CurrentPresentation.Icon != null;
            }
            if (valueText != null)
            {
                valueText.text = CurrentPresentation.Value;
            }
            RefreshDisplayName(true);
            RefreshSecondaryIntent(true);
        }

        private void RefreshDisplayName(bool visible)
        {
            if (displayNameText == null)
            {
                return;
            }

            bool hasName = visible
                && !string.IsNullOrWhiteSpace(CurrentPresentation.DisplayName);
            displayNameText.text = hasName
                ? CurrentPresentation.DisplayName
                : string.Empty;
            displayNameText.gameObject.SetActive(hasName);
        }

        private void RefreshSecondaryIntent(bool visible)
        {
            bool secondaryVisible = visible
                && CurrentPresentation.SecondaryIcon != null;
            if (secondaryIconImage != null)
            {
                secondaryIconImage.sprite = CurrentPresentation.SecondaryIcon;
                secondaryIconImage.enabled = secondaryVisible;
            }

            if (secondaryValueText != null)
            {
                secondaryValueText.text = secondaryVisible
                    ? CurrentPresentation.SecondaryValue
                    : string.Empty;
                secondaryValueText.gameObject.SetActive(secondaryVisible);
            }
        }

        private void ConfigureSelfHostedVisualGroup()
        {
            if (intentRoot == null || !ReferenceEquals(intentRoot, gameObject))
            {
                selfHostedVisualGroup = null;
                visibleAlpha = 1f;
                return;
            }

            // The current generated scene hosts this Presenter on the same object
            // as its visuals. A CanvasGroup lets impact hide only presentation
            // without disabling the Presenter and dropping its subscriptions.
            selfHostedVisualGroup = intentRoot.GetComponent<CanvasGroup>();
            if (selfHostedVisualGroup == null)
            {
                selfHostedVisualGroup = intentRoot.AddComponent<CanvasGroup>();
            }

            visibleAlpha = selfHostedVisualGroup.alpha > 0f
                ? selfHostedVisualGroup.alpha
                : 1f;
        }

        private void SetVisualVisible(bool visible)
        {
            isVisualVisible = visible;
            if (intentRoot == null)
            {
                return;
            }

            if (ReferenceEquals(intentRoot, gameObject))
            {
                if (selfHostedVisualGroup == null)
                {
                    ConfigureSelfHostedVisualGroup();
                }

                selfHostedVisualGroup.alpha = visible ? visibleAlpha : 0f;
                selfHostedVisualGroup.interactable = visible;
                selfHostedVisualGroup.blocksRaycasts = visible;
                return;
            }

            // Future builders can place the Presenter on a stable host and assign
            // a dedicated visual child, which is then safe to deactivate directly.
            intentRoot.SetActive(visible);
        }
    }
}

using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Cards.Presentation;
using Game.Core.Runtime;
using Game.UI.Cards.Demo;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI.Cards
{
    /// <summary>
    /// Displays one runtime card instance and forwards click requests without
    /// mutating combat state.
    /// </summary>
    public sealed class CardView :
        MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler
    {
        [SerializeField] private Button playButton;
        [SerializeField] private Image artworkImage;
        [SerializeField] private Text costText;
        [SerializeField] private Text nameText;
        [SerializeField] private Text descriptionText;
        [SerializeField] private Text typeText;
        [SerializeField] private TMP_Text demoCostText;
        [SerializeField] private TMP_Text demoNameText;
        [SerializeField] private TMP_Text demoDescriptionText;
        [SerializeField] private StatusEffectPresentationCatalog statusCatalog;
        [SerializeField] private Image combatPreviewStatusIcon;
        [SerializeField] private Image unavailableOverlay;
        [SerializeField] private Sprite missingArtwork;
        [SerializeField, Min(0f)] private float hoverRise = 28f;
        [SerializeField, Min(1f)] private float hoverScale = 1.15f;

        // 자체 트윈 타이밍 (외부 라이브러리 불사용). 카드 모드는 timeScale 0이라
        // CardPoseTween이 unscaled 시간으로 진행한다.
        private const float DealSlideDistanceUnits = 140f;   // 드로우 시 아래에서 날아드는 거리
        private const float DealStartScale = 0.7f;
        private const float DealDurationSeconds = 0.28f;
        private const float DealStaggerSeconds = 0.05f;      // 손패 인덱스당 지연 — 순차 드로우 느낌
        private const float ReflowDurationSeconds = 0.18f;   // 손패 재배치 슬라이드
        private const float HoverInDurationSeconds = 0.12f;  // OutBack 팝
        private const float HoverOutDurationSeconds = 0.15f;

        private Action<CardRuntime> clickHandler;
        private bool isClickListenerRegistered;
        private bool requestedInteractable = true;
        private RectTransform cachedRectTransform;
        private Vector2 layoutPosition;
        private Quaternion layoutRotation = Quaternion.identity;
        private Vector3 layoutScale = Vector3.one;
        private int layoutSiblingIndex;
        private bool hasLayoutPose;
        private float layoutRotationDegrees;
        private float layoutScaleValue = 1f;
        private CardPoseTween poseTween;
        private bool pendingDealIn;
        private PlayerState previewPlayer;
        private EnemyState previewTarget;
        private TooltipPresenter combatPreviewTooltip;

        public CardRuntime BoundCard { get; private set; }
        public bool IsHovered { get; private set; }
        public bool IsInteractable =>
            requestedInteractable
            && BoundCard != null
            && clickHandler != null;
        public string CombatPreviewLabel { get; private set; } = string.Empty;
        public string CombatPreviewTooltip { get; private set; } = string.Empty;

        public bool Initialize(
            Button button,
            Image artwork,
            Text cost,
            Text cardName,
            Text description,
            Text cardType)
        {
            if (button == null
                || artwork == null
                || cost == null
                || cardName == null
                || description == null
                || cardType == null)
            {
                Debug.LogError(
                    "CardView requires a button, artwork image, and all card text references.",
                    this);
                return false;
            }

            UnregisterClickListener();
            playButton = button;
            artworkImage = artwork;
            costText = cost;
            nameText = cardName;
            descriptionText = description;
            typeText = cardType;
            if (BoundCard != null)
            {
                RefreshDisplay();
            }

            RegisterClickListener();
            RefreshInteractable();
            return true;
        }

        public bool InitializeDemo(
            Button button,
            Image artwork,
            TMP_Text cost,
            TMP_Text cardName,
            TMP_Text description,
            StatusEffectPresentationCatalog presentationCatalog)
        {
            if (button == null
                || artwork == null
                || cost == null
                || cardName == null
                || description == null
                || presentationCatalog == null)
            {
                Debug.LogError(
                    "CardView demo mode requires TMP text and a status catalog.",
                    this);
                return false;
            }

            UnregisterClickListener();
            playButton = button;
            artworkImage = artwork;
            demoCostText = cost;
            demoNameText = cardName;
            demoDescriptionText = description;
            statusCatalog = presentationCatalog;
            if (BoundCard != null)
            {
                RefreshDisplay();
            }

            RegisterClickListener();
            RefreshInteractable();
            return true;
        }

        public bool Bind(CardRuntime card, Action<CardRuntime> onClicked)
        {
            if (card == null)
            {
                Debug.LogError("CardView cannot bind a null CardRuntime.", this);
                return false;
            }

            if (onClicked == null)
            {
                Debug.LogError("CardView requires a card click handler.", this);
                return false;
            }

            if (!HasValidReferences())
            {
                Debug.LogError(
                    "CardView cannot bind because one or more UI references are missing.",
                    this);
                return false;
            }

            UnregisterClickListener();
            BoundCard = card;
            clickHandler = onClicked;
            requestedInteractable = true;
            RefreshDisplay();
            RegisterClickListener();
            RefreshInteractable();
            return true;
        }

        public void Unbind()
        {
            combatPreviewTooltip?.Hide();
            RestoreLayoutPose(instant: true);
            UnregisterClickListener();
            BoundCard = null;
            clickHandler = null;
            previewPlayer = null;
            previewTarget = null;
            combatPreviewTooltip = null;
            CombatPreviewLabel = string.Empty;
            CombatPreviewTooltip = string.Empty;
            requestedInteractable = false;
            ClearDisplay();
            RefreshInteractable();
        }

        public void SetInteractable(bool interactable)
        {
            requestedInteractable = interactable;
            RefreshInteractable();
        }

        /// <summary>
        /// 현재 플레이어 상태로 카드의 직접 피해 표시만 보정한다. 실제 카드 데이터는
        /// 변경하지 않으며 대상 Block은 preview에 포함하지 않는다.
        /// </summary>
        public void SetCombatPreview(
            PlayerState player,
            EnemyState target,
            TooltipPresenter tooltipPresenter = null)
        {
            previewPlayer = player;
            previewTarget = target;
            combatPreviewTooltip = tooltipPresenter;
            if (BoundCard != null)
            {
                RefreshDisplay();
            }
        }

        /// <summary>
        /// Stores the authoritative hand-layout pose. Hover presentation is applied
        /// relative to this pose so pooled cards always restore cleanly.
        /// </summary>
        public void SetLayoutPose(
            Vector2 anchoredPosition,
            float rotationDegrees,
            float scale,
            int siblingIndex)
        {
            RectTransform rect = GetRectTransform();
            layoutPosition = anchoredPosition;
            layoutRotationDegrees = rotationDegrees;
            layoutRotation = Quaternion.Euler(0f, 0f, rotationDegrees);
            layoutScaleValue = Mathf.Max(0f, scale);
            layoutScale = Vector3.one * layoutScaleValue;
            layoutSiblingIndex = Mathf.Max(0, siblingIndex);
            hasLayoutPose = true;

            // 비활성 상태(풀 대기)는 즉시 적용 — 트윈은 활성 카드에서만 돈다
            if (!gameObject.activeInHierarchy)
            {
                ApplyLayoutPose(rect);
                return;
            }

            ApplySiblingIndex(rect);
            var target = new CardPoseTween.RectPose(
                layoutPosition, layoutRotationDegrees, layoutScaleValue);
            if (pendingDealIn)
            {
                // 새로 활성화된 카드(드로우): 아래에서 작게 시작해 손패 자리로 날아든다.
                // 손패 인덱스만큼 지연을 줘 여러 장이 순차적으로 깔린다.
                pendingDealIn = false;
                GetPoseTween().Snap(new CardPoseTween.RectPose(
                    layoutPosition + Vector2.down * DealSlideDistanceUnits,
                    0f,
                    layoutScaleValue * DealStartScale));
                GetPoseTween().AnimateTo(
                    target,
                    DealDurationSeconds,
                    layoutSiblingIndex * DealStaggerSeconds,
                    UiEase.OutCubic);
            }
            else
            {
                // 기존 카드의 재배치(카드 사용 후 부채꼴 재계산): 짧게 미끄러진다
                GetPoseTween().AnimateTo(
                    target, ReflowDurationSeconds, 0f, UiEase.OutCubic);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (BoundCard == null || IsHovered)
            {
                return;
            }

            RectTransform rect = GetRectTransform();
            EnsureLayoutPose(rect);
            IsHovered = true;
            rect.SetAsLastSibling();

            // 오버슛 팝: 카드가 살짝 커지며 튀어오르고, 부채꼴 기울기를 똑바로 편다 — 읽기 좋게
            GetPoseTween().AnimateTo(
                new CardPoseTween.RectPose(
                    layoutPosition + Vector2.up * hoverRise,
                    0f,
                    layoutScaleValue * hoverScale),
                HoverInDurationSeconds,
                0f,
                UiEase.OutBack);
            if (!string.IsNullOrWhiteSpace(CombatPreviewTooltip))
            {
                combatPreviewTooltip?.Schedule(CombatPreviewTooltip, rect);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            combatPreviewTooltip?.Hide();
            RestoreLayoutPose(instant: false);
        }

        private void OnEnable()
        {
            pendingDealIn = true;   // 다음 레이아웃 배치 때 드로우 연출로 등장한다
            RegisterClickListener();
            RefreshInteractable();
        }

        private void OnDisable()
        {
            combatPreviewTooltip?.Hide();
            RestoreLayoutPose(instant: true);
            UnregisterClickListener();
        }

        private void OnDestroy()
        {
            UnregisterClickListener();
            BoundCard = null;
            clickHandler = null;
        }

        private void HandleClick()
        {
            CardRuntime card = BoundCard;
            Action<CardRuntime> handler = clickHandler;
            if (IsInteractable && card != null && handler != null)
            {
                handler(card);
            }
        }

        private void RegisterClickListener()
        {
            if (isClickListenerRegistered
                || !isActiveAndEnabled
                || playButton == null
                || BoundCard == null
                || clickHandler == null)
            {
                return;
            }

            playButton.onClick.AddListener(HandleClick);
            isClickListenerRegistered = true;
        }

        private void UnregisterClickListener()
        {
            if (!isClickListenerRegistered)
            {
                return;
            }

            playButton?.onClick.RemoveListener(HandleClick);
            isClickListenerRegistered = false;
        }

        private void RefreshDisplay()
        {
            CardData data = BoundCard.Data;
            string cost = data.Cost.ToString();
            string displayName = data.DisplayName ?? string.Empty;
            string description = data.Description ?? string.Empty;
            if (statusCatalog != null)
            {
                var generator = new CardEffectDescriptionGenerator(statusCatalog);
                if (!generator.TryGenerate(data, out description, out string error))
                {
                    Debug.LogError(
                        $"Card presentation validation failed for {data.Id}: {error}",
                        this);
                    description = "카드 효과 표시 오류";
                }
            }

            RefreshCombatPreview(data);
            RefreshCombatPreviewIcon();
            if (!string.IsNullOrEmpty(CombatPreviewLabel))
            {
                description += $"\n[{CombatPreviewLabel}]";
            }

            SetText(costText, demoCostText, cost);
            SetText(nameText, demoNameText, displayName);
            SetText(descriptionText, demoDescriptionText, description);
            // Card type is an implementation enum and is intentionally not part
            // of the player-facing demo card.
            if (typeText != null)
            {
                typeText.text = string.Empty;
            }
            artworkImage.sprite = data.Artwork != null
                ? data.Artwork
                : missingArtwork;
            artworkImage.enabled = artworkImage.sprite != null;
        }

        private void RefreshCombatPreview(CardData data)
        {
            CombatPreviewLabel = string.Empty;
            CombatPreviewTooltip = string.Empty;
            if (!CardCombatForecast.TryCreateSlowAttackPreview(
                    data,
                    previewPlayer,
                    previewTarget,
                    out CardCombatPreviewForecast forecast))
            {
                return;
            }

            CombatPreviewLabel = "둔화 적용";
            string damageSummary = FormatDamageSummary(
                forecast.AdjustedDirectDamageHits);
            CombatPreviewTooltip =
                $"둔화 적용: 공격 보정 후 직접 피해 {damageSummary}. "
                + "대상 Block 계산은 제외됩니다.";
        }

        private void RefreshCombatPreviewIcon()
        {
            if (combatPreviewStatusIcon == null)
            {
                return;
            }

            StatusEffectPresentationData presentation = null;
            bool visible = !string.IsNullOrEmpty(CombatPreviewLabel)
                && statusCatalog != null
                && statusCatalog.TryGetPresentation(
                    StatusEffects.SlowId,
                    out presentation)
                && presentation.HudSprite != null;
            combatPreviewStatusIcon.sprite = visible
                ? presentation.HudSprite
                : null;
            combatPreviewStatusIcon.gameObject.SetActive(visible);
        }

        private static string FormatDamageSummary(IReadOnlyList<int> hits)
        {
            bool uniform = true;
            for (int index = 1; index < hits.Count; index++)
            {
                if (hits[index] != hits[0])
                {
                    uniform = false;
                    break;
                }
            }

            if (uniform)
            {
                return $"{hits[0]} × {hits.Count}";
            }

            return string.Join(" + ", hits);
        }

        private void ClearDisplay()
        {
            SetText(costText, demoCostText, string.Empty);
            SetText(nameText, demoNameText, string.Empty);
            SetText(descriptionText, demoDescriptionText, string.Empty);

            if (typeText != null)
            {
                typeText.text = string.Empty;
            }

            if (artworkImage != null)
            {
                artworkImage.sprite = null;
                artworkImage.enabled = false;
            }
            if (combatPreviewStatusIcon != null)
            {
                combatPreviewStatusIcon.sprite = null;
                combatPreviewStatusIcon.gameObject.SetActive(false);
            }
        }

        private void RefreshInteractable()
        {
            if (playButton != null)
            {
                playButton.interactable = IsInteractable;
            }

            if (unavailableOverlay != null)
            {
                unavailableOverlay.gameObject.SetActive(
                    BoundCard != null && !IsInteractable);
            }
        }

        private RectTransform GetRectTransform()
        {
            if (cachedRectTransform == null)
            {
                cachedRectTransform = GetComponent<RectTransform>();
            }

            return cachedRectTransform;
        }

        private void EnsureLayoutPose(RectTransform rect)
        {
            if (hasLayoutPose)
            {
                return;
            }

            layoutPosition = rect.anchoredPosition;
            layoutRotation = rect.localRotation;
            layoutScale = rect.localScale;
            float degrees = rect.localEulerAngles.z;
            layoutRotationDegrees = degrees > 180f ? degrees - 360f : degrees;
            layoutScaleValue = rect.localScale.x;
            layoutSiblingIndex = rect.GetSiblingIndex();
            hasLayoutPose = true;
        }

        /// <summary>
        /// 호버 해제 시 레이아웃 포즈로 복귀한다. instant는 풀 재사용·비활성 경로
        /// (Unbind·OnDisable)용 — 트윈 없이 즉시 적용해 다음 바인딩이 깨끗하게 시작한다.
        /// </summary>
        private void RestoreLayoutPose(bool instant)
        {
            if (!hasLayoutPose)
            {
                IsHovered = false;
                return;
            }

            RectTransform rect = GetRectTransform();
            if (instant || !gameObject.activeInHierarchy)
            {
                ApplyLayoutPose(rect);
            }
            else
            {
                ApplySiblingIndex(rect);
                GetPoseTween().AnimateTo(
                    new CardPoseTween.RectPose(
                        layoutPosition, layoutRotationDegrees, layoutScaleValue),
                    HoverOutDurationSeconds,
                    0f,
                    UiEase.OutCubic);
            }

            IsHovered = false;
        }

        private void ApplyLayoutPose(RectTransform rect)
        {
            if (rect == null)
            {
                return;
            }

            // 즉시 적용 경로: 진행 중 트윈이 다음 프레임에 덮어쓰지 않도록 반드시 취소한다.
            // OnDisable 중에는 AddComponent가 불가하므로 이미 있을 때만 취소한다.
            poseTween?.Cancel();
            rect.anchoredPosition = layoutPosition;
            rect.localRotation = layoutRotation;
            rect.localScale = layoutScale;
            ApplySiblingIndex(rect);
        }

        private void ApplySiblingIndex(RectTransform rect)
        {
            if (rect.parent != null
                && gameObject.activeInHierarchy
                && rect.parent.gameObject.activeInHierarchy)
            {
                rect.SetSiblingIndex(
                    Mathf.Min(layoutSiblingIndex, rect.parent.childCount - 1));
            }
        }

        private CardPoseTween GetPoseTween()
        {
            if (poseTween == null)
            {
                poseTween = CardPoseTween.Attach(GetRectTransform());
            }

            return poseTween;
        }

        private bool HasValidReferences()
        {
            bool hasLegacyText = costText != null
                && nameText != null
                && descriptionText != null
                && typeText != null;
            bool hasDemoText = demoCostText != null
                && demoNameText != null
                && demoDescriptionText != null
                && statusCatalog != null;
            return playButton != null
                && artworkImage != null
                && (hasLegacyText || hasDemoText);
        }

        private static void SetText(Text legacy, TMP_Text demo, string value)
        {
            if (legacy != null)
            {
                legacy.text = value;
            }

            if (demo != null)
            {
                demo.text = value;
            }
        }
    }
}

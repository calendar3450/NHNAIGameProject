using System;
using Game.Cards;
using Game.Cards.Presentation;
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
        [SerializeField] private Image unavailableOverlay;
        [SerializeField] private Sprite missingArtwork;
        [SerializeField, Min(0f)] private float hoverRise = 28f;
        [SerializeField, Min(1f)] private float hoverScale = 1.15f;

        private Action<CardRuntime> clickHandler;
        private bool isClickListenerRegistered;
        private bool requestedInteractable = true;
        private RectTransform cachedRectTransform;
        private Vector2 layoutPosition;
        private Quaternion layoutRotation = Quaternion.identity;
        private Vector3 layoutScale = Vector3.one;
        private int layoutSiblingIndex;
        private bool hasLayoutPose;

        public CardRuntime BoundCard { get; private set; }
        public bool IsHovered { get; private set; }
        public bool IsInteractable =>
            requestedInteractable
            && BoundCard != null
            && clickHandler != null;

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
            RestoreLayoutPose();
            UnregisterClickListener();
            BoundCard = null;
            clickHandler = null;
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
            layoutRotation = Quaternion.Euler(0f, 0f, rotationDegrees);
            layoutScale = Vector3.one * Mathf.Max(0f, scale);
            layoutSiblingIndex = Mathf.Max(0, siblingIndex);
            hasLayoutPose = true;
            ApplyLayoutPose(rect);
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
            rect.anchoredPosition = layoutPosition + Vector2.up * hoverRise;
            rect.localRotation = layoutRotation;
            rect.localScale = layoutScale * hoverScale;
            rect.SetAsLastSibling();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            RestoreLayoutPose();
        }

        private void OnEnable()
        {
            RegisterClickListener();
            RefreshInteractable();
        }

        private void OnDisable()
        {
            RestoreLayoutPose();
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
            layoutSiblingIndex = rect.GetSiblingIndex();
            hasLayoutPose = true;
        }

        private void RestoreLayoutPose()
        {
            if (!hasLayoutPose)
            {
                IsHovered = false;
                return;
            }

            RectTransform rect = GetRectTransform();
            ApplyLayoutPose(rect);
            IsHovered = false;
        }

        private void ApplyLayoutPose(RectTransform rect)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchoredPosition = layoutPosition;
            rect.localRotation = layoutRotation;
            rect.localScale = layoutScale;
            if (rect.parent != null
                && gameObject.activeInHierarchy
                && rect.parent.gameObject.activeInHierarchy)
            {
                rect.SetSiblingIndex(
                    Mathf.Min(layoutSiblingIndex, rect.parent.childCount - 1));
            }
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

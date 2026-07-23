using System;
using Game.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Cards
{
    /// <summary>
    /// Displays one runtime card instance and forwards click requests without
    /// mutating combat state.
    /// </summary>
    public sealed class CardView : MonoBehaviour
    {
        [SerializeField] private Button playButton;
        [SerializeField] private Image artworkImage;
        [SerializeField] private Text costText;
        [SerializeField] private Text nameText;
        [SerializeField] private Text descriptionText;
        [SerializeField] private Text typeText;

        private Action<CardRuntime> clickHandler;
        private bool isClickListenerRegistered;
        private bool requestedInteractable = true;

        public CardRuntime BoundCard { get; private set; }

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

        private void OnEnable()
        {
            RegisterClickListener();
            RefreshInteractable();
        }

        private void OnDisable()
        {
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
            if (card != null && handler != null)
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
            costText.text = data.Cost.ToString();
            nameText.text = data.DisplayName;
            descriptionText.text = data.Description ?? string.Empty;
            typeText.text = data.CardType.ToString();
            artworkImage.sprite = data.Artwork;
            artworkImage.enabled = data.Artwork != null;
        }

        private void ClearDisplay()
        {
            if (costText != null)
            {
                costText.text = string.Empty;
            }

            if (nameText != null)
            {
                nameText.text = string.Empty;
            }

            if (descriptionText != null)
            {
                descriptionText.text = string.Empty;
            }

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
                playButton.interactable =
                    requestedInteractable
                    && BoundCard != null
                    && clickHandler != null;
            }
        }

        private bool HasValidReferences()
        {
            return playButton != null
                && artworkImage != null
                && costText != null
                && nameText != null
                && descriptionText != null
                && typeText != null;
        }
    }
}

using System;
using System.Collections;
using Game.Cards;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Presents one deck pile and forwards an immutable grouped snapshot.
    /// </summary>
    public sealed class CardPilePresenter :
        MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler
    {
        [SerializeField] private CardPileKind pileKind;
        [SerializeField] private Button openButton;
        [SerializeField] private Image pileImage;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private GameObject tooltipRoot;
        [SerializeField] private TMP_Text tooltipText;
        [SerializeField] private Sprite populatedSprite;
        [SerializeField] private Sprite emptySprite;
        [SerializeField, Min(0f)] private float tooltipDelay = 0.2f;

        private DeckRuntime deck;
        private Action<CardPileSnapshot> openRequested;
        private Func<bool> canOpen;
        private Coroutine tooltipRoutine;
        private bool listenersRegistered;

        public bool Bind(
            DeckRuntime runtime,
            CardPileKind kind,
            Action<CardPileSnapshot> onOpenRequested,
            Func<bool> openAllowed)
        {
            if (runtime == null || onOpenRequested == null || openAllowed == null)
            {
                Debug.LogError("CardPilePresenter requires runtime and callbacks.", this);
                return false;
            }

            Unbind();
            deck = runtime;
            pileKind = kind;
            openRequested = onOpenRequested;
            canOpen = openAllowed;
            RegisterListeners();
            RefreshPresentation();
            HideTooltip();
            return true;
        }

        public void Unbind()
        {
            UnregisterListeners();
            StopTooltipRoutine();
            HideTooltip();
            deck = null;
            openRequested = null;
            canOpen = null;
            RefreshPresentation();
        }

        /// <summary>
        /// Re-evaluates count, artwork, and the external interaction predicate.
        /// Call this after a battle-mode or phase commit that does not change cards.
        /// </summary>
        public void RefreshPresentation()
        {
            int count = deck == null
                ? 0
                : (pileKind == CardPileKind.Draw
                    ? deck.DrawPile.Count
                    : deck.DiscardPile.Count);
            if (countText != null)
            {
                countText.text = count.ToString();
            }

            if (pileImage != null)
            {
                pileImage.sprite = count > 0 ? populatedSprite : emptySprite;
                pileImage.enabled = pileImage.sprite != null;
            }

            if (openButton != null)
            {
                openButton.interactable =
                    deck != null && canOpen != null && canOpen();
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            StopTooltipRoutine();
            tooltipRoutine = StartCoroutine(ShowTooltipAfterDelay());
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            StopTooltipRoutine();
            HideTooltip();
        }

        private void OnEnable()
        {
            RegisterListeners();
            RefreshPresentation();
        }

        private void OnDisable()
        {
            UnregisterListeners();
            StopTooltipRoutine();
            HideTooltip();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void RegisterListeners()
        {
            if (listenersRegistered || !isActiveAndEnabled || deck == null)
            {
                return;
            }

            deck.OnCardsChanged += RefreshPresentation;
            openButton?.onClick.AddListener(HandleOpenClicked);
            listenersRegistered = true;
        }

        private void UnregisterListeners()
        {
            if (!listenersRegistered)
            {
                return;
            }

            if (deck != null)
            {
                deck.OnCardsChanged -= RefreshPresentation;
            }

            openButton?.onClick.RemoveListener(HandleOpenClicked);
            listenersRegistered = false;
        }

        private void HandleOpenClicked()
        {
            if (deck == null || canOpen == null || !canOpen())
            {
                return;
            }

            openRequested?.Invoke(BuildSnapshot());
        }

        private CardPileSnapshot BuildSnapshot()
        {
            return CardPileSnapshotBuilder.Build(
                pileKind,
                pileKind == CardPileKind.Draw
                    ? deck.DrawPile
                    : deck.DiscardPile);
        }

        private IEnumerator ShowTooltipAfterDelay()
        {
            if (tooltipDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(tooltipDelay);
            }

            int count = deck == null
                ? 0
                : (pileKind == CardPileKind.Draw
                    ? deck.DrawPile.Count
                    : deck.DiscardPile.Count);
            if (tooltipText != null)
            {
                tooltipText.text =
                    $"{(pileKind == CardPileKind.Draw ? "드로우 더미" : "버린 카드 더미")}: {count}장";
            }

            if (tooltipRoot != null)
            {
                tooltipRoot.SetActive(true);
            }

            tooltipRoutine = null;
        }

        private void HideTooltip()
        {
            if (tooltipRoot != null)
            {
                tooltipRoot.SetActive(false);
            }
        }

        private void StopTooltipRoutine()
        {
            if (tooltipRoutine == null)
            {
                return;
            }

            StopCoroutine(tooltipRoutine);
            tooltipRoutine = null;
        }
    }
}

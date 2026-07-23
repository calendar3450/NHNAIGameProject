using System;
using System.Collections.Generic;
using Game.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Cards
{
    /// <summary>
    /// Mirrors DeckRuntime.Hand into a reusable pool of CardView instances.
    /// </summary>
    public sealed class CardHandPresenter : MonoBehaviour
    {
        [SerializeField] private RectTransform cardContainer;
        [SerializeField] private GameObject cardViewPrefab;
        [SerializeField] private Text emptyHandText;

        private readonly List<CardView> viewPool = new List<CardView>();
        private DeckRuntime deckRuntime;
        private Action<CardRuntime> cardClicked;
        private Func<CardRuntime, bool> interactionEvaluator;
        private bool isSubscribed;

        public int VisibleCardCount { get; private set; }

        public bool Initialize(
            RectTransform container,
            CardView viewPrefab,
            Text emptyText = null)
        {
            if (container == null || viewPrefab == null)
            {
                Debug.LogError(
                    "CardHandPresenter requires a card container and CardView prefab.",
                    this);
                return false;
            }

            cardContainer = container;
            cardViewPrefab = viewPrefab.gameObject;
            emptyHandText = emptyText;
            for (int index = 0; index < viewPool.Count; index++)
            {
                CardView view = viewPool[index];
                if (view != null)
                {
                    view.transform.SetParent(cardContainer, false);
                }
            }

            Refresh();
            return true;
        }

        public bool Bind(
            DeckRuntime deck,
            Action<CardRuntime> onCardClicked,
            Func<CardRuntime, bool> canInteract)
        {
            if (deck == null)
            {
                Debug.LogError("CardHandPresenter cannot bind a null DeckRuntime.", this);
                return false;
            }

            if (onCardClicked == null || canInteract == null)
            {
                Debug.LogError(
                    "CardHandPresenter requires click and interaction callbacks.",
                    this);
                return false;
            }

            if (cardContainer == null
                || cardViewPrefab == null
                || cardViewPrefab.GetComponent<CardView>() == null)
            {
                Debug.LogError(
                    "CardHandPresenter cannot bind because its UI references are missing.",
                    this);
                return false;
            }

            Unsubscribe();
            deckRuntime = deck;
            cardClicked = onCardClicked;
            interactionEvaluator = canInteract;
            Subscribe();
            Refresh();
            return true;
        }

        public void Unbind()
        {
            Unsubscribe();
            deckRuntime = null;
            cardClicked = null;
            interactionEvaluator = null;
            VisibleCardCount = 0;
            RefreshEmptyHandDisplay();

            for (int index = 0; index < viewPool.Count; index++)
            {
                CardView view = viewPool[index];
                if (view == null)
                {
                    continue;
                }

                view.Unbind();
                view.gameObject.SetActive(false);
            }
        }

        public void Refresh()
        {
            if (deckRuntime == null
                || cardClicked == null
                || interactionEvaluator == null
                || cardContainer == null
                || cardViewPrefab == null)
            {
                VisibleCardCount = 0;
                RefreshEmptyHandDisplay();
                return;
            }

            EnsurePoolSize(deckRuntime.Hand.Count);
            VisibleCardCount = deckRuntime.Hand.Count;
            RefreshEmptyHandDisplay();

            for (int index = 0; index < viewPool.Count; index++)
            {
                CardView view = viewPool[index];
                if (index >= VisibleCardCount)
                {
                    view.Unbind();
                    view.gameObject.SetActive(false);
                    continue;
                }

                CardRuntime card = deckRuntime.Hand[index];
                view.gameObject.SetActive(true);
                if (!view.Bind(card, cardClicked))
                {
                    throw new InvalidOperationException(
                        $"CardView at pool index {index} could not bind its hand card.");
                }

                view.SetInteractable(interactionEvaluator(card));
            }
        }

        public CardView GetVisibleCardView(int index)
        {
            if (index < 0 || index >= VisibleCardCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return viewPool[index];
        }

        private void OnEnable()
        {
            Subscribe();
            Refresh();
        }

        private void OnDisable()
        {
            Unsubscribe();
            for (int index = 0; index < viewPool.Count; index++)
            {
                CardView view = viewPool[index];
                if (view != null)
                {
                    view.SetInteractable(false);
                }
            }
        }

        private void OnDestroy()
        {
            Unsubscribe();
            deckRuntime = null;
            cardClicked = null;
            interactionEvaluator = null;
        }

        private void HandleCardsChanged()
        {
            Refresh();
        }

        private void Subscribe()
        {
            if (isSubscribed || !isActiveAndEnabled || deckRuntime == null)
            {
                return;
            }

            deckRuntime.OnCardsChanged += HandleCardsChanged;
            isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!isSubscribed)
            {
                return;
            }

            if (deckRuntime != null)
            {
                deckRuntime.OnCardsChanged -= HandleCardsChanged;
            }

            isSubscribed = false;
        }

        private void EnsurePoolSize(int requiredCount)
        {
            while (viewPool.Count < requiredCount)
            {
                GameObject instance = Instantiate(cardViewPrefab, cardContainer);
                CardView view = instance.GetComponent<CardView>();
                if (view == null)
                {
                    Destroy(instance);
                    throw new InvalidOperationException(
                        "The configured card view prefab does not contain CardView.");
                }

                view.name = $"CardView_{viewPool.Count}";
                view.gameObject.SetActive(false);
                viewPool.Add(view);
            }
        }

        private void RefreshEmptyHandDisplay()
        {
            if (emptyHandText != null)
            {
                emptyHandText.gameObject.SetActive(VisibleCardCount == 0);
            }
        }
    }
}

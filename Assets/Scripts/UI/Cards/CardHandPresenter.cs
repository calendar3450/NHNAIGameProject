using System;
using System.Collections.Generic;
using Game.Cards;
using TMPro;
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
        [SerializeField] private TMP_Text emptyHandTmpText;
        [SerializeField, Min(0f)] private float maximumFanStep = 150f;
        [SerializeField, Min(0f)] private float fanRotationStep = 4f;
        [SerializeField, Min(0f)] private float fanVerticalDrop = 8f;

        private readonly List<CardView> viewPool = new List<CardView>();
        private readonly List<RectTransform> viewRectPool = new List<RectTransform>();
        private DeckRuntime deckRuntime;
        private Action<CardRuntime> cardClicked;
        private Func<CardRuntime, bool> interactionEvaluator;
        private HorizontalLayoutGroup cachedLayout;
        private bool isSubscribed;
        private bool showEmptyHandMessage = true;
        private float lastLayoutWidth = -1f;

        public int VisibleCardCount { get; private set; }
        public float CurrentCardScale { get; private set; } = 1f;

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
            cachedLayout = cardContainer.GetComponent<HorizontalLayoutGroup>();
            viewRectPool.Clear();
            for (int index = 0; index < viewPool.Count; index++)
            {
                CardView view = viewPool[index];
                if (view != null)
                {
                    view.transform.SetParent(cardContainer, false);
                    viewRectPool.Add(view.GetComponent<RectTransform>());
                }
                else
                {
                    viewRectPool.Add(null);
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

            RefreshHandLayout();
        }

        public CardView GetVisibleCardView(int index)
        {
            if (index < 0 || index >= VisibleCardCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return viewPool[index];
        }

        /// <summary>
        /// Controls whether an empty hand is player-facing in the current phase.
        /// The HUD owns phase knowledge so this presenter remains a deck view only.
        /// </summary>
        public void SetEmptyHandMessageVisible(bool visible)
        {
            showEmptyHandMessage = visible;
            RefreshEmptyHandDisplay();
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
                viewRectPool.Add(instance.GetComponent<RectTransform>());
            }
        }

        private void RefreshEmptyHandDisplay()
        {
            bool visible = showEmptyHandMessage && VisibleCardCount == 0;
            if (emptyHandText != null)
            {
                emptyHandText.gameObject.SetActive(visible);
            }

            if (emptyHandTmpText != null)
            {
                emptyHandTmpText.gameObject.SetActive(visible);
            }
        }

        private void RefreshHandLayout()
        {
            if (cardContainer == null)
            {
                return;
            }

            HorizontalLayoutGroup layout = cachedLayout;
            if (VisibleCardCount == 0)
            {
                SetVisibleCardScale(1f);
                return;
            }

            int paddingLeft = layout != null ? layout.padding.left : 0;
            int paddingRight = layout != null ? layout.padding.right : 0;
            float availableWidth = cardContainer.rect.width - paddingLeft - paddingRight;
            float cardWidth = GetCardWidth();
            if (availableWidth <= 0f || cardWidth <= 0f)
            {
                SetVisibleCardScale(1f);
                return;
            }

            float scale = availableWidth >= cardWidth
                ? 1f
                : Mathf.Clamp01(availableWidth / cardWidth);
            if (layout != null)
            {
                layout.enabled = false;
            }

            IReadOnlyList<CardFanLayout.Pose> poses = CardFanLayout.Calculate(
                VisibleCardCount,
                availableWidth,
                cardWidth,
                maximumFanStep,
                fanRotationStep,
                fanVerticalDrop,
                scale);
            CurrentCardScale = scale;
            for (int index = 0; index < VisibleCardCount; index++)
            {
                RectTransform cardRect = viewRectPool[index];
                if (cardRect == null)
                {
                    continue;
                }

                cardRect.anchorMin = new Vector2(0.5f, 0.5f);
                cardRect.anchorMax = new Vector2(0.5f, 0.5f);
                cardRect.pivot = new Vector2(0.5f, 0.5f);
                CardFanLayout.Pose pose = poses[index];
                viewPool[index].SetLayoutPose(
                    pose.Position,
                    pose.RotationDegrees,
                    pose.Scale,
                    index);
            }

            lastLayoutWidth = cardContainer.rect.width;
        }

        private void OnRectTransformDimensionsChange()
        {
            RefreshLayoutWhenContainerWidthChanges();
        }

        private void LateUpdate()
        {
            // Initialize also supports a container on another GameObject, whose
            // RectTransform change does not invoke this component's callback.
            RefreshLayoutWhenContainerWidthChanges();
        }

        private void RefreshLayoutWhenContainerWidthChanges()
        {
            if (!isActiveAndEnabled || cardContainer == null || VisibleCardCount == 0)
            {
                return;
            }

            if (!Mathf.Approximately(cardContainer.rect.width, lastLayoutWidth))
            {
                RefreshHandLayout();
            }
        }

        private float GetCardWidth()
        {
            for (int index = 0; index < VisibleCardCount; index++)
            {
                RectTransform rect = viewRectPool[index];
                if (rect == null)
                {
                    continue;
                }

                float preferredWidth = LayoutUtility.GetPreferredWidth(rect);
                if (preferredWidth > 0f)
                {
                    return preferredWidth;
                }

                if (rect.sizeDelta.x > 0f)
                {
                    return rect.sizeDelta.x;
                }

                return rect.rect.width;
            }

            return 0f;
        }

        private void SetVisibleCardScale(float scale)
        {
            CurrentCardScale = scale;
            for (int index = 0; index < viewPool.Count; index++)
            {
                CardView view = viewPool[index];
                if (view != null && view.gameObject.activeSelf)
                {
                    RectTransform rect = view.GetComponent<RectTransform>();
                    view.SetLayoutPose(
                        rect.anchoredPosition,
                        rect.localEulerAngles.z,
                        scale,
                        view.transform.GetSiblingIndex());
                }
            }
        }
    }
}

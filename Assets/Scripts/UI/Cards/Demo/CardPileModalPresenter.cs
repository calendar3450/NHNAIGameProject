using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Owns only modal visibility and pooled entry views. Combat pause is never changed.
    /// </summary>
    public sealed class CardPileModalPresenter : MonoBehaviour
    {
        [SerializeField] private GameObject modalRoot;
        [SerializeField] private RectTransform contentRoot;
        [SerializeField] private CardPileModalEntryView entryPrefab;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button backdropButton;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private GameObject emptyStateRoot;

        private readonly List<CardPileModalEntryView> entryPool =
            new List<CardPileModalEntryView>();
        private Action<bool> visibilityChanged;
        private bool listenersRegistered;

        public bool IsOpen => modalRoot != null && modalRoot.activeSelf;

        public bool Initialize(
            GameObject root,
            RectTransform content,
            CardPileModalEntryView prefab,
            Button close,
            Button backdrop,
            TMP_Text title = null,
            ScrollRect scroll = null,
            GameObject emptyState = null)
        {
            if (root == null || content == null || prefab == null || close == null)
            {
                Debug.LogError("CardPileModalPresenter is missing required UI references.", this);
                return false;
            }

            modalRoot = root;
            contentRoot = content;
            entryPrefab = prefab;
            closeButton = close;
            backdropButton = backdrop;
            titleText = title;
            scrollRect = scroll;
            emptyStateRoot = emptyState;
            RegisterListeners();
            Close();
            return true;
        }

        public void Open(CardPileSnapshot snapshot, Action<bool> onVisibilityChanged)
        {
            if (snapshot == null
                || modalRoot == null
                || contentRoot == null
                || entryPrefab == null)
            {
                return;
            }

            visibilityChanged = onVisibilityChanged;
            EnsurePool(snapshot.Entries.Count);
            for (int index = 0; index < entryPool.Count; index++)
            {
                CardPileModalEntryView view = entryPool[index];
                bool visible = index < snapshot.Entries.Count;
                view.gameObject.SetActive(visible);
                if (visible)
                {
                    view.Bind(snapshot.Entries[index]);
                }
            }

            if (titleText != null)
            {
                titleText.text = snapshot.Kind == CardPileKind.Draw
                    ? $"드로우 더미 · {snapshot.TotalCount}장"
                    : $"버린 카드 더미 · {snapshot.TotalCount}장";
            }

            emptyStateRoot?.SetActive(snapshot.Entries.Count == 0);
            modalRoot.SetActive(true);
            RefreshLayoutAndResetScroll();
            visibilityChanged?.Invoke(true);
        }

        public void Close()
        {
            bool wasOpen = IsOpen;
            if (modalRoot != null)
            {
                modalRoot.SetActive(false);
            }

            if (wasOpen)
            {
                visibilityChanged?.Invoke(false);
            }

            visibilityChanged = null;
        }

        private void Update()
        {
            if (IsOpen
                && Keyboard.current != null
                && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
        }

        private void OnEnable()
        {
            RegisterListeners();
        }

        private void OnDisable()
        {
            UnregisterListeners();
            Close();
        }

        private void OnDestroy()
        {
            UnregisterListeners();
            visibilityChanged = null;
        }

        private void RegisterListeners()
        {
            if (listenersRegistered)
            {
                return;
            }

            closeButton?.onClick.AddListener(Close);
            backdropButton?.onClick.AddListener(Close);
            listenersRegistered = true;
        }

        private void UnregisterListeners()
        {
            if (!listenersRegistered)
            {
                return;
            }

            closeButton?.onClick.RemoveListener(Close);
            backdropButton?.onClick.RemoveListener(Close);
            listenersRegistered = false;
        }

        private void EnsurePool(int count)
        {
            while (entryPool.Count < count)
            {
                CardPileModalEntryView view =
                    Instantiate(entryPrefab, contentRoot);
                view.gameObject.SetActive(false);
                entryPool.Add(view);
            }
        }

        private void RefreshLayoutAndResetScroll()
        {
            if (scrollRect == null || contentRoot == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRoot);
            Canvas.ForceUpdateCanvases();
            scrollRect.StopMovement();
            scrollRect.velocity = Vector2.zero;
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }
}

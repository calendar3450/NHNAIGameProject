using System;
using System.Collections.Generic;
using Game.Cards;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI.Rewards
{
    /// <summary>
    /// Owns only card-removal selection and confirmation presentation. The reward
    /// controller remains responsible for validation, mutation, and completion.
    /// </summary>
    public sealed class CardRemovalPanelPresenter : MonoBehaviour, ICancelHandler
    {
        private const float CompactRowHeight = 104f;
        private const float StandardRowHeight = 120f;

        [SerializeField] private GameObject _selectionPanel;
        [SerializeField] private ScrollRect _scrollRect;
        [SerializeField] private RectTransform _entryContent;
        [SerializeField] private CardRemovalEntryView[] _entries;
        [SerializeField] private Button _selectionCancelButton;
        [SerializeField] private GameObject _confirmationPanel;
        [SerializeField] private Text _confirmationText;
        [SerializeField] private Button _confirmButton;
        [SerializeField] private Button _confirmationCancelButton;
        [SerializeField] private GameObject _failureBanner;
        [SerializeField] private Text _failureText;

        private Action<int, CardData> _onConfirmed;
        private Action _onCancelled;
        private Action _onConfirmationStarted;
        private int _visibleEntryCount;
        private int _selectedIndex;
        private CardData _selectedCard;
        private bool _isOverlayOpen;
        private bool _inputLatched;
        private bool _listenersRegistered;

        public bool Initialize(
            GameObject selectionPanel,
            ScrollRect scrollRect,
            RectTransform entryContent,
            CardRemovalEntryView[] entries,
            Button selectionCancelButton,
            GameObject confirmationPanel,
            Text confirmationText,
            Button confirmButton,
            Button confirmationCancelButton,
            GameObject failureBanner,
            Text failureText)
        {
            UnregisterListeners();
            _selectionPanel = selectionPanel;
            _scrollRect = scrollRect;
            _entryContent = entryContent;
            _entries = entries;
            _selectionCancelButton = selectionCancelButton;
            _confirmationPanel = confirmationPanel;
            _confirmationText = confirmationText;
            _confirmButton = confirmButton;
            _confirmationCancelButton = confirmationCancelButton;
            _failureBanner = failureBanner;
            _failureText = failureText;
            if (!HasReferences())
            {
                Debug.LogError("[CardRemovalPanelPresenter] 모든 UI 참조가 필요합니다.", this);
                return false;
            }

            EnsureCancelRelays();
            RegisterListeners();
            Hide();
            return true;
        }

        public bool Show(
            IReadOnlyList<PermanentDeckRemovalEvaluation> entries,
            Action<int, CardData> onConfirmed,
            Action onCancelled)
        {
            return Show(
                entries,
                onConfirmed,
                onCancelled,
                HandleConfirmationStartedNoOp);
        }

        public bool Show(
            IReadOnlyList<PermanentDeckRemovalEvaluation> entries,
            Action<int, CardData> onConfirmed,
            Action onCancelled,
            Action onConfirmationStarted)
        {
            if (entries == null
                || onConfirmed == null
                || onCancelled == null
                || onConfirmationStarted == null
                || !HasReferences()
                || entries.Count == 0)
            {
                Debug.LogError(
                    "[CardRemovalPanelPresenter] 표시 가능한 평가 목록과 콜백이 필요합니다.",
                    this);
                return false;
            }

            EnsureEntryCapacity(entries.Count);

            _onConfirmed = onConfirmed;
            _onCancelled = onCancelled;
            _onConfirmationStarted = onConfirmationStarted;
            _selectedIndex = -1;
            _selectedCard = null;
            _visibleEntryCount = entries.Count;
            _isOverlayOpen = true;
            _inputLatched = false;
            gameObject.SetActive(true);
            _failureBanner.SetActive(false);
            _selectionPanel.SetActive(true);
            _confirmationPanel.SetActive(false);
            _confirmButton.interactable = true;
            _scrollRect.verticalNormalizedPosition = 1f;

            for (int index = 0; index < _entries.Length; index++)
            {
                CardRemovalEntryView view = _entries[index];
                if (index < entries.Count)
                {
                    view.gameObject.SetActive(true);
                    if (!view.Bind(entries[index], HandleEntrySelected))
                    {
                        Hide();
                        return false;
                    }
                }
                else
                {
                    view.Unbind();
                    view.gameObject.SetActive(false);
                }
            }

            ApplyResponsiveLayout();
            ConfigureSelectionNavigation();
            SelectFirstEligible();
            return true;
        }

        public void Hide()
        {
            _onConfirmed = null;
            _onCancelled = null;
            _onConfirmationStarted = null;
            _selectedIndex = -1;
            _selectedCard = null;
            _visibleEntryCount = 0;
            _isOverlayOpen = false;
            _inputLatched = false;

            if (_entries != null)
            {
                for (int index = 0; index < _entries.Length; index++)
                {
                    _entries[index]?.Unbind();
                }
            }

            if (_selectionPanel != null)
            {
                _selectionPanel.SetActive(false);
            }

            if (_confirmationPanel != null)
            {
                _confirmationPanel.SetActive(false);
            }

            if (_failureBanner != null)
            {
                _failureBanner.SetActive(false);
            }

            gameObject.SetActive(false);
        }

        public void ShowFailure(string message)
        {
            if (_failureBanner == null || _failureText == null)
            {
                return;
            }

            _isOverlayOpen = false;
            _inputLatched = false;
            if (_selectionPanel != null)
            {
                _selectionPanel.SetActive(false);
            }

            if (_confirmationPanel != null)
            {
                _confirmationPanel.SetActive(false);
            }

            gameObject.SetActive(true);
            _failureText.text = SanitizeFailureMessage(message);
            _failureBanner.SetActive(true);
        }

        private void OnEnable()
        {
            if (HasReferences())
            {
                EnsureCancelRelays();
            }

            RegisterListeners();
        }

        private void OnDisable()
        {
            UnregisterListeners();
        }

        private void OnDestroy()
        {
            UnregisterListeners();
            _onConfirmed = null;
            _onCancelled = null;
            _onConfirmationStarted = null;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_isOverlayOpen)
            {
                ApplyResponsiveLayout();
            }
        }

        private void Update()
        {
            if (!_isOverlayOpen || _inputLatched)
            {
                return;
            }

            EnsureFocusInsideActivePanel();
            EnsureFocusedEntryVisible();
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (!_isOverlayOpen || _inputLatched)
            {
                return;
            }

            eventData?.Use();
            CancelOverlay();
        }

        private void HandleEntrySelected(int index, CardData card)
        {
            if (_inputLatched
                || card == null
                || !_selectionPanel.activeSelf
                || _confirmationPanel.activeSelf)
            {
                return;
            }

            _selectedIndex = index;
            _selectedCard = card;
            _selectionPanel.SetActive(false);
            _confirmationPanel.SetActive(true);
            _confirmationText.text =
                $"'{card.DisplayName}' 카드를 영구 제거하시겠습니까?";
            ConfigureConfirmationNavigation();
            Select(_confirmButton);
            _onConfirmationStarted?.Invoke();
        }

        private static void HandleConfirmationStartedNoOp()
        {
        }

        private void ConfirmSelection()
        {
            if (_inputLatched || _selectedIndex < 0 || _selectedCard == null)
            {
                return;
            }

            _inputLatched = true;
            _confirmButton.interactable = false;
            _onConfirmed?.Invoke(_selectedIndex, _selectedCard);
        }

        private void CancelOverlay()
        {
            if (_inputLatched)
            {
                return;
            }

            _inputLatched = true;
            _onCancelled?.Invoke();
        }

        private void RegisterListeners()
        {
            if (_listenersRegistered || !HasReferences())
            {
                return;
            }

            _selectionCancelButton.onClick.AddListener(CancelOverlay);
            _confirmationCancelButton.onClick.AddListener(CancelOverlay);
            _confirmButton.onClick.AddListener(ConfirmSelection);
            _listenersRegistered = true;
        }

        private void UnregisterListeners()
        {
            if (!_listenersRegistered)
            {
                return;
            }

            _selectionCancelButton?.onClick.RemoveListener(CancelOverlay);
            _confirmationCancelButton?.onClick.RemoveListener(CancelOverlay);
            _confirmButton?.onClick.RemoveListener(ConfirmSelection);
            _listenersRegistered = false;
        }

        private void SelectFirstEligible()
        {
            for (int index = 0; index < _visibleEntryCount; index++)
            {
                if (_entries[index].IsEligible)
                {
                    Select(_entries[index].Selectable);
                    return;
                }
            }

            Select(_selectionCancelButton);
        }

        private void EnsureFocusInsideActivePanel()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return;
            }

            Transform activePanel = _confirmationPanel.activeSelf
                ? _confirmationPanel.transform
                : _selectionPanel.transform;
            GameObject current = eventSystem.currentSelectedGameObject;
            if (current != null && current.transform.IsChildOf(activePanel))
            {
                return;
            }

            if (_confirmationPanel.activeSelf)
            {
                Select(_confirmButton);
            }
            else
            {
                SelectFirstEligible();
            }
        }

        private void EnsureFocusedEntryVisible()
        {
            if (!_selectionPanel.activeSelf
                || _scrollRect == null
                || _scrollRect.viewport == null
                || _entryContent == null
                || EventSystem.current == null)
            {
                return;
            }

            GameObject current = EventSystem.current.currentSelectedGameObject;
            if (current == null)
            {
                return;
            }

            RectTransform focusedRow = null;
            for (int index = 0; index < _visibleEntryCount; index++)
            {
                CardRemovalEntryView entry = _entries[index];
                if (entry != null
                    && (current.transform == entry.transform
                        || current.transform.IsChildOf(entry.transform)))
                {
                    focusedRow = entry.transform as RectTransform;
                    break;
                }
            }

            if (focusedRow == null)
            {
                return;
            }

            float viewportHeight = _scrollRect.viewport.rect.height;
            float contentHeight = _entryContent.rect.height;
            float overflow = Mathf.Max(0f, contentHeight - viewportHeight);
            if (overflow <= 0f)
            {
                return;
            }

            float currentOffset =
                (1f - Mathf.Clamp01(_scrollRect.verticalNormalizedPosition)) * overflow;
            float rowTop = -focusedRow.anchoredPosition.y;
            float rowBottom = rowTop + focusedRow.rect.height;
            float desiredOffset = currentOffset;
            if (rowTop < currentOffset)
            {
                desiredOffset = rowTop;
            }
            else if (rowBottom > currentOffset + viewportHeight)
            {
                desiredOffset = rowBottom - viewportHeight;
            }

            desiredOffset = Mathf.Clamp(desiredOffset, 0f, overflow);
            _scrollRect.verticalNormalizedPosition = 1f - desiredOffset / overflow;
        }

        private void ConfigureSelectionNavigation()
        {
            var focusables = new List<Selectable>();
            for (int index = 0; index < _visibleEntryCount; index++)
            {
                if (_entries[index].IsEligible)
                {
                    focusables.Add(_entries[index].Selectable);
                }
            }

            focusables.Add(_selectionCancelButton);
            ConfigureNavigationLoop(focusables);
        }

        private void ConfigureConfirmationNavigation()
        {
            ConfigureNavigationLoop(new Selectable[]
            {
                _confirmButton,
                _confirmationCancelButton
            });
        }

        private static void ConfigureNavigationLoop(IReadOnlyList<Selectable> items)
        {
            for (int index = 0; index < items.Count; index++)
            {
                Selectable current = items[index];
                Navigation navigation = current.navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnUp = items[(index + items.Count - 1) % items.Count];
                navigation.selectOnDown = items[(index + 1) % items.Count];
                navigation.selectOnLeft = navigation.selectOnUp;
                navigation.selectOnRight = navigation.selectOnDown;
                current.navigation = navigation;
            }
        }

        private void ApplyResponsiveLayout()
        {
            if (_scrollRect == null || _entryContent == null || _entries == null)
            {
                return;
            }

            RectTransform root = transform as RectTransform;
            float rowHeight = root != null && root.rect.height <= 720f
                ? CompactRowHeight
                : StandardRowHeight;
            float contentHeight = Mathf.Max(
                _scrollRect.viewport != null ? _scrollRect.viewport.rect.height : 0f,
                _visibleEntryCount * rowHeight);
            _entryContent.sizeDelta = new Vector2(_entryContent.sizeDelta.x, contentHeight);
            for (int index = 0; index < _visibleEntryCount; index++)
            {
                RectTransform row = _entries[index].transform as RectTransform;
                if (row == null)
                {
                    continue;
                }

                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = Vector2.one;
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -index * rowHeight);
                row.sizeDelta = new Vector2(0f, rowHeight - 8f);
            }
        }

        private void EnsureEntryCapacity(int requiredCount)
        {
            if (requiredCount <= _entries.Length)
            {
                return;
            }

            int previousCount = _entries.Length;
            CardRemovalEntryView template = _entries[previousCount - 1];
            Array.Resize(ref _entries, requiredCount);
            for (int index = previousCount; index < requiredCount; index++)
            {
                CardRemovalEntryView view = Instantiate(template, _entryContent);
                view.name = $"Entry_{index}";
                view.Unbind();
                view.gameObject.SetActive(false);
                _entries[index] = view;
                EnsureCancelRelay(view.Selectable);
            }
        }

        private void EnsureCancelRelays()
        {
            for (int index = 0; index < _entries.Length; index++)
            {
                EnsureCancelRelay(_entries[index].Selectable);
            }

            EnsureCancelRelay(_selectionCancelButton);
            EnsureCancelRelay(_confirmButton);
            EnsureCancelRelay(_confirmationCancelButton);
        }

        private void EnsureCancelRelay(Selectable selectable)
        {
            if (selectable == null)
            {
                return;
            }

            CardRemovalCancelRelay relay =
                selectable.GetComponent<CardRemovalCancelRelay>()
                ?? selectable.gameObject.AddComponent<CardRemovalCancelRelay>();
            relay.Bind(CancelOverlay);
        }

        private bool HasReferences()
        {
            if (_selectionPanel == null
                || _scrollRect == null
                || _entryContent == null
                || _entries == null
                || _entries.Length == 0
                || _selectionCancelButton == null
                || _confirmationPanel == null
                || _confirmationText == null
                || _confirmButton == null
                || _confirmationCancelButton == null
                || _failureBanner == null
                || _failureText == null)
            {
                return false;
            }

            for (int index = 0; index < _entries.Length; index++)
            {
                if (_entries[index] == null)
                {
                    return false;
                }
            }

            return true;
        }

        private static void Select(Selectable selectable)
        {
            if (selectable == null || EventSystem.current == null)
            {
                return;
            }

            EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }

        private static string SanitizeFailureMessage(string message)
        {
            const string fallback =
                "카드를 제거하지 못했습니다. 다시 시도해 주세요.";
            if (string.IsNullOrWhiteSpace(message)
                || message.IndexOf("card.", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("weapon.", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("exception", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("transaction", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return fallback;
            }

            return message;
        }
    }
}

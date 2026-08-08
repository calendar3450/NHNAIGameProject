using System;
using System.Collections.Generic;
using Game.Cards;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI.Rewards
{
    /// <summary>
    /// Owns only card-removal selection and confirmation presentation. The reward
    /// controller remains responsible for validation, mutation, and completion.
    /// </summary>
    public sealed class CardRemovalPanelPresenter : MonoBehaviour, ICancelHandler
    {
        private const float CardWidth = 224f;
        private const float CardHeight = 336f;
        private const float CardGap = 16f;
        private const float ContentPadding = 16f;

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
        private bool _navigationFocusActivated;
        private int _columnCount = 1;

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
            _navigationFocusActivated = false;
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

            Canvas.ForceUpdateCanvases();
            if (_scrollRect.viewport != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_scrollRect.viewport);
            }

            ApplyResponsiveLayout();
            ClearSelection();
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
            _navigationFocusActivated = false;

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
            _navigationFocusActivated = false;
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

            if (!_navigationFocusActivated)
            {
                if (WasCancelPressedThisFrame())
                {
                    CancelOverlay();
                    return;
                }

                if (!WasNavigationPressedThisFrame())
                {
                    return;
                }

                _navigationFocusActivated = true;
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
            if (_navigationFocusActivated)
            {
                Select(_confirmButton);
            }
            else
            {
                ClearSelection();
            }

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
            float rowTop = -focusedRow.anchoredPosition.y
                - focusedRow.rect.height * focusedRow.pivot.y;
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
            var eligible = new List<int>();
            for (int index = 0; index < _visibleEntryCount; index++)
            {
                if (_entries[index].IsEligible)
                {
                    eligible.Add(index);
                }
            }

            for (int position = 0; position < eligible.Count; position++)
            {
                int entryIndex = eligible[position];
                Selectable current = _entries[entryIndex].Selectable;
                Navigation navigation = current.navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnLeft = FindEligibleHorizontal(entryIndex, -1)
                    ?? _selectionCancelButton;
                navigation.selectOnRight = FindEligibleHorizontal(entryIndex, 1)
                    ?? _selectionCancelButton;
                navigation.selectOnUp = FindEligibleVertical(entryIndex, -1)
                    ?? _selectionCancelButton;
                navigation.selectOnDown = FindEligibleVertical(entryIndex, 1)
                    ?? _selectionCancelButton;
                current.navigation = navigation;
            }

            Navigation cancelNavigation = _selectionCancelButton.navigation;
            cancelNavigation.mode = Navigation.Mode.Explicit;
            Selectable first = eligible.Count > 0
                ? _entries[eligible[0]].Selectable
                : _selectionCancelButton;
            Selectable last = eligible.Count > 0
                ? _entries[eligible[eligible.Count - 1]].Selectable
                : _selectionCancelButton;
            cancelNavigation.selectOnUp = last;
            cancelNavigation.selectOnDown = first;
            cancelNavigation.selectOnLeft = last;
            cancelNavigation.selectOnRight = first;
            _selectionCancelButton.navigation = cancelNavigation;
        }

        private Selectable FindEligibleHorizontal(int entryIndex, int direction)
        {
            int rowStart = entryIndex / _columnCount * _columnCount;
            int rowEnd = Mathf.Min(rowStart + _columnCount, _visibleEntryCount);
            for (int index = entryIndex + direction;
                 index >= rowStart && index < rowEnd;
                 index += direction)
            {
                if (_entries[index].IsEligible)
                {
                    return _entries[index].Selectable;
                }
            }

            return null;
        }

        private Selectable FindEligibleVertical(int entryIndex, int direction)
        {
            int column = entryIndex % _columnCount;
            int row = entryIndex / _columnCount + direction;
            int rowCount = Mathf.CeilToInt((float)_visibleEntryCount / _columnCount);
            while (row >= 0 && row < rowCount)
            {
                int candidate = row * _columnCount + column;
                if (candidate < _visibleEntryCount && _entries[candidate].IsEligible)
                {
                    return _entries[candidate].Selectable;
                }

                row += direction;
            }

            return null;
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

            RectTransform viewport = _scrollRect.viewport;
            if (viewport == null || viewport.rect.width <= 0f)
            {
                return;
            }

            float availableWidth = Mathf.Max(0f, viewport.rect.width - ContentPadding * 2f);
            _columnCount = Mathf.Max(
                1,
                Mathf.FloorToInt((availableWidth + CardGap) / (CardWidth + CardGap)));
            int rowCount = Mathf.CeilToInt((float)_visibleEntryCount / _columnCount);
            float contentHeight = Mathf.Max(
                viewport.rect.height,
                ContentPadding * 2f
                    + rowCount * CardHeight
                    + Mathf.Max(0, rowCount - 1) * CardGap);
            _entryContent.sizeDelta = new Vector2(_entryContent.sizeDelta.x, contentHeight);
            float gridWidth = _columnCount * CardWidth
                + Mathf.Max(0, _columnCount - 1) * CardGap;
            float firstCenterX = (viewport.rect.width - gridWidth) * 0.5f + CardWidth * 0.5f;
            for (int index = 0; index < _visibleEntryCount; index++)
            {
                RectTransform card = _entries[index].transform as RectTransform;
                if (card == null)
                {
                    continue;
                }

                int row = index / _columnCount;
                int column = index % _columnCount;
                card.anchorMin = new Vector2(0f, 1f);
                card.anchorMax = new Vector2(0f, 1f);
                card.pivot = new Vector2(0.5f, 0.5f);
                card.anchoredPosition = new Vector2(
                    firstCenterX + column * (CardWidth + CardGap),
                    -ContentPadding - CardHeight * 0.5f
                        - row * (CardHeight + CardGap));
                card.sizeDelta = new Vector2(CardWidth, CardHeight);
            }

            ConfigureSelectionNavigation();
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

        private static void ClearSelection()
        {
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private static bool WasNavigationPressedThisFrame()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null
                && (keyboard.leftArrowKey.wasPressedThisFrame
                    || keyboard.rightArrowKey.wasPressedThisFrame
                    || keyboard.upArrowKey.wasPressedThisFrame
                    || keyboard.downArrowKey.wasPressedThisFrame
                    || keyboard.aKey.wasPressedThisFrame
                    || keyboard.dKey.wasPressedThisFrame
                    || keyboard.wKey.wasPressedThisFrame
                    || keyboard.sKey.wasPressedThisFrame))
            {
                return true;
            }

            Gamepad gamepad = Gamepad.current;
            return gamepad != null
                && (gamepad.dpad.left.wasPressedThisFrame
                    || gamepad.dpad.right.wasPressedThisFrame
                    || gamepad.dpad.up.wasPressedThisFrame
                    || gamepad.dpad.down.wasPressedThisFrame);
        }

        private static bool WasCancelPressedThisFrame()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                return true;
            }

            Gamepad gamepad = Gamepad.current;
            return gamepad != null && gamepad.buttonEast.wasPressedThisFrame;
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

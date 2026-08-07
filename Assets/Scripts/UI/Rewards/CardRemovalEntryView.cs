using System;
using Game.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Rewards
{
    /// <summary>
    /// Presents one permanent-deck entry. Eligibility and the stable deck index come
    /// exclusively from <see cref="PermanentDeckRemovalEvaluation"/>.
    /// </summary>
    public sealed class CardRemovalEntryView : MonoBehaviour
    {
        [SerializeField] private Button _selectButton;
        [SerializeField] private Text _nameText;
        [SerializeField] private Text _costText;
        [SerializeField] private Text _typeText;
        [SerializeField] private Text _descriptionText;
        [SerializeField] private Text _disabledReasonText;

        private PermanentDeckRemovalEvaluation _entry;
        private Action<int, CardData> _onSelected;
        private bool _isBound;
        private bool _listenerRegistered;

        public Selectable Selectable => _selectButton;
        public bool IsEligible => _isBound && _entry.IsEligible;
        public int Index => _entry.Index;
        public CardData Card => _entry.Card;

        public bool Initialize(
            Button selectButton,
            Text nameText,
            Text costText,
            Text typeText,
            Text descriptionText,
            Text disabledReasonText)
        {
            if (selectButton == null
                || nameText == null
                || costText == null
                || typeText == null
                || descriptionText == null
                || disabledReasonText == null)
            {
                Debug.LogError("[CardRemovalEntryView] 모든 UI 참조가 필요합니다.", this);
                return false;
            }

            UnregisterListener();
            _selectButton = selectButton;
            _nameText = nameText;
            _costText = costText;
            _typeText = typeText;
            _descriptionText = descriptionText;
            _disabledReasonText = disabledReasonText;
            NormalizeText();
            Refresh();
            return true;
        }

        public bool Bind(
            PermanentDeckRemovalEvaluation entry,
            Action<int, CardData> onSelected)
        {
            if (onSelected == null || !HasReferences() || entry.Card == null)
            {
                Debug.LogError(
                    "[CardRemovalEntryView] 카드 평가 결과와 선택 콜백이 필요합니다.",
                    this);
                return false;
            }

            UnregisterListener();
            _entry = entry;
            _onSelected = onSelected;
            _isBound = true;
            Refresh();
            RegisterListener();
            return true;
        }

        public void Unbind()
        {
            UnregisterListener();
            _entry = default;
            _onSelected = null;
            _isBound = false;
            Refresh();
        }

        private void OnEnable()
        {
            RegisterListener();
            Refresh();
        }

        private void OnDisable()
        {
            UnregisterListener();
        }

        private void OnDestroy()
        {
            UnregisterListener();
            _onSelected = null;
        }

        private void HandleClick()
        {
            Action<int, CardData> callback = _onSelected;
            if (_isBound && _entry.IsEligible && callback != null)
            {
                callback(_entry.Index, _entry.Card);
            }
        }

        private void Refresh()
        {
            if (!HasReferences())
            {
                return;
            }

            CardData card = _isBound ? _entry.Card : null;
            _nameText.text = card != null ? card.DisplayName : string.Empty;
            _costText.text = card != null ? $"비용 {card.Cost}" : string.Empty;
            _typeText.text = card != null ? $"타입 {card.CardType}" : string.Empty;
            _descriptionText.text = card != null
                ? card.Description ?? string.Empty
                : string.Empty;
            _disabledReasonText.text = _isBound && !_entry.IsEligible
                ? GetDisabledReason(_entry.FailureReason)
                : string.Empty;
            _disabledReasonText.gameObject.SetActive(
                _isBound && !_entry.IsEligible);
            _selectButton.interactable =
                _isBound && _entry.IsEligible && _onSelected != null;
        }

        private void RegisterListener()
        {
            if (_listenerRegistered
                || !isActiveAndEnabled
                || !_isBound
                || _selectButton == null
                || _onSelected == null)
            {
                return;
            }

            _selectButton.onClick.AddListener(HandleClick);
            _listenerRegistered = true;
        }

        private void UnregisterListener()
        {
            if (!_listenerRegistered)
            {
                return;
            }

            _selectButton?.onClick.RemoveListener(HandleClick);
            _listenerRegistered = false;
        }

        private bool HasReferences()
        {
            return _selectButton != null
                && _nameText != null
                && _costText != null
                && _typeText != null
                && _descriptionText != null
                && _disabledReasonText != null;
        }

        private void NormalizeText()
        {
            Configure(_nameText, 18, 24, TextAnchor.MiddleLeft);
            Configure(_costText, 14, 18, TextAnchor.MiddleCenter);
            Configure(_typeText, 14, 18, TextAnchor.MiddleCenter);
            Configure(_descriptionText, 13, 18, TextAnchor.MiddleLeft);
            Configure(_disabledReasonText, 13, 17, TextAnchor.MiddleLeft);
        }

        private static void Configure(
            Text text,
            int minimumSize,
            int maximumSize,
            TextAnchor alignment)
        {
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = minimumSize;
            text.resizeTextMaxSize = maximumSize;
        }

        private static string GetDisabledReason(
            PermanentDeckRemovalFailureReason reason)
        {
            switch (reason)
            {
                case PermanentDeckRemovalFailureReason.LastBasicAttackSlot:
                    return "기본 공격 슬롯은 최소 1장 필요합니다.";
                case PermanentDeckRemovalFailureReason.WouldEmptyDeck:
                    return "덱의 마지막 카드는 제거할 수 없습니다.";
                case PermanentDeckRemovalFailureReason.NoBasicAttackSlot:
                    return "기본 공격 슬롯이 없어 제거할 수 없습니다.";
                default:
                    return "이 카드는 지금 제거할 수 없습니다.";
            }
        }
    }
}

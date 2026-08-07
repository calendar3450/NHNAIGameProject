using System;
using Game.Cards;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI.Rewards
{
    /// <summary>
    /// Presents one permanent-deck instance with the production card visual hierarchy.
    /// Eligibility and the stable deck index come exclusively from the removal policy.
    /// </summary>
    public sealed class CardRemovalEntryView :
        MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        ISelectHandler,
        IDeselectHandler
    {
        [SerializeField] private Button _selectButton;
        [SerializeField] private Image _artworkImage;
        [SerializeField] private TMP_Text _nameText;
        [SerializeField] private TMP_Text _costText;
        [SerializeField] private TMP_Text _descriptionText;
        [SerializeField] private GameObject _disabledOverlay;
        [SerializeField] private TMP_Text _disabledReasonText;
        [SerializeField] private GameObject _focusFrame;
        [SerializeField] private Sprite _missingArtwork;

        private PermanentDeckRemovalEvaluation _entry;
        private Action<int, CardData> _onSelected;
        private bool _isBound;
        private bool _listenerRegistered;
        private bool _isHovered;
        private bool _isSelected;

        public Selectable Selectable => _selectButton;
        public bool IsEligible => _isBound && _entry.IsEligible;
        public int Index => _entry.Index;
        public CardData Card => _entry.Card;
        public Sprite DisplayedArtwork => _artworkImage != null ? _artworkImage.sprite : null;

        public bool Initialize(
            Button selectButton,
            Image artworkImage,
            TMP_Text nameText,
            TMP_Text costText,
            TMP_Text descriptionText,
            GameObject disabledOverlay,
            TMP_Text disabledReasonText,
            GameObject focusFrame,
            Sprite missingArtwork)
        {
            if (selectButton == null
                || artworkImage == null
                || nameText == null
                || costText == null
                || descriptionText == null
                || disabledOverlay == null
                || disabledReasonText == null
                || focusFrame == null
                || missingArtwork == null)
            {
                Debug.LogError("[CardRemovalEntryView] 모든 카드 UI 참조가 필요합니다.", this);
                return false;
            }

            UnregisterListener();
            _selectButton = selectButton;
            _artworkImage = artworkImage;
            _nameText = nameText;
            _costText = costText;
            _descriptionText = descriptionText;
            _disabledOverlay = disabledOverlay;
            _disabledReasonText = disabledReasonText;
            _focusFrame = focusFrame;
            _missingArtwork = missingArtwork;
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
            _isHovered = false;
            _isSelected = false;
            Refresh();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            RefreshFocusFrame();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            RefreshFocusFrame();
        }

        public void OnSelect(BaseEventData eventData)
        {
            _isSelected = true;
            RefreshFocusFrame();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _isSelected = false;
            RefreshFocusFrame();
        }

        private void OnEnable()
        {
            RegisterListener();
            Refresh();
        }

        private void OnDisable()
        {
            UnregisterListener();
            _isHovered = false;
            _isSelected = false;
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
            _costText.text = card != null ? card.Cost.ToString() : string.Empty;
            _descriptionText.text = card != null
                ? card.Description ?? string.Empty
                : string.Empty;
            _artworkImage.sprite = card != null && card.Artwork != null
                ? card.Artwork
                : _missingArtwork;
            _artworkImage.enabled = card != null;

            bool disabled = _isBound && !_entry.IsEligible;
            _disabledReasonText.text = disabled
                ? GetDisabledReason(_entry.FailureReason)
                : string.Empty;
            _disabledOverlay.SetActive(disabled);
            _selectButton.interactable =
                _isBound && _entry.IsEligible && _onSelected != null;
            RefreshFocusFrame();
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
                && _artworkImage != null
                && _nameText != null
                && _costText != null
                && _descriptionText != null
                && _disabledOverlay != null
                && _disabledReasonText != null
                && _focusFrame != null
                && _missingArtwork != null;
        }

        private void NormalizeText()
        {
            _nameText.enableWordWrapping = true;
            _nameText.overflowMode = TextOverflowModes.Ellipsis;
            _costText.enableWordWrapping = false;
            _costText.overflowMode = TextOverflowModes.Overflow;
            _descriptionText.enableWordWrapping = true;
            _descriptionText.overflowMode = TextOverflowModes.Truncate;
            _disabledReasonText.enableWordWrapping = true;
            _disabledReasonText.overflowMode = TextOverflowModes.Truncate;
        }

        private void RefreshFocusFrame()
        {
            if (_focusFrame != null)
            {
                _focusFrame.SetActive(
                    _isBound && _entry.IsEligible && (_isHovered || _isSelected));
            }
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

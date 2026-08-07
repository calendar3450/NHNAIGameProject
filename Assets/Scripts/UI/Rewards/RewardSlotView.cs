using System;
using Game.Cards;
using Game.Rewards;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Rewards
{
    /// <summary>
    /// 보상 후보 한 슬롯을 표시하고 클릭 요청만 전달한다 (전투 상태 변경 없음).
    /// CardView와 같은 프리팹 구조를 쓰지만 빈 총기 슬롯("???")을 렌더링해야 하므로
    /// null 카드를 거부하는 CardView 대신 RewardCandidate를 바인딩하는 별도 뷰다.
    /// </summary>
    public sealed class RewardSlotView : MonoBehaviour
    {
        private const string BlankSlotName = "???";

        [SerializeField] private Button _selectButton;
        [SerializeField] private Image _artworkImage;
        [SerializeField] private Text _costText;
        [SerializeField] private Text _nameText;
        [SerializeField] private Text _descriptionText;
        [SerializeField] private Text _typeText;

        private RewardCandidate _candidate;
        private Action<RewardCandidate> _clickHandler;
        private bool _isBound;
        private bool _isClickListenerRegistered;

        public Selectable Selectable => _selectButton;

        public bool Initialize(
            Button button,
            Image artwork,
            Text cost,
            Text slotName,
            Text description,
            Text slotType)
        {
            if (button == null
                || artwork == null
                || cost == null
                || slotName == null
                || description == null
                || slotType == null)
            {
                Debug.LogError("[RewardSlotView] 버튼·아트워크·텍스트 참조가 모두 필요합니다.", this);
                return false;
            }

            UnregisterClickListener();
            _selectButton = button;
            _artworkImage = artwork;
            _costText = cost;
            _nameText = slotName;
            _descriptionText = description;
            _typeText = slotType;
            NormalizePresentation();

            if (_isBound)
            {
                RefreshDisplay();
                RegisterClickListener();
            }

            RefreshInteractable();
            return true;
        }

        public void ApplyResponsiveLayout(float centerX, float width)
        {
            RectTransform rect = transform as RectTransform;
            if (rect == null)
            {
                return;
            }

            rect.anchoredPosition = new Vector2(centerX, rect.anchoredPosition.y);
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            NormalizePresentation();
        }

        public bool Bind(RewardCandidate candidate, Action<RewardCandidate> onClicked)
        {
            if (onClicked == null)
            {
                Debug.LogError("[RewardSlotView] 클릭 핸들러가 필요합니다.", this);
                return false;
            }

            if (!HasValidReferences())
            {
                Debug.LogError("[RewardSlotView] UI 참조가 누락되어 바인딩할 수 없습니다.", this);
                return false;
            }

            UnregisterClickListener();
            _candidate = candidate;
            _clickHandler = onClicked;
            _isBound = true;
            RefreshDisplay();
            RegisterClickListener();
            RefreshInteractable();
            return true;
        }

        public void Unbind()
        {
            UnregisterClickListener();
            _candidate = default;
            _clickHandler = null;
            _isBound = false;
            ClearDisplay();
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
            _candidate = default;
            _clickHandler = null;
            _isBound = false;
        }

        private void HandleClick()
        {
            Action<RewardCandidate> handler = _clickHandler;
            if (_isBound && _candidate.IsSelectable && handler != null)
            {
                handler(_candidate);
            }
        }

        private void RegisterClickListener()
        {
            if (_isClickListenerRegistered
                || !isActiveAndEnabled
                || _selectButton == null
                || !_isBound
                || _clickHandler == null)
            {
                return;
            }

            _selectButton.onClick.AddListener(HandleClick);
            _isClickListenerRegistered = true;
        }

        private void UnregisterClickListener()
        {
            if (!_isClickListenerRegistered)
            {
                return;
            }

            _selectButton?.onClick.RemoveListener(HandleClick);
            _isClickListenerRegistered = false;
        }

        private void RefreshDisplay()
        {
            if (_candidate.Kind == RewardSlotKind.Card && _candidate.Card != null)
            {
                CardData data = _candidate.Card;
                _costText.text = data.Cost.ToString();
                _nameText.text = data.DisplayName;
                _descriptionText.text = data.Description ?? string.Empty;
                _typeText.text = data.CardType.ToString();
                _artworkImage.sprite = data.Artwork;
                _artworkImage.enabled = data.Artwork != null;
                return;
            }

            if (_candidate.Kind == RewardSlotKind.Gun && _candidate.Item != null)
            {
                _costText.text = string.Empty;
                _nameText.text = _candidate.Item.DisplayName;
                _descriptionText.text = _candidate.Item is Game.Items.GunItem gun
                    ? $"피해 {gun.Weapon.Damage} · 연사 {gun.Weapon.FireRate:0.#}/초 · 탄창 {gun.Weapon.MagazineCapacity}"
                    : string.Empty;
                _typeText.text = "총기";
                Sprite gunArtwork = WeaponRewardArtLibrary.Resolve(_candidate.Item.Id);
                _artworkImage.sprite = gunArtwork;
                _artworkImage.enabled = gunArtwork != null;
                return;
            }

            if (_candidate.Kind == RewardSlotKind.CardRemoval)
            {
                _costText.text = string.Empty;
                _nameText.text = "카드 제거";
                _descriptionText.text = "영구 덱에서 카드 1장을 선택해 제거합니다.";
                _typeText.text = "덱 정리";
                _artworkImage.sprite = null;
                _artworkImage.enabled = false;
                return;
            }

            // 빈 총기 슬롯 — 풀 소진 등으로 배정할 총기가 없을 때 자리만 유지
            _costText.text = string.Empty;
            _nameText.text = BlankSlotName;
            _descriptionText.text = string.Empty;
            _typeText.text = string.Empty;
            _artworkImage.sprite = null;
            _artworkImage.enabled = false;
        }

        private void ClearDisplay()
        {
            if (_costText != null)
            {
                _costText.text = string.Empty;
            }

            if (_nameText != null)
            {
                _nameText.text = string.Empty;
            }

            if (_descriptionText != null)
            {
                _descriptionText.text = string.Empty;
            }

            if (_typeText != null)
            {
                _typeText.text = string.Empty;
            }

            if (_artworkImage != null)
            {
                _artworkImage.sprite = null;
                _artworkImage.enabled = false;
            }
        }

        private void RefreshInteractable()
        {
            if (_selectButton != null)
            {
                _selectButton.interactable =
                    _isBound
                    && _candidate.IsSelectable
                    && _clickHandler != null;
            }
        }

        private bool HasValidReferences()
        {
            return _selectButton != null
                && _artworkImage != null
                && _costText != null
                && _nameText != null
                && _descriptionText != null
                && _typeText != null;
        }

        private void NormalizePresentation()
        {
            ConfigureText(_costText, 16, 20, HorizontalWrapMode.Overflow);
            ConfigureText(_nameText, 16, 20, HorizontalWrapMode.Wrap);
            ConfigureText(_descriptionText, 12, 20, HorizontalWrapMode.Wrap);
            ConfigureText(_typeText, 12, 20, HorizontalWrapMode.Wrap);
            if (_artworkImage != null)
            {
                _artworkImage.preserveAspect = true;
            }
        }

        private static void ConfigureText(
            Text text,
            int minimumSize,
            int maximumSize,
            HorizontalWrapMode wrapMode)
        {
            if (text == null)
            {
                return;
            }

            text.horizontalOverflow = wrapMode;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = minimumSize;
            text.resizeTextMaxSize = maximumSize;
        }
    }
}

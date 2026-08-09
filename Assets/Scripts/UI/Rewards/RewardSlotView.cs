using System;
using System.Text;
using Game.Cards;
using Game.Rewards;
using TMPro;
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
        private const string CardRemovalArtworkResourcePath =
            "Sprites/Rewards/art_reward_card_removal";

        private static Sprite cardRemovalArtwork;
        private static bool cardRemovalArtworkLoadAttempted;

        [SerializeField] private Button _selectButton;
        [SerializeField] private Image _artworkImage;
        [SerializeField] private Text _costText;
        [SerializeField] private Text _nameText;
        [SerializeField] private Text _descriptionText;
        [SerializeField] private Text _typeText;
        [SerializeField] private TMP_Text _costTmpText;
        [SerializeField] private TMP_Text _nameTmpText;
        [SerializeField] private TMP_Text _descriptionTmpText;
        [SerializeField] private GameObject _costBadgeRoot;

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
            _costTmpText = null;
            _nameTmpText = null;
            _descriptionTmpText = null;
            _costBadgeRoot = null;
            NormalizePresentation();

            if (_isBound)
            {
                RefreshDisplay();
                RegisterClickListener();
            }

            RefreshInteractable();
            return true;
        }

        public bool InitializeModern(
            Button button,
            Image artwork,
            TMP_Text cost,
            TMP_Text slotName,
            TMP_Text description,
            GameObject costBadgeRoot)
        {
            if (button == null
                || artwork == null
                || cost == null
                || slotName == null
                || description == null
                || costBadgeRoot == null)
            {
                Debug.LogError(
                    "[RewardSlotView] Modern reward UI references are required.",
                    this);
                return false;
            }

            UnregisterClickListener();
            _selectButton = button;
            _artworkImage = artwork;
            _costText = null;
            _nameText = null;
            _descriptionText = null;
            _typeText = null;
            _costTmpText = cost;
            _nameTmpText = slotName;
            _descriptionTmpText = description;
            _costBadgeRoot = costBadgeRoot;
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
            rect.sizeDelta = new Vector2(
                width,
                HasCompleteModernTextSet() ? 336f : rect.sizeDelta.y);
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
                SetCostBadgeVisible(true);
                SetCostText(data.Cost.ToString());
                SetNameText(data.DisplayName);
                SetDescriptionText(FlattenTmpSpriteTags(data.Description));
                SetLegacyTypeText(data.CardType.ToString());
                _artworkImage.sprite = data.Artwork;
                _artworkImage.enabled = data.Artwork != null;
                return;
            }

            if (_candidate.Kind == RewardSlotKind.Gun && _candidate.Item != null)
            {
                SetCostBadgeVisible(false);
                SetCostText(string.Empty);
                SetNameText(_candidate.Item.DisplayName);
                SetDescriptionText(_candidate.Item is Game.Items.GunItem gun
                    ? $"피해 {gun.Weapon.Damage} · 연사 {gun.Weapon.FireRate:0.#}/초 · 탄창 {gun.Weapon.MagazineCapacity}"
                    : string.Empty);
                SetLegacyTypeText("총기");
                Sprite gunArtwork = WeaponRewardArtLibrary.Resolve(_candidate.Item.Id);
                _artworkImage.sprite = gunArtwork;
                _artworkImage.enabled = gunArtwork != null;
                return;
            }

            if (_candidate.Kind == RewardSlotKind.CardRemoval)
            {
                SetCostBadgeVisible(false);
                SetCostText(string.Empty);
                SetNameText("카드 제거");
                SetDescriptionText("영구 덱에서 카드 1장을 선택해 제거합니다.");
                SetLegacyTypeText("덱 정리");
                Sprite removalArtwork = ResolveCardRemovalArtwork();
                _artworkImage.sprite = removalArtwork;
                _artworkImage.enabled = removalArtwork != null;
                return;
            }

            // 빈 총기 슬롯 — 풀 소진 등으로 배정할 총기가 없을 때 자리만 유지
            SetCostBadgeVisible(false);
            SetCostText(string.Empty);
            SetNameText(BlankSlotName);
            SetDescriptionText(string.Empty);
            SetLegacyTypeText(string.Empty);
            _artworkImage.sprite = null;
            _artworkImage.enabled = false;
        }

        private void ClearDisplay()
        {
            SetCostBadgeVisible(false);
            SetCostText(string.Empty);
            SetNameText(string.Empty);
            SetDescriptionText(string.Empty);
            SetLegacyTypeText(string.Empty);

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
                && HasCompleteLegacyTextSet() != HasCompleteModernTextSet();
        }

        private bool HasCompleteLegacyTextSet()
        {
            return _costText != null
                && _nameText != null
                && _descriptionText != null
                && _typeText != null;
        }

        private bool HasCompleteModernTextSet()
        {
            return _costTmpText != null
                && _nameTmpText != null
                && _descriptionTmpText != null
                && _costBadgeRoot != null;
        }

        private void SetCostText(string value)
        {
            SetText(_costText, _costTmpText, value);
        }

        private void SetNameText(string value)
        {
            SetText(_nameText, _nameTmpText, value);
        }

        private void SetDescriptionText(string value)
        {
            SetText(_descriptionText, _descriptionTmpText, value);
        }

        private void SetLegacyTypeText(string value)
        {
            if (_typeText != null)
            {
                _typeText.text = value ?? string.Empty;
            }
        }

        private void SetCostBadgeVisible(bool visible)
        {
            if (_costBadgeRoot != null)
            {
                _costBadgeRoot.SetActive(visible);
            }
        }

        private static void SetText(Text legacyText, TMP_Text modernText, string value)
        {
            string normalized = value ?? string.Empty;
            if (legacyText != null)
            {
                legacyText.text = normalized;
            }

            if (modernText != null)
            {
                modernText.text = normalized;
            }
        }

        private void NormalizePresentation()
        {
            ConfigureText(_costText, 16, 20, HorizontalWrapMode.Overflow);
            ConfigureText(_nameText, 16, 20, HorizontalWrapMode.Wrap);
            ConfigureText(_descriptionText, 12, 20, HorizontalWrapMode.Wrap);
            ConfigureText(_typeText, 12, 20, HorizontalWrapMode.Wrap);
            if (_artworkImage != null && HasCompleteLegacyTextSet())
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

        private static string FlattenTmpSpriteTags(string description)
        {
            if (string.IsNullOrEmpty(description))
            {
                return string.Empty;
            }

            const string spriteTagPrefix = "<sprite";
            int scanIndex = 0;
            int copyIndex = 0;
            StringBuilder flattened = null;
            while (scanIndex < description.Length)
            {
                int tagStart = description.IndexOf(
                    spriteTagPrefix,
                    scanIndex,
                    StringComparison.OrdinalIgnoreCase);
                if (tagStart < 0)
                {
                    break;
                }

                int markerEnd = tagStart + spriteTagPrefix.Length;
                if (markerEnd < description.Length
                    && !char.IsWhiteSpace(description[markerEnd])
                    && description[markerEnd] != '='
                    && description[markerEnd] != '>')
                {
                    scanIndex = markerEnd;
                    continue;
                }

                int tagEnd = description.IndexOf('>', markerEnd);
                if (tagEnd < 0)
                {
                    break;
                }

                flattened ??= new StringBuilder(description.Length);
                flattened.Append(description, copyIndex, tagStart - copyIndex);
                copyIndex = tagEnd + 1;
                scanIndex = copyIndex;
            }

            if (flattened == null)
            {
                return description;
            }

            flattened.Append(description, copyIndex, description.Length - copyIndex);
            return flattened.ToString();
        }

        private static Sprite ResolveCardRemovalArtwork()
        {
            if (!cardRemovalArtworkLoadAttempted)
            {
                cardRemovalArtworkLoadAttempted = true;
                cardRemovalArtwork =
                    Resources.Load<Sprite>(CardRemovalArtworkResourcePath);
                if (cardRemovalArtwork == null)
                {
                    Debug.LogWarning(
                        "[RewardSlotView] 카드 제거 보상 원화를 찾지 못했습니다: "
                        + CardRemovalArtworkResourcePath);
                }
            }

            return cardRemovalArtwork;
        }
    }
}

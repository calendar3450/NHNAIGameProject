using Game.Battle;
using Game.Cards;
using Game.GameFlow;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Development
{
    /// <summary>
    /// Development-only selector for starting a fresh comparison run with one
    /// approved archetype profile. A selected profile is immutable after the duel starts.
    /// </summary>
    public sealed class CardDeckProfileSelector : MonoBehaviour
    {
        [SerializeField] private CardDuelRunner _cardDuel;
        [SerializeField] private CardDeckProfileData _blockProfile;
        [SerializeField] private CardDeckProfileData _burnProfile;
        [SerializeField] private Button _blockButton;
        [SerializeField] private Button _burnButton;
        [SerializeField] private Button _resetButton;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private bool _useFixedSeed;
        [SerializeField] private int _fixedSeed = 12345;

        private bool? _lastSelectionEnabled;
        private string _lastProfileId;

        public event Action<string> ProfileSelected;

        private void Awake()
        {
            _blockButton?.onClick.AddListener(SelectBlockProfile);
            _burnButton?.onClick.AddListener(SelectBurnProfile);
            _resetButton?.onClick.AddListener(ResetComparisonRun);

            if (_cardDuel != null)
            {
                _cardDuel.ConfigureComparisonSeed(_useFixedSeed, _fixedSeed);
            }

            RefreshStatus();
            RefreshButtonState();
        }

        private void Update()
        {
            string profileId = _cardDuel != null
                ? _cardDuel.SelectedDeckProfileId
                : string.Empty;
            if (_lastProfileId != profileId)
            {
                RefreshStatus();
            }

            RefreshButtonState();
        }

        private void OnDestroy()
        {
            _blockButton?.onClick.RemoveListener(SelectBlockProfile);
            _burnButton?.onClick.RemoveListener(SelectBurnProfile);
            _resetButton?.onClick.RemoveListener(ResetComparisonRun);
        }

        public void SelectBlockProfile()
        {
            SelectProfile(_blockProfile);
        }

        public void SelectBurnProfile()
        {
            SelectProfile(_burnProfile);
        }

        public void ResetComparisonRun()
        {
            _cardDuel?.EndDuel();
            RunProgress.ResetRun();
            SceneReloader.ReloadActiveScene();
        }

        private void SelectProfile(CardDeckProfileData profile)
        {
            if (_cardDuel == null)
            {
                SetStatus("CardDuelRunner 참조가 없습니다.");
                return;
            }

            bool canChoose = _cardDuel.CanChooseStarterDeckProfile;
            if (!_cardDuel.TrySelectStarterDeckProfile(profile, out string error))
            {
                SetStatus("덱 선택 실패: " + error);
                return;
            }

            if (canChoose)
            {
                ProfileSelected?.Invoke(profile.Id);
            }

            RefreshStatus();
            RefreshButtonState();
        }

        private void RefreshButtonState()
        {
            bool selectionEnabled = _cardDuel != null
                && _cardDuel.CanChooseStarterDeckProfile;
            if (_lastSelectionEnabled == selectionEnabled)
            {
                return;
            }

            _lastSelectionEnabled = selectionEnabled;
            if (_blockButton != null)
            {
                _blockButton.interactable = selectionEnabled;
            }
            if (_burnButton != null)
            {
                _burnButton.interactable = selectionEnabled;
            }
        }

        private void RefreshStatus()
        {
            string profileId = _cardDuel != null
                ? _cardDuel.SelectedDeckProfileId
                : string.Empty;
            _lastProfileId = profileId;
            SetStatus(string.IsNullOrWhiteSpace(profileId)
                ? "시작 덱을 선택하세요."
                : CreateSelectedProfileSummary(profileId));
        }

        private string CreateSelectedProfileSummary(string profileId)
        {
            CardDeckProfileData profile = _blockProfile != null
                && _blockProfile.Id == profileId
                ? _blockProfile
                : _burnProfile;
            var cardNames = new List<string>();
            if (profile != null && profile.AdditionalEntries != null)
            {
                for (int i = 0; i < profile.AdditionalEntries.Length; i++)
                {
                    CardData card = profile.AdditionalEntries[i].Card;
                    if (card != null)
                    {
                        cardNames.Add(card.DisplayName);
                    }
                }
            }

            int cardCount = _cardDuel?.PlayerDeck?.Cards.Count ?? 0;
            int slotCount = _cardDuel?.RequiredBasicAttackSlotCount ?? 0;
            string seedSummary = _useFixedSeed
                ? $"고정 시드 {_fixedSeed}"
                : "무작위 시드";
            return $"{profile?.DisplayName ?? profileId} | {cardCount}장 | "
                + $"기본 공격 슬롯 {slotCount} | {seedSummary}\n"
                + string.Join(", ", cardNames);
        }

        private void SetStatus(string message)
        {
            if (_statusText != null)
            {
                _statusText.text = message;
            }
        }
    }
}

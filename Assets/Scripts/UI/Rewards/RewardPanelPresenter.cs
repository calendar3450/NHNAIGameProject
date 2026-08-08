using System;
using System.Collections.Generic;
using Game.Rewards;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI.Rewards
{
    /// <summary>
    /// 방 클리어 보상 선택 패널 (CONTENT_DATA 9.1: 후보 3개 중 1개 선택, 건너뛰기 허용).
    /// 게임 로직 없는 순수 프레젠터 — 선택·건너뛰기 요청을 콜백으로 전달만 한다.
    /// </summary>
    public sealed class RewardPanelPresenter : MonoBehaviour
    {
        [SerializeField] private RewardSlotView[] _slots;
        [SerializeField] private Button _skipButton;

        private Action<RewardCandidate> _onSelected;
        private Action _onSkipped;
        private bool _isSkipListenerRegistered;
        private int _visibleSlotCount;

        public bool Initialize(RewardSlotView[] slots, Button skipButton)
        {
            if (slots == null || slots.Length == 0 || skipButton == null)
            {
                Debug.LogError("[RewardPanelPresenter] 슬롯과 건너뛰기 버튼 참조가 필요합니다.", this);
                return false;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null)
                {
                    Debug.LogError($"[RewardPanelPresenter] 슬롯 [{i}]가 비어 있습니다.", this);
                    return false;
                }
            }

            UnregisterSkipListener();
            _slots = slots;
            _skipButton = skipButton;
            return true;
        }

        /// <summary>패널을 활성화하고 후보를 슬롯에 바인딩한다. 후보 수는 슬롯 수 이하여야 한다.</summary>
        public bool Show(
            IReadOnlyList<RewardCandidate> candidates,
            Action<RewardCandidate> onSelected,
            Action onSkipped)
        {
            if (candidates == null || onSelected == null || onSkipped == null)
            {
                Debug.LogError("[RewardPanelPresenter] 후보 목록과 콜백이 모두 필요합니다.", this);
                return false;
            }

            if (_slots == null || _skipButton == null)
            {
                Debug.LogError("[RewardPanelPresenter] 슬롯 또는 건너뛰기 버튼 미설정 — 씬 셋업 메뉴를 다시 실행하세요", this);
                return false;
            }

            if (candidates.Count > _slots.Length)
            {
                Debug.LogError($"[RewardPanelPresenter] 후보 {candidates.Count}개가 슬롯 {_slots.Length}개를 초과합니다.", this);
                return false;
            }

            _onSelected = onSelected;
            _onSkipped = onSkipped;
            gameObject.SetActive(true);

            for (int i = 0; i < _slots.Length; i++)
            {
                if (i < candidates.Count)
                {
                    _slots[i].gameObject.SetActive(true);
                    if (!_slots[i].Bind(candidates[i], HandleSlotClicked))
                    {
                        Hide();
                        return false;
                    }
                }
                else
                {
                    _slots[i].Unbind();
                    _slots[i].gameObject.SetActive(false);
                }
            }

            _visibleSlotCount = candidates.Count;
            ApplyResponsiveLayout();
            ConfigureNavigationAndFocus(candidates);
            RegisterSkipListener();
            return true;
        }

        public void Hide()
        {
            UnregisterSkipListener();
            _onSelected = null;
            _onSkipped = null;
            _visibleSlotCount = 0;

            if (_slots != null)
            {
                for (int i = 0; i < _slots.Length; i++)
                {
                    if (_slots[i] != null)
                    {
                        _slots[i].Unbind();
                    }
                }
            }

            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            UnregisterSkipListener();
            _onSelected = null;
            _onSkipped = null;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled && _visibleSlotCount > 0)
            {
                ApplyResponsiveLayout();
            }
        }

        private void ApplyResponsiveLayout()
        {
            RectTransform panel = transform as RectTransform;
            if (panel == null || _slots == null)
            {
                return;
            }

            RewardPanelLayout layout = RewardPanelLayoutPolicy.Calculate(
                panel.rect.width,
                _visibleSlotCount);
            for (int index = 0; index < layout.VisibleCount; index++)
            {
                _slots[index].ApplyResponsiveLayout(
                    layout.CenterX(index),
                    layout.SlotWidth);
            }
        }

        private void HandleSlotClicked(RewardCandidate candidate)
        {
            _onSelected?.Invoke(candidate);
        }

        private void HandleSkipClicked()
        {
            _onSkipped?.Invoke();
        }

        private void ConfigureNavigationAndFocus(
            IReadOnlyList<RewardCandidate> candidates)
        {
            var focusables = new List<Selectable>();
            Selectable preferred = null;
            for (int index = 0; index < candidates.Count; index++)
            {
                if (!candidates[index].IsSelectable || _slots[index].Selectable == null)
                {
                    continue;
                }

                Selectable selectable = _slots[index].Selectable;
                focusables.Add(selectable);
                if (preferred == null
                    || candidates[index].Kind == RewardSlotKind.CardRemoval)
                {
                    preferred = selectable;
                }
            }

            focusables.Add(_skipButton);
            for (int index = 0; index < focusables.Count; index++)
            {
                Navigation navigation = focusables[index].navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnLeft =
                    focusables[(index + focusables.Count - 1) % focusables.Count];
                navigation.selectOnUp = navigation.selectOnLeft;
                navigation.selectOnRight =
                    focusables[(index + 1) % focusables.Count];
                navigation.selectOnDown = navigation.selectOnRight;
                focusables[index].navigation = navigation;
            }

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(
                    (preferred ?? _skipButton).gameObject);
            }
        }

        private void RegisterSkipListener()
        {
            if (_isSkipListenerRegistered || _skipButton == null)
            {
                return;
            }

            _skipButton.onClick.AddListener(HandleSkipClicked);
            _isSkipListenerRegistered = true;
        }

        private void UnregisterSkipListener()
        {
            if (!_isSkipListenerRegistered)
            {
                return;
            }

            _skipButton?.onClick.RemoveListener(HandleSkipClicked);
            _isSkipListenerRegistered = false;
        }
    }
}

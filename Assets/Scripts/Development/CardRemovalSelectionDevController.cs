using System.Collections;
using System.Collections.Generic;
using Game.Cards;
using Game.UI.Rewards;
using UnityEngine;

namespace Game.Development
{
    /// <summary>
    /// Opens the production card-removal overlay with a fixed sample deck so
    /// layout, artwork, focus, duplicates, and disabled-slot behavior can be
    /// inspected without progressing through a full run.
    /// </summary>
    public sealed class CardRemovalSelectionDevController : MonoBehaviour
    {
        [SerializeField] private CardRemovalPanelPresenter _presenter;
        [SerializeField] private CardData[] _sampleDeck;
        [SerializeField] private bool _openOnStart = true;

        private Coroutine _reopenRoutine;

        public CardRemovalPanelPresenter Presenter => _presenter;
        public IReadOnlyList<CardData> SampleDeck => _sampleDeck;
        public int LastConfirmedIndex { get; private set; } = -1;
        public int ConfirmationCount { get; private set; }
        public int CancellationCount { get; private set; }

        public bool Initialize(
            CardRemovalPanelPresenter presenter,
            CardData[] sampleDeck,
            bool openOnStart = true)
        {
            _presenter = presenter;
            _sampleDeck = sampleDeck;
            _openOnStart = openOnStart;
            return HasConfiguration();
        }

        private void Start()
        {
            if (_openOnStart)
            {
                Reopen();
            }
        }

        [ContextMenu("Reopen Card Removal Selection")]
        public void Reopen()
        {
            if (!HasConfiguration())
            {
                Debug.LogError(
                    "[CardRemovalSelectionDevController] Presenter와 sample deck이 필요합니다.",
                    this);
                return;
            }

            var evaluations = new PermanentDeckRemovalEvaluation[_sampleDeck.Length];
            for (int index = 0; index < _sampleDeck.Length; index++)
            {
                evaluations[index] = PermanentDeckRemovalPolicy.Evaluate(
                    _sampleDeck,
                    index);
            }

            if (!_presenter.Show(evaluations, HandleConfirmed, HandleCancelled))
            {
                Debug.LogError(
                    "[CardRemovalSelectionDevController] 카드 제거 화면을 열 수 없습니다.",
                    this);
            }
        }

        private void HandleConfirmed(int index, CardData card)
        {
            LastConfirmedIndex = index;
            ConfirmationCount++;
            Debug.Log(
                $"[CardRemovalSelectionDevController] 확인: {index} / {card.DisplayName}",
                this);
            ScheduleReopen();
        }

        private void HandleCancelled()
        {
            CancellationCount++;
            Debug.Log("[CardRemovalSelectionDevController] 취소", this);
            ScheduleReopen();
        }

        private void ScheduleReopen()
        {
            _presenter.Hide();
            if (_reopenRoutine != null)
            {
                StopCoroutine(_reopenRoutine);
            }

            _reopenRoutine = StartCoroutine(ReopenNextFrame());
        }

        private IEnumerator ReopenNextFrame()
        {
            yield return null;
            _reopenRoutine = null;
            Reopen();
        }

        private bool HasConfiguration()
        {
            if (_presenter == null || _sampleDeck == null || _sampleDeck.Length == 0)
            {
                return false;
            }

            for (int index = 0; index < _sampleDeck.Length; index++)
            {
                if (_sampleDeck[index] == null)
                {
                    return false;
                }
            }

            return true;
        }
    }
}

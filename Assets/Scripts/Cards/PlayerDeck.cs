using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Game.Cards
{
    /// <summary>
    /// 런 전체에서 유지되는 플레이어 보유 카드 목록 (M7 보상).
    /// 카드 듀얼마다 새로 만들어지는 <see cref="DeckRuntime"/>과 달리 방 사이에서 살아남으며,
    /// 방 클리어 보상으로 선택한 카드가 여기에 누적된다.
    /// 추후 런 관리 객체가 생기면 소유권을 그쪽으로 이관한다.
    /// </summary>
    public sealed class PlayerDeck
    {
        private readonly List<CardData> _cards;
        private int _version;
        private PreparedRemoval _activeRemoval;

        public PlayerDeck(IEnumerable<CardData> initialCards)
        {
            if (initialCards == null)
            {
                throw new ArgumentNullException(nameof(initialCards));
            }

            _cards = new List<CardData>(initialCards);
            Cards = new ReadOnlyCollection<CardData>(_cards);
        }

        public IReadOnlyList<CardData> Cards { get; }

        public int BasicAttackSlotCount
        {
            get
            {
                int count = 0;
                for (int index = 0; index < _cards.Count; index++)
                {
                    CardData card = _cards[index];
                    if (card != null
                        && string.Equals(
                            card.Id,
                            BasicAttackCardCatalog.SlotCardId,
                            StringComparison.Ordinal))
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public void Add(CardData card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }

            if (_activeRemoval != null)
            {
                throw new InvalidOperationException(
                    "PlayerDeck cannot change during an active removal transaction.");
            }

            _cards.Add(card);
            _version++;
        }

        public PermanentDeckRemovalEvaluation EvaluateRemovalAt(int index)
        {
            return PermanentDeckRemovalPolicy.Evaluate(Cards, index);
        }

        public PermanentDeckRemovalEvaluation EvaluateRemovalAt(
            int index,
            CardData expectedCard)
        {
            return PermanentDeckRemovalPolicy.Evaluate(
                Cards,
                index,
                expectedCard);
        }

        public bool TryPrepareRemoveAt(
            int index,
            CardData expectedCard,
            out PreparedRemoval transaction,
            out PermanentDeckRemovalFailureReason failureReason)
        {
            if (_activeRemoval != null)
            {
                transaction = null;
                failureReason =
                    PermanentDeckRemovalFailureReason.TransactionMismatch;
                return false;
            }

            PermanentDeckRemovalEvaluation evaluation =
                EvaluateRemovalAt(index, expectedCard);
            if (!evaluation.IsEligible)
            {
                transaction = null;
                failureReason = evaluation.FailureReason;
                return false;
            }

            transaction = new PreparedRemoval(
                this,
                evaluation.Index,
                evaluation.Card,
                _version);
            _activeRemoval = transaction;
            failureReason = PermanentDeckRemovalFailureReason.None;
            return true;
        }

        public bool TryApplyRemoval(
            PreparedRemoval transaction,
            out PermanentDeckRemovalFailureReason failureReason)
        {
            if (!OwnsActive(transaction))
            {
                failureReason =
                    PermanentDeckRemovalFailureReason.TransactionMismatch;
                return false;
            }

            if (transaction.State != RemovalTransactionState.Prepared)
            {
                failureReason =
                    PermanentDeckRemovalFailureReason.TransactionFinalized;
                return false;
            }

            if (transaction.PreparedVersion != _version
                || transaction.OriginalIndex < 0
                || transaction.OriginalIndex >= _cards.Count
                || !ReferenceEquals(
                    _cards[transaction.OriginalIndex],
                    transaction.Card))
            {
                failureReason = PermanentDeckRemovalFailureReason.StaleTransaction;
                ReleaseFailedActiveTransaction(transaction);
                return false;
            }

            PermanentDeckRemovalEvaluation currentEvaluation =
                EvaluateRemovalAt(transaction.OriginalIndex, transaction.Card);
            if (!currentEvaluation.IsEligible)
            {
                failureReason = currentEvaluation.FailureReason;
                ReleaseFailedActiveTransaction(transaction);
                return false;
            }

            _cards.RemoveAt(transaction.OriginalIndex);
            _version++;
            transaction.AppliedVersion = _version;
            transaction.State = RemovalTransactionState.Applied;
            failureReason = PermanentDeckRemovalFailureReason.None;
            return true;
        }

        public bool TryCommitRemoval(
            PreparedRemoval transaction,
            out PermanentDeckRemovalFailureReason failureReason)
        {
            if (!OwnsActive(transaction))
            {
                failureReason =
                    PermanentDeckRemovalFailureReason.TransactionMismatch;
                return false;
            }

            if (transaction.State != RemovalTransactionState.Applied
                || transaction.AppliedVersion != _version)
            {
                failureReason = transaction.State == RemovalTransactionState.Applied
                    ? PermanentDeckRemovalFailureReason.StaleTransaction
                    : PermanentDeckRemovalFailureReason.TransactionFinalized;
                if (failureReason == PermanentDeckRemovalFailureReason.StaleTransaction)
                {
                    ReleaseFailedActiveTransaction(transaction);
                }
                return false;
            }

            transaction.State = RemovalTransactionState.Committed;
            _activeRemoval = null;
            failureReason = PermanentDeckRemovalFailureReason.None;
            return true;
        }

        public bool TryRollbackRemoval(
            PreparedRemoval transaction,
            out PermanentDeckRemovalFailureReason failureReason)
        {
            if (!OwnsActive(transaction))
            {
                failureReason =
                    PermanentDeckRemovalFailureReason.TransactionMismatch;
                return false;
            }

            if (transaction.State == RemovalTransactionState.Prepared)
            {
                transaction.State = RemovalTransactionState.RolledBack;
                _activeRemoval = null;
                failureReason = PermanentDeckRemovalFailureReason.None;
                return true;
            }

            if (transaction.State != RemovalTransactionState.Applied)
            {
                failureReason =
                    PermanentDeckRemovalFailureReason.TransactionFinalized;
                return false;
            }

            if (transaction.AppliedVersion != _version
                || transaction.OriginalIndex < 0
                || transaction.OriginalIndex > _cards.Count)
            {
                failureReason = PermanentDeckRemovalFailureReason.StaleTransaction;
                ReleaseFailedActiveTransaction(transaction);
                return false;
            }

            _cards.Insert(transaction.OriginalIndex, transaction.Card);
            _version++;
            transaction.State = RemovalTransactionState.RolledBack;
            _activeRemoval = null;
            failureReason = PermanentDeckRemovalFailureReason.None;
            return true;
        }

        public bool TryRemoveAt(
            int index,
            CardData expectedCard,
            out CardData removedCard,
            out PermanentDeckRemovalFailureReason failureReason)
        {
            removedCard = null;
            if (!TryPrepareRemoveAt(
                    index,
                    expectedCard,
                    out PreparedRemoval transaction,
                    out failureReason)
                || !TryApplyRemoval(transaction, out failureReason))
            {
                return false;
            }

            if (!TryCommitRemoval(transaction, out failureReason))
            {
                TryRollbackRemoval(transaction, out _);
                return false;
            }

            removedCard = transaction.Card;
            return true;
        }

        private bool OwnsActive(PreparedRemoval transaction)
        {
            return transaction != null
                && ReferenceEquals(transaction.Owner, this)
                && ReferenceEquals(_activeRemoval, transaction);
        }

        private void ReleaseFailedActiveTransaction(PreparedRemoval transaction)
        {
            if (!OwnsActive(transaction))
            {
                return;
            }

            transaction.State = RemovalTransactionState.RolledBack;
            _activeRemoval = null;
        }

        internal enum RemovalTransactionState
        {
            Prepared,
            Applied,
            Committed,
            RolledBack
        }

        public sealed class PreparedRemoval
        {
            internal PreparedRemoval(
                PlayerDeck owner,
                int originalIndex,
                CardData card,
                int preparedVersion)
            {
                Owner = owner;
                OriginalIndex = originalIndex;
                Card = card;
                PreparedVersion = preparedVersion;
                State = RemovalTransactionState.Prepared;
            }

            internal PlayerDeck Owner { get; }
            internal int PreparedVersion { get; }
            internal int AppliedVersion { get; set; }
            internal RemovalTransactionState State { get; set; }

            public int OriginalIndex { get; }
            public CardData Card { get; }
        }
    }
}

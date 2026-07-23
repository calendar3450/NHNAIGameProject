using System;
using System.Collections.Generic;
using Game.Core.Runtime;

namespace Game.Cards
{
    /// <summary>
    /// Immutable outcome of one supported card play request.
    /// </summary>
    public sealed class CardPlayResult
    {
        private static readonly IReadOnlyList<DamageResult> EmptyDamageResults =
            Array.Empty<DamageResult>();

        internal CardPlayResult(
            CardPlayFailureReason failureReason,
            CardRuntime card,
            EnemyState target,
            IReadOnlyList<DamageResult> damageResults = null,
            int blockGained = 0,
            int cardsDrawn = 0)
        {
            FailureReason = failureReason;
            Card = card;
            Target = target;
            DamageResults = damageResults ?? EmptyDamageResults;
            BlockGained = blockGained;
            CardsDrawn = cardsDrawn;
        }

        public bool Succeeded => FailureReason == CardPlayFailureReason.None;

        public CardPlayFailureReason FailureReason { get; }

        public CardRuntime Card { get; }

        public EnemyState Target { get; }

        public IReadOnlyList<DamageResult> DamageResults { get; }

        public int BlockGained { get; }

        public int CardsDrawn { get; }
    }
}

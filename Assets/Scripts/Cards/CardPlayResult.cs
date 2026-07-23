using System;
using System.Collections.Generic;
using Game.Core.Runtime;

namespace Game.Cards
{
    /// <summary>
    /// Immutable outcome of one attack card play request.
    /// </summary>
    public sealed class CardPlayResult
    {
        private static readonly IReadOnlyList<DamageResult> EmptyDamageResults =
            Array.Empty<DamageResult>();

        internal CardPlayResult(
            CardPlayFailureReason failureReason,
            CardRuntime card,
            EnemyState target,
            IReadOnlyList<DamageResult> damageResults = null)
        {
            FailureReason = failureReason;
            Card = card;
            Target = target;
            DamageResults = damageResults ?? EmptyDamageResults;
        }

        public bool Succeeded => FailureReason == CardPlayFailureReason.None;

        public CardPlayFailureReason FailureReason { get; }

        public CardRuntime Card { get; }

        public EnemyState Target { get; }

        public IReadOnlyList<DamageResult> DamageResults { get; }
    }
}
